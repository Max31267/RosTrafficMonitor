using System.Security.Cryptography;

namespace RTN;

static class ReleaseUpdates
{
    const string Repo = "Max31267/RosTrafficMonitor";
    const string Installer = "RosTrafficMonitor-Setup.exe";
    static readonly System.Net.Http.HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };
    static ReleaseUpdates() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("RosTrafficMonitor");
    static long next;
    static bool busy;
    public static string Status = L("UpdateReady");

    public static async Task Check(Options options, Action quit, bool manual = false, bool tray = false)
    {
        if (busy || (!manual && (!options.AutoUpdate || Now < next))) return;
        busy = true;
        next = Now + 21600;
        try
        {
            Status = L("UpdateChecking");
            using var json = JsonDocument.Parse(await Http.GetStringAsync("https://api.github.com/repos/" + Repo + "/releases/latest"));
            var release = json.RootElement;
            string tag = release.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v'), out var version) || tag != "v" + version)
                throw new IOException(L("UpdateInvalid"));
            var current = typeof(ReleaseUpdates).Assembly.GetName().Version!;
            if (version <= new Version(current.Major, current.Minor, current.Build))
            {
                Status = L("UpdateCurrent");
                return;
            }
            Status = L("UpdateAvailable", tag);
            if (!options.AutoUpdate)
            {
                if (!manual || MessageBox.Show(L("UpdateAsk", tag), L("Updates"), MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                    return;
            }
            var asset = release.GetProperty("assets").EnumerateArray().Single(x => x.GetProperty("name").GetString() == Installer);
            var digest = asset.GetProperty("digest").GetString() ?? "";
            if (!digest.StartsWith("sha256:") || digest.Length != 71)
                throw new IOException(L("UpdateInvalid"));
            string folder = FileAt(Path.Combine("updates", tag));
            Directory.CreateDirectory(folder);
            Status = L("UpdateDownloading", tag);

            string path = Path.Combine(folder, Installer);
            string url = $"https://github.com/{Repo}/releases/download/{tag}/{Installer}";
            using (var response = await Http.GetAsync(url))
            {
                response.EnsureSuccessStatusCode();
                using var output = File.Create(path);
                await response.Content.CopyToAsync(output);
            }
            string hash = await Task.Run(() =>
            {
                using var stream = File.OpenRead(path);
                return Convert.ToHexString(SHA256.HashData(stream));
            });
            if (!hash.Equals(digest[7..], StringComparison.OrdinalIgnoreCase))
                throw new IOException(L("UpdateInvalid"));
            if (!manual && !options.AutoUpdate) return;
            var start = new ProcessStartInfo(path) { UseShellExecute = false };
            start.ArgumentList.Add("--update");
            start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(Environment.ProcessPath!);
            start.ArgumentList.Add(tray ? "--tray" : "--window");
            using var process = Process.Start(start) ?? throw new IOException(L("UpdateInvalid"));
            quit();
        }
        catch (Exception e)
        {
            Status = L("UpdateError", e.Message);
        }
        finally { busy = false; }
    }

}
