using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class CoreResultTests
{
    [Fact]
    public void Success_is_ok_and_has_no_error()
    {
        var result = CoreResult<string>.Success("abc");

        Assert.True(result.Ok);
        Assert.Equal("abc", result.Value);
        Assert.Null(result.Error);
        Assert.Null(result.Line);
        Assert.Null(result.Column);
    }

    [Fact]
    public void Fail_is_not_ok_and_keeps_position()
    {
        var result = CoreResult<string>.Fail("bad", 2, 4);

        Assert.False(result.Ok);
        Assert.Null(result.Value);
        Assert.Equal("bad", result.Error);
        Assert.Equal(2, result.Line);
        Assert.Equal(4, result.Column);
    }
}
