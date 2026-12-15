using System.Text.RegularExpressions;

namespace iMirror.Core.Engine;

/// <summary>Receiver events contain no device identifiers or raw client log lines.</summary>
public abstract record EngineEvent
{
    public sealed record ServerReady : EngineEvent;
    public sealed record ClientConnected : EngineEvent;
    public sealed record ClientDisconnected : EngineEvent;
    public sealed record VideoSizeChanged(int Width, int Height) : EngineEvent;
    public sealed record EngineError(string Message) : EngineEvent;
}

/// <summary>Use one instance per engine process. Serialize stdout and stderr before calling Parse.</summary>
public sealed partial class UxPlayLogParser
{
    private bool closing;
    private bool awaitingClose;
    private EngineEvent.VideoSizeChanged? lastSize;

    [GeneratedRegex(@"^\*\*\* codec is h264: geometry is \(w,h\)=\(([0-9]+),([0-9]+)\) \(source\);")]
    private static partial Regex Geometry();

    [GeneratedRegex(@"gst_h264_parse_update_src_caps:<h264parse[0-9]+> resolution changed ([0-9]+)x([0-9]+)$")]
    private static partial Regex Resolution();

    [GeneratedRegex(@"^Connection closed on socket [0-9]+$")]
    private static partial Regex SocketClosed();

    /// <summary>Coalesce identical initial sizes. A closed socket alone does not end a mirror session.</summary>
    public EngineEvent? Parse(string? line)
    {
        if (string.IsNullOrEmpty(line)) return null;
        if (line == "Initialized server socket(s)")
        {
            Reset();
            return new EngineEvent.ServerReady();
        }
        if (line.StartsWith("connection request from ", StringComparison.Ordinal)
            && line.Contains(") with deviceID = ", StringComparison.Ordinal))
        {
            Reset();
            return new EngineEvent.ClientConnected();
        }
        if (line == "raop_rtp_mirror->running is no longer true")
        {
            closing = true;
            awaitingClose = true;
            return null;
        }
        if (awaitingClose && SocketClosed().IsMatch(line))
        {
            awaitingClose = false;
            return new EngineEvent.ClientDisconnected();
        }
        if (line == "GStreamer error (video): d3d11videosink_h264 Output window was closed")
            return new EngineEvent.EngineError("Output window was closed");

        if (closing) return null;
        var m = Geometry().Match(line);
        if (!m.Success) m = Resolution().Match(line);
        if (!m.Success || !int.TryParse(m.Groups[1].Value, out int w) ||
            !int.TryParse(m.Groups[2].Value, out int h) || w < 1 || h < 1 ||
            (lastSize?.Width == w && lastSize.Height == h)) return null;
        return lastSize = new EngineEvent.VideoSizeChanged(w, h);
    }

    private void Reset()
    {
        awaitingClose = false;
        closing = false;
        lastSize = null;
    }
}
