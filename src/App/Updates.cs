using System.Security.Cryptography;

namespace RTN;

static class ReleaseUpdates
{
    const string Repo = "Max31267/RosTrafficMonitor";
    const string Installer = "RosTrafficMonitor-Setup.exe";
    static readonly System.Net.Http.HttpClient Http = new(new RequestLog("Обновления")) { Timeout = TimeSpan.FromMinutes(10) };
    static ReleaseUpdates() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("RosTrafficMonitor");
    internal enum Choice { Install, Skip, Never }
    internal static bool Confirm(Options options, Choice choice)
    {
        if (choice == Choice.Never)
        {
            options.AutoUpdate = false;
            options.Save();
        }
        return choice == Choice.Install;
    }

    static bool Ask(Options options, string tag)
    {
        Forms.Application.EnableVisualStyles();
        var install = new Forms.TaskDialogCommandLinkButton(L("UpdateInstall"), L("UpdateRestart"));
        var skip = new Forms.TaskDialogCommandLinkButton(L("UpdateSkip"), L("UpdateLater"));
        var never = new Forms.TaskDialogCommandLinkButton(L("UpdateNever"), L("UpdateRestore"));
        var page = new Forms.TaskDialogPage
        {
            Caption = L("Desktop95"),
            Heading = L("UpdateAvailable", tag),
            Text = L("UpdateAsk"),
            AllowCancel = true,
            Buttons = { install, skip, never },
            DefaultButton = skip
        };
        var answer = Forms.TaskDialog.ShowDialog(page);
        return Confirm(options, answer == install ? Choice.Install : answer == never ? Choice.Never : Choice.Skip);
    }

    static bool busy;
    internal static bool InProgress=>busy;
    // Set to false for stable builds.
    static readonly bool Preview = false;

    internal static JsonElement Latest(JsonElement releases, bool preview)
    {
        return releases.EnumerateArray()
            .Where(x => !x.GetProperty("draft").GetBoolean() && (preview || !x.GetProperty("prerelease").GetBoolean()))
            .Select(x => (Release: x, Tag: x.GetProperty("tag_name").GetString() ?? ""))
            .Where(x => Version.TryParse(x.Tag.TrimStart('v'), out var v) && x.Tag == "v" + v)
            .OrderByDescending(x => Version.Parse(x.Tag[1..]))
            .Select(x => x.Release).First();
    }
    public static string Status = L("UpdateReady");

    public static async Task Check(Options options, Action quit, bool manual = false, bool tray = false,CancellationToken lifetime=default)
    {
        if(options.Offline){Status="Автономный режим";return;}
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(options.OnlineToken,lifetime);
        var cancel=linked.Token;
        if (busy || (!manual && !options.AutoUpdate)) return;
        busy = true;
        try
        {
            Status = L("UpdateChecking");
            using var json = JsonDocument.Parse(await Http.GetStringAsync("https://api.github.com/repos/" + Repo + "/releases?per_page=30",cancel));
            cancel.ThrowIfCancellationRequested();
            var release = Latest(json.RootElement, Preview);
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
            if ((!manual && !options.AutoUpdate) || !Ask(options, tag)) return;
            var asset = release.GetProperty("assets").EnumerateArray().Single(x => x.GetProperty("name").GetString() == Installer);
            var digest = asset.GetProperty("digest").GetString() ?? "";
            if (!digest.StartsWith("sha256:") || digest.Length != 71)
                throw new IOException(L("UpdateInvalid"));
            string folder = FileAt(Path.Combine("updates", tag));
            Directory.CreateDirectory(folder);
            Status = L("UpdateDownloading", tag);

            string path = Path.Combine(folder, Installer);
            string url = $"https://github.com/{Repo}/releases/download/{tag}/{Installer}";
            using (var response = await Http.GetAsync(url,cancel))
            {
                response.EnsureSuccessStatusCode();
                using var output = File.Create(path);
                await response.Content.CopyToAsync(output,cancel);
            }
            string hash = await Task.Run(() =>
            {
                using var stream = File.OpenRead(path);
                return Convert.ToHexString(SHA256.HashData(stream));
            });
            if (!hash.Equals(digest[7..], StringComparison.OrdinalIgnoreCase))
                throw new IOException(L("UpdateInvalid"));
            cancel.ThrowIfCancellationRequested();
            var start = new ProcessStartInfo(path) { UseShellExecute = false };
            start.ArgumentList.Add("/SILENT");
            start.ArgumentList.Add("/NORESTART");
            if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.dat")))
                start.ArgumentList.Add("/RTNPortable=1");
            start.ArgumentList.Add("--update");
            start.ArgumentList.Add(CollectorHost.OwnerPid.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(Environment.ProcessPath!);
            start.ArgumentList.Add(tray ? "--tray" : "--window");
            using var process = Process.Start(start) ?? throw new IOException(L("UpdateInvalid"));
            quit();
        }
        catch(OperationCanceledException) when(cancel.IsCancellationRequested){Status="Автономный режим";}
        catch (Exception e)
        {
            Status = L("UpdateError", e.Message);
        }
        finally { busy = false; }
    }

}
