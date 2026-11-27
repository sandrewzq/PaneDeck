using System.Text;

namespace PaneDeck.Core.Files;

public readonly record struct NameValidation(bool IsValid, string? Error)
{
    public static NameValidation Ok { get; } = new(true, null);

    public static NameValidation Fail(string error) => new(false, error);
}

/// <summary>
/// macOS 文件名校验。拒绝路径分隔符、NUL、Finder 不接受的冒号、
/// 以及空名称和超过 255 字节的 UTF-8 名称。
/// </summary>
public static class NameValidator
{
    public const int MaxUtf8Bytes = 255;

    public static NameValidation Validate(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return NameValidation.Fail("名称不能为空");
        }

        if (name is "." or "..")
        {
            return NameValidation.Fail("名称不能是 . 或 ..");
        }

        if (name.Contains('/') ||
            name.Contains('\0') ||
            name.Contains(':') ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return NameValidation.Fail("名称不能包含 /、: 或控制字符");
        }

        if (Encoding.UTF8.GetByteCount(name) > MaxUtf8Bytes)
        {
            return NameValidation.Fail("名称超过 255 字节");
        }

        return NameValidation.Ok;
    }

    /// <summary>大小写不敏感地判断两个名称是否指向同一项（APFS 默认不区分大小写）。</summary>
    public static bool NamesEqual(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
