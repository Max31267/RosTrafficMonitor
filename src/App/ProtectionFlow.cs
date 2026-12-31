using Microsoft.Data.Sqlite;
using System.Security.Cryptography;

namespace RTN;

static class ProtectionFlow
{
    internal const int ChangeBase=70;
    internal static string Label(Protection mode)=>L("Vault"+mode);
    internal static string? Prompt(string title,bool confirm=false)
    {
        using var form=new Forms.Form
        {
            Text=title,ClientSize=new System.Drawing.Size(440,confirm?234:172),
            FormBorderStyle=Forms.FormBorderStyle.FixedDialog,StartPosition=Forms.FormStartPosition.CenterScreen,
            MaximizeBox=false,MinimizeBox=false,AutoScaleMode=Forms.AutoScaleMode.Dpi
        };
        var note=new Forms.Label{Left=18,Top=15,Width=400,Height=46,Text=L(confirm?"VaultNew":"VaultPrompt")};
        var entry=new Forms.TextBox{Left=18,Top=65,Width=400,UseSystemPasswordChar=true,MaxLength=512};
        var again=new Forms.TextBox{Left=18,Top=124,Width=400,UseSystemPasswordChar=true,MaxLength=512,Visible=confirm};
        var accept=new Forms.Button{Left=182,Top=form.ClientSize.Height-53,Width=114,Height=34,Text=L("VaultContinue")};
        var cancel=new Forms.Button{Left=304,Top=accept.Top,Width=114,Height=34,Text=L("VaultCancel"),DialogResult=Forms.DialogResult.Cancel};
        form.Controls.AddRange([note,entry,new Forms.Label{Left=18,Top=100,Width=395,Text=L("VaultRepeat"),Visible=confirm},again,accept,cancel]);
        form.AcceptButton=accept;form.CancelButton=cancel;
        accept.Click+=(_,_)=>{
            if(confirm && (entry.Text.Length<12 || string.IsNullOrWhiteSpace(entry.Text) || entry.Text!=again.Text))
            {note.Text=L("VaultMismatch");return;}
            form.DialogResult=Forms.DialogResult.OK;
        };
        return form.ShowDialog()==Forms.DialogResult.OK?entry.Text:null;
    }

    internal static void Verify(byte[]? key)
    {
        foreach(string name in new[]{"traffic.db","sites.db"})
            if(File.Exists(FileAt(name)))
                using(Vault.OpenWith(FileAt(name),SqliteOpenMode.ReadOnly,key,name=="sites.db")){}
        if(File.Exists(FileAt("settings.json")))
        {
            var data=Vault.JsonBytes(Vault.ConvertFile(File.ReadAllBytes(FileAt("settings.json")),"settings.json",key,false));
            if(key!=null){using var json=JsonDocument.Parse(data);}
            else if(data.AsSpan().StartsWith("RTN1"u8))throw new CryptographicException();
        }
    }

    internal static bool Start()
    {
        VaultMigration.Resume();
        while(true)
        {
            try
            {
                if(!File.Exists(Vault.PathName)){Verify(null);return true;}
                var descriptor=File.ReadAllBytes(Vault.PathName);
                var mode=Vault.ReadMode(descriptor);
                var pass=mode==Protection.Password?Prompt(L("VaultUnlock")):"";
                if(pass==null)return false;
                var key=Vault.Unlock(descriptor,pass);
                Verify(key);
                Vault.Set(mode,key);
                return true;
            }
            catch(Exception e) when(e is CryptographicException or SqliteException or JsonException)
            {
                var response=MessageBox.Show(L("VaultFailed"),L("VaultTitle"),MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Warning,MessageBoxResult.Cancel);
                if(response==MessageBoxResult.Cancel)return false;
                if(response==MessageBoxResult.Yes)continue;
                try
                {
                    var recovered=ImportKey();
                    if(recovered==null)return false;
                    Verify(recovered);
                    if(!File.Exists(FileAt("traffic.db")) && !File.Exists(FileAt("settings.json")) && !File.Exists(FileAt("sites.db")))
                        throw new CryptographicException();
                    var pass=Prompt(L("VaultReset"),true);
                    if(pass==null)return false;
                    ReplaceDescriptor(Protection.Password,recovered,pass);
                    Vault.Set(Protection.Password,recovered);
                    return true;
                }
                catch(Exception){MessageBox.Show(L("VaultRecoveryError"),L("VaultTitle"));}
            }
        }
    }

