using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimpleStretch.Core;

public sealed class GameProfile
{
    public string Exe { get; set; } = "";

    public string Label { get; set; } = "";

    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 960;

    public bool Enabled { get; set; } = true;

    public bool StretchOnly { get; set; }

    [JsonIgnore]
    public string ProcessName =>
        Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Exe[..^4] : Exe;

    [JsonIgnore]
    public string ResolutionText => StretchOnly ? "keep game res" : $"{Width}x{Height}";
}

public sealed class AppSettings
{
    public List<GameProfile> Games { get; set; } = new();

    public int LastWidth { get; set; } = 1280;
    public int LastHeight { get; set; } = 960;
    public string? LastDisplayKey { get; set; }
    public bool LastStretchOnly { get; set; }

    public bool MinimizeToTray { get; set; } = true;
    public bool ConfirmOnApply { get; set; } = true;
    public bool AutoSwitchEnabled { get; set; } = true;

    public bool ShowPreview { get; set; } = true;

    public int PreviewScene { get; set; }

    public string? PreviewImagePath { get; set; }

    public bool TrayHintShown { get; set; }

    public int ScalingMethod { get; set; }

    public bool SetupVerified { get; set; }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SimpleStretch");

    public static string FilePath => Path.Combine(Folder, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch
        {
        }
    }
}
