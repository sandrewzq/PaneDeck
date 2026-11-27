namespace PaneDeck.Core;

/// <summary>
/// 应用使用的固定路径。所有可写数据都在用户目录下，不写进 .app 包。
/// </summary>
public static class AppPaths
{
    public static string HomeDirectory =>
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static string AppDataDirectory =>
        Path.Combine(HomeDirectory, "Library", "Application Support", "PaneDeck");

    public static string LogsDirectory =>
        Path.Combine(HomeDirectory, "Library", "Logs", "PaneDeck");

    public static string SettingsFile => Path.Combine(AppDataDirectory, "settings.json");

    public static string SessionFile => Path.Combine(AppDataDirectory, "session.json");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(AppDataDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}
