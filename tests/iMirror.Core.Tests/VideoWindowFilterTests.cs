using iMirror.Core.Engine;
using Xunit;

namespace iMirror.Core.Tests;

public sealed class VideoWindowFilterTests
{
    [Fact]
    public void OnlyAcceptsTheVisibleTopLevelWindowOfTheCurrentReceiver()
    {
        var filter = new VideoWindowFilter(42, "SyntheticClass");
        var target = new WindowCandidate(1, 42, "SyntheticClass", true, true);
        Assert.Equal(VideoWindowMatch.Match, filter.Evaluate(target));
        Assert.Equal(VideoWindowMatch.InvalidHandle, filter.Evaluate(default));
        Assert.Equal(VideoWindowMatch.WrongProcess, filter.Evaluate(target with { ProcessId = 41 }));
        Assert.Equal(VideoWindowMatch.NotTopLevel, filter.Evaluate(target with { IsTopLevel = false }));
        Assert.Equal(VideoWindowMatch.WrongClass, filter.Evaluate(target with { ClassName = "Other" }));
        Assert.Equal(VideoWindowMatch.NotVisible, filter.Evaluate(target with { IsVisible = false }));
    }

    [Fact]
    public void NoFallbackForUnknownProcessOrClass()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new VideoWindowFilter(0, "SyntheticClass"));
        Assert.Throws<ArgumentException>(() => new VideoWindowFilter(42, " "));
    }
}
