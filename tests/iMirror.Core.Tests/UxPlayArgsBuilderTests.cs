using iMirror.Core.Engine;
using Xunit;

namespace iMirror.Core.Tests;

public sealed class UxPlayArgsBuilderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProfilesMatchTheReceiverContract(bool diagnostics)
    {
        string[] expected =
        [
            "-n", "iMirror", "-nh", "-p", "-fps", "60",
            "-vs", "d3d11videosink fullscreen-toggle-mode=none force-aspect-ratio=true",
            "-as", "wasapisink"
        ];
        if (diagnostics)
        {
            expected = [.. expected, "-FPSdata", "-d"];
        }

        Assert.Equal(expected, UxPlayArgsBuilder.Build(new(Diagnostics: diagnostics)));
    }

    [Theory]
    [InlineData("İzmir – Chesen’in iPhone’u")]
    [InlineData("Living Room -d")]
    [InlineData("Desk \"A\"")]
    public void NameStaysOneLiteralArgument(string name)
    {
        var args = UxPlayArgsBuilder.Build(new(name));
        Assert.Equal(10, args.Count);
        Assert.Equal(name, args[1]);
        Assert.DoesNotContain("-d", args);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(" -nohold")]
    [InlineData("room\0other")]
    [InlineData("room\nother")]
    public void RejectsInvalidNames(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => UxPlayArgsBuilder.Build(new(name)));
    }
}
