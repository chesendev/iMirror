using System.Collections.Immutable;
using System.Text.Json;
using iMirror.Core.Layout;
using iMirror.Core.Settings;
using Xunit;

namespace iMirror.Core.Tests;

public sealed class AppSettingsTests
{
    [Fact]
    public void KeepsOnePositionPerMonitor()
    {
        var settings = new AppSettings().WithPosition("A", new(10, 20)).WithPosition("B", new(30, 40)).WithPosition("A", new(11, 21));
        Assert.Equal("A", settings.LastMonitor);
        Assert.Equal(new PixelPoint(11, 21), settings.Centers["A"]);
        Assert.Equal(new PixelPoint(30, 40), settings.Centers["B"]);
    }

    [Fact]
    public void AnUnchangedPositionIsTheSameInstance()
    {
        var settings = new AppSettings().WithPosition("A", new(10, 20));
        Assert.Same(settings, settings.WithPosition("A", new(10, 20)));
    }

    [Fact]
    public void SurvivesJson()
    {
        var settings = new AppSettings { Size = SizePreset.Large, IsPinned = true }.WithPosition(@"\\.\DISPLAY1", new(-5, 6));
        var loaded = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
        Assert.Equal(settings.Size, loaded.Size);
        Assert.True(loaded.IsPinned);
        Assert.Equal(new PixelPoint(-5, 6), loaded.Centers[loaded.LastMonitor!]);
    }

    [Fact]
    public void RepairsBadValues()
    {
        var repaired = JsonSerializer.Deserialize<AppSettings>("""{"Size":42,"Centers":null}""")!.Sanitized();
        Assert.Equal(SizePreset.Medium, repaired.Size);
        Assert.Equal(ImmutableDictionary<string, PixelPoint>.Empty, repaired.Centers);
    }
}
