using System.Text.Json;
using System.Text.Json.Serialization;
using PaneDeck.Core.Layout;

namespace PaneDeck.Core.Settings;

/// <summary>
/// 单个窗口的恢复信息。路径只保存字符串，恢复时由界面层校验目录是否仍存在。
/// Version 5 起保存每个窗格的标签页与分隔条比例；旧版 leftPath/rightPath、v3 PanePaths 与 v4 标签页仍可读取。
/// </summary>
public sealed record WindowSession(
    string? LeftPath = null,
    string? RightPath = null,
    int? X = null,
    int? Y = null,
    double? Width = null,
    double? Height = null,
    bool IsMaximized = false,
    PaneLayout? Layout = null,
    string?[]? PanePaths = null,
    int ActivePaneIndex = 0,
    string?[][]? PaneTabs = null,
    int[]? ActiveTabIndices = null,
    double? ColumnRatio = null,
    double? RowRatio = null)
{
    [JsonIgnore]
    public IReadOnlyList<string?> EffectivePanePaths =>
        PanePaths is { Length: > 0 }
            ? PanePaths
            : [LeftPath, RightPath];

    [JsonIgnore]
    public IReadOnlyList<IReadOnlyList<string?>> EffectivePaneTabs =>
        PaneTabs is { Length: > 0 }
            ? PaneTabs.Select(tabs => (IReadOnlyList<string?>)(tabs ?? [])).ToArray()
            : EffectivePanePaths
                .Select(path => (IReadOnlyList<string?>)new string?[] { path })
                .ToArray();

    [JsonIgnore]
    public IReadOnlyList<int> EffectiveActiveTabIndices =>
        ActiveTabIndices is { Length: > 0 }
            ? ActiveTabIndices
            : new int[EffectivePaneTabs.Count];

    [JsonIgnore]
    public double EffectiveColumnRatio =>
        ColumnRatio is > 0.05 and < 0.95 ? ColumnRatio.Value : 0.5;

    [JsonIgnore]
    public double EffectiveRowRatio =>
        RowRatio is > 0.05 and < 0.95 ? RowRatio.Value : 0.5;

    [JsonIgnore]
    public PaneLayout EffectiveLayout =>
        Layout ?? (EffectivePanePaths.Count switch
        {
            1 => PaneLayout.Single,
            >= 4 => PaneLayout.Quad,
            _ => PaneLayout.TwoColumns,
        });
}

/// <summary>
/// 会话文件。Version 5 起保存窗口列表，每个窗口带布局、窗格路径、标签页和分隔条比例。
/// 更早的根级 leftPath/rightPath 文件仍可读取。
/// </summary>
public sealed record SessionState
{
    public int Version { get; init; } = 5;

    public IReadOnlyList<WindowSession> Windows { get; init; } = [];

    public string? LeftPath { get; init; }

    public string? RightPath { get; init; }

    [JsonIgnore]
    public IReadOnlyList<WindowSession> EffectiveWindows =>
        Windows.Count > 0
            ? Windows
            : LeftPath is null && RightPath is null
                ? []
                : [new WindowSession(LeftPath, RightPath)];
}

/// <summary>
/// 会话文件存储。损坏或缺失时返回 null，由调用方回落到默认目录。
/// </summary>
public sealed class JsonSessionStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly object _gate = new();
    private readonly string _path;

    public JsonSessionStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = System.IO.Path.GetFullPath(path);
    }

    public string Path => _path;

    public SessionState? Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            try
            {
                var json = File.ReadAllText(_path);
                return JsonSerializer.Deserialize<SessionState>(json, SerializerOptions);
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    public void Save(SessionState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        lock (_gate)
        {
            var directory = System.IO.Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = _path + ".tmp";
            try
            {
                var json = JsonSerializer.Serialize(state, SerializerOptions);
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, _path, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }
    }
}
