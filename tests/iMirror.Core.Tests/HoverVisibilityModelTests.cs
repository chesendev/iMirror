using iMirror.Core.Layout;
using Xunit;

namespace iMirror.Core.Tests.Layout;

public sealed class HoverVisibilityModelTests
{
    private static readonly PixelPoint Inside = new(150, 110);
    private static readonly PixelPoint Outside = new(0, 0);

    private static HoverState Step(
        HoverState state, int ms, PixelPoint cursor,
        bool focus = false, bool shown = true, double scale = 1.0) =>
        HoverVisibilityModel.Evaluate(state, new HoverInput(
            TimeSpan.FromMilliseconds(ms), cursor,
            new PixelRect(100, 100, 300, 600), new PixelRect(100, 100, 300, 40),
            scale, focus, shown));

    [Fact]
    public void Hides_at_600ms_without_extending_deadline()
    {
        var s = Step(HoverState.Initial, 0, Inside);
        s = Step(s, 100, Outside);
        Assert.Equal(HoverPhase.PendingHide, s.Phase);
        Assert.True(Step(s, 699, Outside).IsVisible);
        s = Step(s, 700, Outside);
        Assert.Equal(HoverPhase.Hidden, s.Phase);
        Assert.True(s.IsClickThrough);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reentry_or_focus_cancels_and_restarts_delay(bool byFocus)
    {
        var s = Step(Step(HoverState.Initial, 0, Inside), 100, Outside);
        s = Step(s, 600, byFocus ? Outside : Inside, focus: byFocus);
        Assert.Null(s.HideAt);
        Assert.Equal(TimeSpan.FromMilliseconds(1250), Step(s, 650, Outside).HideAt);
    }

    [Fact]
    public void Focus_reveals_and_retains_bar()
    {
        var s = Step(HoverState.Initial, 0, Outside, focus: true);
        Assert.Equal(HoverPhase.Visible, Step(s, 5000, Outside, focus: true).Phase);
    }

    [Fact]
    public void Hiding_host_resets_and_showing_resumes_polling()
    {
        var s = Step(HoverState.Initial, 0, Inside);
        s = Step(s, 50, Inside, focus: true, shown: false);
        Assert.Equal(HoverState.Initial, s);
        s = Step(s, 100, Outside);
        Assert.True(s.IsPollingEnabled);
        Assert.False(s.IsVisible);
    }

    [Theory]
    [InlineData(1.0, 147, true)]
    [InlineData(1.0, 148, false)]
    [InlineData(1.5, 171, true)]
    [InlineData(1.5, 172, false)]
    public void Zone_uses_physical_pixels(double scale, int y, bool visible) =>
        Assert.Equal(visible, Step(HoverState.Initial, 0, new(150, y), scale: scale).IsVisible);
}
