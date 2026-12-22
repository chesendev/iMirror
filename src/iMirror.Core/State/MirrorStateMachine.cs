namespace iMirror.Core.State;

public enum MirrorState { EngineMissing, Starting, Advertising, Connected, Streaming, Recovering, Error, Stopped }
public enum Signal { Retry, Ready, Connect, Embedded, Disconnect, EmbedTimeout, Resize, Exit, Watchdog, Tick, Quit }

/// <summary>One engine lifecycle. The caller supplies monotonic time and serializes notifications.</summary>
public sealed class MirrorStateMachine(bool engineFound)
{
    public MirrorState State { get; private set; } = engineFound ? MirrorState.Starting : MirrorState.EngineMissing;
    public TimeSpan? Deadline { get; private set; }
    private int failures;

    /// <summary>Ignore out-of-order notifications. Successful embedding resets consecutive failures.</summary>
    public MirrorState Apply(Signal signal, TimeSpan now)
    {
        if (signal == Signal.Quit)
        {
            Deadline = null;
            return State = MirrorState.Stopped;
        }

        switch (State, signal)
        {
            case (MirrorState.EngineMissing or MirrorState.Error, Signal.Retry):
                failures = 0;
                return State = MirrorState.Starting;
            case (MirrorState.Starting, Signal.Ready):
            case (MirrorState.Connected or MirrorState.Streaming, Signal.Disconnect):
            case (MirrorState.Connected, Signal.EmbedTimeout):
                return State = MirrorState.Advertising;
            case (MirrorState.Advertising, Signal.Connect):
                return State = MirrorState.Connected;
            case (MirrorState.Connected, Signal.Embedded):
                failures = 0;
                return State = MirrorState.Streaming;
            case (MirrorState.Streaming, Signal.Resize):
                return State;
            case (MirrorState.Starting or MirrorState.Advertising or MirrorState.Connected or MirrorState.Streaming, Signal.Exit):
            case (MirrorState.Streaming, Signal.Watchdog):
                Deadline = now + TimeSpan.FromSeconds(1 << failures);
                failures++;
                return State = MirrorState.Recovering;
            case (MirrorState.Recovering, Signal.Tick) when now >= Deadline:
                Deadline = null;
                return State = failures >= 5 ? MirrorState.Error : MirrorState.Starting;
            default:
                return State;
        }
    }
}
