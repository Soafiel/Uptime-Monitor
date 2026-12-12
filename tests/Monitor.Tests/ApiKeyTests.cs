using Monitor.Api;
using Xunit;

namespace Monitor.Tests;

public class ApiKeyTests
{
    [Fact]
    public void Matches_ReturnsTrue_ForEqualKeys()
    {
        Assert.True(ApiKey.Matches("secret", "secret"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Secret")]
    [InlineData("secret ")]
    [InlineData("other")]
    public void Matches_ReturnsFalse_ForDifferentKeys(string provided)
    {
        Assert.False(ApiKey.Matches(provided, "secret"));
    }

    [Fact]
    public void Matches_ReturnsFalse_WhenKeyIsMissing()
    {
        Assert.False(ApiKey.Matches(null, "secret"));
    }
}
