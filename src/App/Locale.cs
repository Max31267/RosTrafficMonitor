global using static RTN.Locale;

namespace RTN;
static class Locale
{
    static readonly Dictionary<string, string> Russian = Read("ru");
    static readonly Dictionary<string, string> Override = Read(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    static Dictionary<string, string> Read(string name)
    {
        var file = Path.Combine(AppContext.BaseDirectory, name + ".json");
        return File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? new() : new();
    }

    public static string L(string key, params object[] args)
    {
        var format = Override.GetValueOrDefault(key, Russian.GetValueOrDefault(key, key));
        return args.Length == 0 ? format : string.Format(CultureInfo.CurrentCulture, format, args);
    }
}
