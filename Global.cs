global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.IO;
global using System.Net;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Diagnostics;
global using System.Text.Json;
global using System.Globalization;
global using System.Runtime.InteropServices;
global using static RTN.Common;

namespace RTN;
static class Common
{
    public static string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RosTrafficMonitor");
    public static string FileAt(string name) => Path.Combine(Home, name);
    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static long Unix(DateTime local) => new DateTimeOffset(local).ToUnixTimeSeconds();
    public static DateTime Local(long t) => DateTimeOffset.FromUnixTimeSeconds(t).LocalDateTime;
    public static void Atomic(string path, object data)
    {
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(data));
        File.Move(path + ".tmp", path, true);
    }

    public static T Load<T>(string name)
        where T : new()
    {
        var path = FileAt(name);
        if (!File.Exists(path))
            return new();
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path)) ?? new();
        }
        catch (JsonException)
        {
            File.Copy(path, path + Now + ".broken", true);
            return new();
        }
    }
}
