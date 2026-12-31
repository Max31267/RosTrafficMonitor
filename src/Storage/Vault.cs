using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;

namespace RTN;

enum Protection { Plain, Windows, Password }

static class Vault
{
    internal const string Descriptor="security.rtn";
    internal static Protection Mode {get; private set;}
    static byte[]? master;
    static readonly byte[] Magic="RTN1"u8.ToArray();
    internal static string PathName=>FileAt(Descriptor);
    internal static byte[]? Key=>master;

    internal static void Set(Protection mode,byte[]? key)
    {
        if((mode==Protection.Plain)!=(key==null) || key!=null && key.Length!=32)
            throw new CryptographicException();
        if(master!=null && !ReferenceEquals(master,key))CryptographicOperations.ZeroMemory(master);
        master=key;Mode=mode;
    }

    // Only the two ends of the inherited anonymous channel receive this frame.
    internal static void Send(Stream pipe)
    {
        pipe.WriteByte((byte)Mode);
        if(master!=null)pipe.Write(master);
        pipe.Flush();
    }
    internal static void Receive(Stream pipe)
    {
        int mode=pipe.ReadByte();
        if(mode is <0 or >2)throw new InvalidDataException();
        byte[]? key=null;
        if(mode!=0){key=new byte[32];pipe.ReadExactly(key);}
        Set((Protection)mode,key);
    }

    static byte[] Derive(byte[] root,string purpose)=>
        HKDF.DeriveKey(HashAlgorithmName.SHA256,root,32,info:Encoding.UTF8.GetBytes("RTN/1/"+purpose));

    static byte[] Seal(ReadOnlySpan<byte> data,byte[] key,string purpose)
    {
        var result=new byte[32+data.Length];
        Magic.CopyTo(result,0);
        RandomNumberGenerator.Fill(result.AsSpan(4,12));
        using var aes=new AesGcm(key,16);
        aes.Encrypt(result.AsSpan(4,12),data,result.AsSpan(32),result.AsSpan(16,16),Encoding.UTF8.GetBytes(purpose));
        return result;
    }
    static byte[] Unseal(ReadOnlySpan<byte> data,byte[] key,string purpose)
    {
        if(data.Length<32 || !data.StartsWith(Magic))throw new CryptographicException();
        var result=new byte[data.Length-32];
        using var aes=new AesGcm(key,16);
        aes.Decrypt(data.Slice(4,12),data[32..],data.Slice(16,16),result,Encoding.UTF8.GetBytes(purpose));
        return result;
    }
    internal static byte[] ConvertFile(byte[] data,string name,byte[]? key,bool encrypt)
    {
        if(key==null)return data;
        var derived=Derive(key,"files");
        try{return encrypt?Seal(data,derived,name):Unseal(data,derived,name);}
        finally{CryptographicOperations.ZeroMemory(derived);}
    }
    internal static byte[] Wrap(byte[] key,string password,string purpose)
    {
        var salt=RandomNumberGenerator.GetBytes(16);
        var derived=Rfc2898DeriveBytes.Pbkdf2(password,salt,600000,HashAlgorithmName.SHA256,32);
        try{return [..salt,..Seal(key,derived,purpose)];}
        finally{CryptographicOperations.ZeroMemory(derived);}
    }
    internal static byte[] Unwrap(byte[] blob,string password,string purpose)
    {
        if(blob.Length!=80)throw new CryptographicException();
        var derived=Rfc2898DeriveBytes.Pbkdf2(password,blob.AsSpan(0,16),600000,HashAlgorithmName.SHA256,32);
        try{return Unseal(blob.AsSpan(16),derived,purpose);}
        finally{CryptographicOperations.ZeroMemory(derived);}
    }
    internal static byte[] Protect(Protection mode,byte[] key,string password)
    {
        if(mode is not (Protection.Windows or Protection.Password))throw new ArgumentException();
        byte[] payload=mode==Protection.Password?Wrap(key,password,"unlock"):key;
        return [..Magic,(byte)mode,..ProtectedData.Protect(payload,[..Magic,(byte)mode],DataProtectionScope.CurrentUser)];
    }
    internal static Protection ReadMode(byte[] descriptor)
    {
        if(descriptor.Length<6 || !descriptor.AsSpan().StartsWith(Magic) || descriptor[4] is not (1 or 2))
            throw new CryptographicException();
        return (Protection)descriptor[4];
    }
    internal static byte[] Unlock(byte[] descriptor,string password)
    {
        var mode=ReadMode(descriptor);
        byte[] payload=ProtectedData.Unprotect(descriptor[5..],[..Magic,(byte)mode],DataProtectionScope.CurrentUser);
        return mode==Protection.Windows?payload:Unwrap(payload,password,"unlock");
    }

    internal static void Write(string path,byte[] plain)
    {
        string tmp=path+".tmp";
        var data=ConvertFile(plain,Path.GetFileName(path),master,true);
        using(var file=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None))
        {
            file.Write(data);
            file.Flush(true);
        }
        File.Move(tmp,path,true);
    }
    internal static byte[] JsonBytes(byte[] data)=>data.AsSpan().StartsWith(Encoding.UTF8.Preamble)?data[3..]:data;
    internal static byte[] Read(string path)=>JsonBytes(ConvertFile(File.ReadAllBytes(path),Path.GetFileName(path),master,false));
    internal static void Log(Exception e)=>Write(FileAt("error.log"),Encoding.UTF8.GetBytes(e.ToString()));

    internal static string DbKey(byte[]? root,bool sites)
    {
        if(root==null)return "''";
        var key=Derive(root,sites?"sites":"traffic");
        try{return "\"x'"+Convert.ToHexString(key)+"'\"";}
        finally{CryptographicOperations.ZeroMemory(key);}
    }
    internal static SqliteConnection Open(string path,SqliteOpenMode mode,bool sites=false)
        =>OpenWith(path,mode,master,sites);
    internal static SqliteConnection OpenWith(string path,SqliteOpenMode mode,byte[]? root,bool sites)
    {
        var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Mode=mode,Pooling=false}.ToString());
        try
        {
            db.Open();
            using var cmd=db.CreateCommand();
            if(root!=null)
            {
                cmd.CommandText="PRAGMA cipher_version";
                if(cmd.ExecuteScalar() is not string {Length:>0})throw new InvalidOperationException("SQLCipher unavailable");
                cmd.CommandText="PRAGMA key="+DbKey(root,sites);
                cmd.ExecuteNonQuery();
            }
            cmd.CommandText="PRAGMA temp_store=MEMORY; SELECT count(*) FROM sqlite_master";
            cmd.ExecuteScalar();
            return db;
        }
        catch{db.Dispose();throw;}
    }
}
