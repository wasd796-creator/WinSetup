using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinSetup;

public sealed class AppItem
{
    public string Id { get; set; } = "";            // уникальный ключ (профиль, ярлык автозагрузки)
    public string WingetId { get; set; } = "";      // id пакета winget; если пуст, берётся Id
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public bool SupportsLocation { get; set; }
    public string? Override { get; set; }
    public string? AutostartTarget { get; set; }
    public string? DirectUrl { get; set; }          // прямая ссылка на .exe/.msi вместо winget
    public string? SilentArgs { get; set; }         // ключи тихой установки для directUrl
    public string? GithubRepo { get; set; }         // "owner/repo" — установка из GitHub Releases
    public string? AssetPattern { get; set; }       // маска файла релиза, напр. "*.zip"; пусто — первый .exe/.msi/.zip
    public string? ExtractTo { get; set; }          // папка по умолчанию для распаковки .zip
    public string? Domain { get; set; }             // домен для фавикона; кэш — icons/<domain>.png рядом с exe
    public string? Icon { get; set; }               // ключ иконки, если у нескольких программ общий домен
    public List<string>? DriverClasses { get; set; } // классы драйверов Windows Update: Display, Media, Net, System, SCSIAdapter

    [JsonIgnore]
    public string? IconKey => string.IsNullOrWhiteSpace(Icon) ? Domain : Icon;

    // GitHub Releases или directUrl без wingetId — winget не используется
    [JsonIgnore]
    public bool IsGitHub => !string.IsNullOrWhiteSpace(GithubRepo);

    [JsonIgnore]
    public bool IsDriver => DriverClasses is { Count: > 0 };

    [JsonIgnore]
    public string EffectiveWingetId =>
        IsGitHub || IsDriver ? ""
        : !string.IsNullOrWhiteSpace(WingetId) ? WingetId.Trim()
        : string.IsNullOrWhiteSpace(DirectUrl) ? Id
        : "";

    [JsonIgnore]
    public bool IsDirect => EffectiveWingetId.Length == 0 && !IsGitHub && !IsDriver && !string.IsNullOrWhiteSpace(DirectUrl);

    // ID из Microsoft Store — 12 или 14 букв/цифр; такие пакеты winget ставит с источником msstore
    [JsonIgnore]
    public bool IsStore => EffectiveWingetId.Length is 12 or 14 && EffectiveWingetId.All(char.IsLetterOrDigit);
}

public sealed class Preset
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public List<string> Apps { get; set; } = new();
}

public sealed class CatalogData
{
    public List<AppItem> Apps { get; set; } = new();
    public List<Preset> Presets { get; set; } = new();
}

public sealed class Profile
{
    public List<string> Order { get; set; } = new();
    public List<string> Selected { get; set; } = new();
    public Dictionary<string, string> Locations { get; set; } = new();
    public Dictionary<string, string> Overrides { get; set; } = new();
    public List<string> Autostart { get; set; } = new();
    public string Architecture { get; set; } = "";
    public string Version { get; set; } = "";
    public string Category { get; set; } = "";
    public string Preset { get; set; } = "";
    public bool ForceReinstall { get; set; }
}

public static class Catalog
{
    // В single-file exe рабочий каталог может быть другим, поэтому только AppContext.BaseDirectory
    private static string BaseDir => AppContext.BaseDirectory;
    private static string AppsPath => Path.Combine(BaseDir, "apps.json");
    private static string ProfilePath => Path.Combine(BaseDir, "profile.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // кириллица в файле остаётся читаемой
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static CatalogData LoadApps()
    {
        if (!File.Exists(AppsPath))
            throw new FileNotFoundException($"Не найден каталог программ: {AppsPath}");
        var data = JsonSerializer.Deserialize<CatalogData>(File.ReadAllText(AppsPath), JsonOpts)
                   ?? throw new InvalidDataException("apps.json пуст или имеет неверный формат.");
        data.Apps ??= new();
        data.Presets ??= new();
        data.Apps = data.Apps.Where(a => !string.IsNullOrWhiteSpace(a.Id)).ToList();
        return data;
    }

    public static Profile? LoadProfile()
    {
        if (!File.Exists(ProfilePath)) return null;
        try { return JsonSerializer.Deserialize<Profile>(File.ReadAllText(ProfilePath), JsonOpts); }
        catch (Exception) { return null; } // битый профиль не должен мешать запуску
    }

    public static void SaveProfile(Profile profile) =>
        File.WriteAllText(ProfilePath, JsonSerializer.Serialize(profile, JsonOpts));
}
