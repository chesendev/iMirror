namespace iMirror.Core.Engine;

/// <summary>
/// Snapshot of one window, captured by the App layer. Core never queries Win32,
/// so every fact the filter needs is passed in.
/// </summary>
public readonly record struct WindowCandidate(
    nint Handle,
    uint ProcessId,
    string ClassName,
    bool IsVisible,
    bool IsTopLevel);

/// <summary>First failed check, so the locator can log why a window was skipped.</summary>
public enum VideoWindowMatch
{
    Match,
    InvalidHandle,
    WrongProcess,
    NotTopLevel,
    WrongClass,
    NotVisible,
}

/// <summary>
/// Decides whether a window is the engine's video window (architecture §10.6).
/// The WinEvent hook and the EnumWindows fallback share it so they cannot disagree.
/// </summary>
public sealed class VideoWindowFilter
{
    private readonly uint _engineProcessId;
    private readonly string _verifiedClassName;

    /// <param name="engineProcessId">PID of the process that owns the video window.</param>
    /// <param name="verifiedClassName">
    /// Class recorded in F0.5. There is deliberately no default: a guessed class
    /// could cause an unrelated window to be reparented.
    /// </param>
    public VideoWindowFilter(uint engineProcessId, string verifiedClassName)
    {
        ArgumentOutOfRangeException.ThrowIfZero(engineProcessId);
        ArgumentException.ThrowIfNullOrWhiteSpace(verifiedClassName);

        _engineProcessId = engineProcessId;
        _verifiedClassName = verifiedClassName;
    }

    /// <summary>Returns the first failed check, or <see cref="VideoWindowMatch.Match"/>.</summary>
    public VideoWindowMatch Evaluate(WindowCandidate candidate)
    {
        if (candidate.Handle == 0)
        {
            return VideoWindowMatch.InvalidHandle;
        }

        if (candidate.ProcessId != _engineProcessId)
        {
            return VideoWindowMatch.WrongProcess;
        }

        if (!candidate.IsTopLevel)
        {
            return VideoWindowMatch.NotTopLevel;
        }

        if (!string.Equals(candidate.ClassName, _verifiedClassName, StringComparison.Ordinal))
        {
            return VideoWindowMatch.WrongClass;
        }

        // Checked last: NotVisible means "right window, not shown yet".
        return candidate.IsVisible
            ? VideoWindowMatch.Match
            : VideoWindowMatch.NotVisible;
    }
}