    internal static void ReplaceDescriptor(Protection mode,byte[] key,string password)
    {
        var blob=Vault.Protect(mode,key,password);
        var verified=Vault.Unlock(blob,password);
        try{if(!CryptographicOperations.FixedTimeEquals(key,verified))throw new CryptographicException();}
        finally{CryptographicOperations.ZeroMemory(verified);}
        var tmp=Vault.PathName+".new-"+Guid.NewGuid().ToString("N");
        using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            file.Write(blob);
            file.Flush(true);
        }
        File.Move(tmp,Vault.PathName,true);
    }

    internal static bool Authenticate()
    {
        if(Vault.Mode!=Protection.Password)return true;
        var pass=Prompt(L("VaultUnlock"));
        if(pass==null)return false;
        try
        {
            var key=Vault.Unlock(File.ReadAllBytes(Vault.PathName),pass);
            try{return CryptographicOperations.FixedTimeEquals(key,Vault.Key!);}
            finally{CryptographicOperations.ZeroMemory(key);}
        }
        catch(CryptographicException){MessageBox.Show(L("VaultIncorrect"),L("VaultTitle"));return false;}
    }

    internal static void ExportKey()
    {
        if(Vault.Key==null || !Authenticate())return;
        using var dlg=new Forms.SaveFileDialog{FileName="RTN-recovery.rtnkey",Filter=L("VaultFilter"),OverwritePrompt=true};
        if(dlg.ShowDialog()!=Forms.DialogResult.OK)return;
        var password=Prompt(L("VaultRecoveryPass"),true);
        if(password==null)return;
        var file=dlg.FileName;
        if(Path.GetFullPath(file).StartsWith(Path.GetFullPath(Home)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(L("VaultOutside"));
        var blob=Vault.Wrap(Vault.Key,password,"recovery");
        var tmp=file+"."+Guid.NewGuid().ToString("N");
        using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {stream.Write(blob);stream.Flush(true);}
        var verified=Vault.Unwrap(File.ReadAllBytes(tmp),password,"recovery");
        try{if(!CryptographicOperations.FixedTimeEquals(verified,Vault.Key))throw new CryptographicException();}
        finally{CryptographicOperations.ZeroMemory(verified);}
        File.Move(tmp,file,true);
        MessageBox.Show(L("VaultSaved"),L("VaultTitle"));
    }
    static byte[]? ImportKey()
    {
        using var dialog=new Forms.OpenFileDialog{Filter=L("VaultFilter")};
        if(dialog.ShowDialog()!=Forms.DialogResult.OK)return null;
        if(new FileInfo(dialog.FileName).Length!=80)throw new CryptographicException();
        var password=Prompt(L("VaultRecoveryPass"));
        return password==null?null:Vault.Unwrap(File.ReadAllBytes(dialog.FileName),password,"recovery");
    }
    internal static bool RestoreBackup(string file)
    {
        byte[]? foreign=null;
        try
        {
            try{using var probe=Vault.Open(file,SqliteOpenMode.ReadOnly);}
            catch(SqliteException ex) when(ex.SqliteErrorCode==26)
            {
                Span<byte> header=new byte[16];
                using(var stream=File.OpenRead(file))stream.ReadExactly(header);
                if(Vault.Key!=null && header.StartsWith("SQLite format 3"u8))
                {
                    Store.Restore(file,null);
                    return true;
                }
                if(MessageBox.Show(L("VaultImport"),L("VaultTitle"),MessageBoxButton.YesNo,
                    MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
                foreign=ImportKey();
                if(foreign==null)return false;
            }
            Store.Restore(file,foreign??Vault.Key);
            return true;
        }
        finally{if(foreign!=null)CryptographicOperations.ZeroMemory(foreign);}
    }

    internal static void Change(Protection mode)
    {
        if(!Authenticate())return;
        var pass=mode==Protection.Password?Prompt(L("VaultReset"),true):"";
        if(pass==null)return;
        using var view=new Forms.Form{Text=L("VaultTitle"),ClientSize=new System.Drawing.Size(435,104),
            StartPosition=Forms.FormStartPosition.CenterScreen,ControlBox=false,FormBorderStyle=Forms.FormBorderStyle.FixedDialog};
        view.Controls.Add(new Forms.Label{Left=18,Top=14,Width=400,Height=48,Text=L("VaultWorking")});
        view.Controls.Add(new Forms.ProgressBar{Left=18,Top=68,Width=400,Style=Forms.ProgressBarStyle.Marquee});
        Exception? error=null;
        bool finished=false;
        view.FormClosing+=(_,e)=>e.Cancel=!finished;
        view.Shown+=async (_,_)=>{
            try
            {
                await Task.Run(()=>{
                    if(mode!=Protection.Plain && Vault.Key!=null)ReplaceDescriptor(mode,Vault.Key,pass);
                    else VaultMigration.Change(mode,pass);
                });
                if(mode!=Protection.Plain)Vault.Set(mode,Vault.Key);
            }
            catch(Exception ex){error=ex;}
            finally{finished=true;view.Close();}
        };
        view.ShowDialog();
        if(error!=null)throw new IOException(L("VaultMigrationError",error.Message),error);
        if(mode!=Protection.Plain && MessageBox.Show(L("VaultOffer"),L("VaultTitle"),MessageBoxButton.YesNo)==MessageBoxResult.Yes)
            ExportKey();
    }
}
