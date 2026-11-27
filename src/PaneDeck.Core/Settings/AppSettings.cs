namespace PaneDeck.Core.Settings;

/// <summary>
/// 用户设置。字段增删要同步提升 <see cref="SchemaVersion"/> 并写迁移。
/// </summary>
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    public bool ShowHiddenFiles { get; set; }

    public bool RestoreSession { get; set; } = true;

    public double FontSize { get; set; } = 13;

    public string DefaultView { get; set; } = "details";

    public static AppSettings CreateDefault() => new();
}
