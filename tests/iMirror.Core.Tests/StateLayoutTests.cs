using iMirror.Core.Layout;
using iMirror.Core.State;
using static iMirror.Core.State.MirrorState;
using static iMirror.Core.State.Signal;
using Xunit;

namespace iMirror.Core.Tests;

public sealed class StateLayoutTests
{
    [Theory]
    [InlineData(1, 24)]
    [InlineData(1.25, 30)]
    [InlineData(1.5, 36)]
    [InlineData(1.75, 42)]
    public void OrientationAndChrome(double scale, int margin)
    {
        var area = new PixelRect(-1920, 0, 1920, 1080);
        var p = LayoutCalculator.Calculate(SizePreset.Small, new(498, 1080), area, scale);
        var l = LayoutCalculator.Calculate(SizePreset.Small, new(1920, 886), area, scale);
        Assert.Equal(new PixelRect(-1085, 270, 249, 540), p.Host);
        Assert.Equal(new PixelRect(-1440, 318, 960, 443), l.Host);
        Assert.Equal(32, p.Radius);
        Assert.Equal(57, l.Radius);
        Assert.Equal(24d, DpiMath.Dips(margin, scale));
        foreach (var layout in new[] { p, l })
        {
            var r = layout.Host;
            Assert.Equal(new PixelRect(r.X - margin, r.Y - margin,
                r.Width + 2 * margin, r.Height + 2 * margin), layout.Chrome);
        }
    }

    [Fact]
    public void DraggedHostKeepsItsSizeAndMovesTheChrome()
    {
        var layout = LayoutCalculator.ForHost(new(-700, 40, 249, 540), 1.5);
        Assert.Equal(new PixelRect(-700, 40, 249, 540), layout.Host);
        Assert.Equal(new PixelRect(-736, 4, 321, 612), layout.Chrome);
        Assert.Equal(32, layout.Radius);
        Assert.Throws<ArgumentOutOfRangeException>(() => LayoutCalculator.ForHost(default, 1));
    }

    [Fact]
    public void RotationTurnsAroundTheCurrentCenterAndBack()
    {
        var area = new PixelRect(0, 0, 1920, 1080);
        var portrait = new PixelRect(900, 300, 249, 540);
        var landscape = LayoutCalculator.CalculateAround(SizePreset.Small, new(1920, 886), area, 1, portrait).Host;
        Assert.Equal(new PixelRect(544, 349, 960, 443), landscape);
        Assert.Equal(portrait, LayoutCalculator.CalculateAround(SizePreset.Small, new(498, 1080), area, 1, landscape).Host);
    }

    [Fact]
    public void ChangingSizeRepeatedlyDoesNotDrift()
    {
        var area = new PixelRect(0, 0, 1920, 1140);
        var start = LayoutCalculator.Calculate(SizePreset.Medium, new(498, 1080), area, 1.25).Host;
        var host = start;
        for (int n = 0; n < 50; n++)
        {
            foreach (var size in new[] { SizePreset.Large, SizePreset.Small, SizePreset.Medium })
                host = LayoutCalculator.CalculateAround(size, new(498, 1080), area, 1.25, host).Host;
        }

        Assert.Equal(start, host);
    }

    [Theory]
    [InlineData(0, 500, 24, 549)]
    [InlineData(1700, 0, 936, 49)]
    public void RotationAtAScreenEdgeStaysInsideTheWorkArea(int x, int y, int expectedX, int expectedY)
    {
        var host = LayoutCalculator.CalculateAround(SizePreset.Small, new(1920, 886),
            new(0, 0, 1920, 1080), 1, new(x, y, 249, 540)).Host;
        Assert.Equal(new PixelRect(expectedX, expectedY, 960, 443), host);
    }

    [Fact]
    public void PresetsAndBounds()
    {
        var area = new PixelRect(0, 0, 1920, 1080);
        Assert.Equal(756, LayoutCalculator.Calculate(SizePreset.Medium, new(498, 1080), area, 1).Host.Height);
        Assert.Equal(1728, LayoutCalculator.Calculate(SizePreset.Large, new(1920, 886), area, 1).Host.Width);
        Assert.Equal(300, LayoutCalculator.Calculate(SizePreset.Large, new(498, 1080), new(0, 0, 300, 1080), 1).Chrome.Width);
        Assert.Throws<ArgumentOutOfRangeException>(() => LayoutCalculator.Calculate(SizePreset.Small, default, area, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => DpiMath.Pixels(24, double.NaN));
    }

    [Fact]
    public void SessionTransitions()
    {
        var machine = new MirrorStateMachine(false);
        MirrorState Send(Signal s) => machine.Apply(s, TimeSpan.Zero);
        Assert.Equal(EngineMissing, machine.State);
        Assert.Equal(Starting, Send(Retry));
        Assert.Equal(Advertising, Send(Ready));
        foreach (var signal in new[] { EmbedTimeout, Disconnect })
        {
            Assert.Equal(Connected, Send(Connect));
            Assert.Equal(Advertising, Send(signal));
        }
        Send(Connect);
        Assert.Equal(Streaming, Send(Embedded));
        Assert.Equal(Streaming, Send(Resize));
        Assert.Equal(Advertising, Send(Disconnect));
        Assert.Equal(Stopped, Send(Quit));
        Assert.Equal(Stopped, Send(Retry));
    }

    [Theory]
    [InlineData(0, Exit)]
    [InlineData(1, Exit)]
    [InlineData(2, Exit)]
    [InlineData(3, Exit)]
    [InlineData(3, Watchdog)]
    [InlineData(3, Quit)]
    public void FailureAndQuit(int steps, Signal trigger)
    {
        var machine = new MirrorStateMachine(true);
        foreach (var s in new[] { Ready, Connect, Embedded }.Take(steps))
            machine.Apply(s, default);
        Assert.Equal(trigger == Quit ? Stopped : Recovering, machine.Apply(trigger, default));
    }

    [Fact]
    public void BackoffIsBounded()
    {
        var machine = new MirrorStateMachine(true);
        var now = TimeSpan.FromSeconds(11);
        foreach (int delay in new[] { 1, 2, 4, 8, 16 })
        {
            Assert.Equal(Recovering, machine.Apply(Exit, now));
            now += TimeSpan.FromSeconds(delay);
            Assert.Equal(now, machine.Deadline);
            Assert.Equal(Recovering, machine.Apply(Tick, now - TimeSpan.FromTicks(1)));
            Assert.Equal(delay == 16 ? Error : Starting, machine.Apply(Tick, now));
        }
        Assert.Equal(Starting, machine.Apply(Retry, now));
        machine.Apply(Exit, now);
        Assert.Equal(now + TimeSpan.FromSeconds(1), machine.Deadline);
    }
}
