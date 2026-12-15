using iMirror.Core.Engine;
using static iMirror.Core.Engine.EngineEvent;
using Xunit;

namespace iMirror.Core.Tests;

public sealed class UxPlayLogParserTests
{
    [Fact]
    public void EveryCaptureHasAnExactEventSequence()
    {
        var ready = new ServerReady();
        var connect = new ClientConnected();
        var disconnect = new ClientDisconnected();
        var p = new VideoSizeChanged(1290, 2796);
        var l = new VideoSizeChanged(1290, 596);
        var normal = new VideoSizeChanged(498, 1080);
        EngineEvent[] rotated = [ready, connect, p, l, p, l, p, l, p, disconnect];
        Dictionary<string, EngineEvent[]> expected = new()
        {
            ["start-idle.txt"] = [ready],
            ["debug/connect.txt"] = [ready, connect, normal],
            ["connect-rotate-disconnect-from-phone.txt"] = rotated,
            ["connect-rotate-engine-killed.txt"] = [ready, connect, normal, new VideoSizeChanged(1920, 886)],
            ["connect-window-closed.txt"] = [ready, connect, normal, new EngineError("Output window was closed"), disconnect],
            ["session-disconnect-reconnect-lock.txt"] = [.. rotated, connect, p, disconnect]
        };
        string root = Path.Combine(AppContext.BaseDirectory, "captures");
        var files = Directory.GetFiles(root, "*.txt", SearchOption.AllDirectories);
        Assert.Equal(expected.Count, files.Length);
        foreach (var file in files)
        {
            var parser = new UxPlayLogParser();
            var key = Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, '/');
            Assert.Equal(expected[key], File.ReadLines(file).Select(parser.Parse).OfType<EngineEvent>());
        }
    }

    [Fact]
    public void BufferedFramesCannotResizeDuringOrAfterShutdown()
    {
        var parser = new UxPlayLogParser();
        const string late = "gst_h264_parse_update_src_caps:<h264parse2> resolution changed 1920x886";
        parser.Parse("raop_rtp_mirror->running is no longer true");
        Assert.Null(parser.Parse(late));
        Assert.IsType<ClientDisconnected>(parser.Parse("Connection closed on socket 13080"));
        Assert.Null(parser.Parse(late));
        parser.Parse("Initialized server socket(s)");
        Assert.Equal(new VideoSizeChanged(1920, 886), parser.Parse(late));
    }

    [Fact]
    public void NoiseAndIncompleteShutdownAreIgnored()
    {
        var parser = new UxPlayLogParser();
        Assert.Null(parser.Parse("Connection closed on socket 13080"));
        Assert.Null(parser.Parse("*** ERROR: *** invalid ntp_time < gst_audio_pipeline_base_time"));
        Assert.Null(parser.Parse("raop_rtp_mirror->running is no longer true"));
        Assert.IsType<ServerReady>(parser.Parse("Initialized server socket(s)"));
        Assert.Null(parser.Parse("Connection closed on socket 13080"));
        Assert.Null(parser.Parse("gst_h264_parse_update_src_caps:<h264parse2> resolution changed 999999999999x1"));
        var random = new Random(74);
        for (int n = 0; n < 2000; n++)
            Assert.Null(parser.Parse(new string(Enumerable.Range(0, n % 100)
                .Select(_ => (char)random.Next(65536)).ToArray())));
    }
}
