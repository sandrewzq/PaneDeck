using PaneDeck.Core.Files;
using Xunit;

namespace PaneDeck.Core.Tests.Files;

public sealed class NameValidatorTests
{
    [Theory]
    [InlineData("report.txt")]
    [InlineData("中文 名称")]
    [InlineData(".hidden")]
    public void Validate_AllowsNormalNames(string name)
    {
        Assert.True(NameValidator.Validate(name).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a:b")]
    public void Validate_RejectsInvalidNames(string name)
    {
        Assert.False(NameValidator.Validate(name).IsValid);
    }

    [Fact]
    public void Validate_RejectsTooLongName()
    {
        var name = new string('a', NameValidator.MaxUtf8Bytes + 1);
        Assert.False(NameValidator.Validate(name).IsValid);
    }
}
