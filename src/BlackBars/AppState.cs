using System.Text.Json;

namespace BlackBars;

public sealed class Settings
{
    public string? MonitorPath { get; set; }
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 960;
    public uint Scaling { get; set; } = (uint)ScalingMode.BlackBars;
    public bool LaunchCs2 { get; set; } = true;
    public bool AutoRestore { get; set; } = true;
}

/// <summary>What the desktop looked like before we changed it, so it can be put back even after a crash.</summary>
public sealed class RestoreInfo
{
    public string MonitorPath { get; set; } = "";
    public string GdiName { get; set; } = "";
    public string FriendlyName { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public uint Scaling { get; set; }
    /// <summary>True if the change had to be written to Windows' display database, so the restore must be too.</summary>
    public bool Persisted { get; set; }
}

public static class AppState
{
    private static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CS2BlackBars");
    private static readonly string SettingsFile = Path.Combine(Dir, "settings.json");
    private static readonly string RestoreFile = Path.Combine(Dir, "restore.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings LoadSettings() => Load<Settings>(SettingsFile) ?? new Settings();
    public static void SaveSettings(Settings s) => Save(SettingsFile, s);

    public static RestoreInfo? LoadRestore() => Load<RestoreInfo>(RestoreFile);
    public static void SaveRestore(RestoreInfo r) => Save(RestoreFile, r);
    public static void ClearRestore()
    {
        try { File.Delete(RestoreFile); } catch { /* ignore */ }
    }

    private static T? Load<T>(string file) where T : class
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize<T>(File.ReadAllText(file)) : null; }
        catch { return null; }
    }

    private static void Save<T>(string file, T value)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(file, JsonSerializer.Serialize(value, Json));
    }
}
