using iMirror.Core.State;
using Xunit;

namespace iMirror.Core.Tests;

public sealed class RecoveryRegressionTests
{
    [Fact]
    public void WatchdogThenProcessExitOnlySchedulesOneRestart()
    {
        var machine = new MirrorStateMachine(true);
        machine.Apply(Signal.Ready, default);
        machine.Apply(Signal.Connect, default);
        machine.Apply(Signal.Embedded, default);
        machine.Apply(Signal.Watchdog, TimeSpan.FromSeconds(10));
        machine.Apply(Signal.Exit, TimeSpan.FromSeconds(10.5));
        Assert.Equal(TimeSpan.FromSeconds(11), machine.Deadline);
        Assert.Equal(MirrorState.Starting, machine.Apply(Signal.Tick, TimeSpan.FromSeconds(11)));
        machine.Apply(Signal.Exit, TimeSpan.FromSeconds(12));
        Assert.Equal(TimeSpan.FromSeconds(14), machine.Deadline);
    }

    [Fact]
    public void QuitCancelsPendingRestartEvenWhenTimerFiresLate()
    {
        var machine = new MirrorStateMachine(true);
        machine.Apply(Signal.Exit, default);
        machine.Apply(Signal.Quit, TimeSpan.FromMilliseconds(250));
        Assert.Null(machine.Deadline);
        Assert.Equal(MirrorState.Stopped, machine.Apply(Signal.Tick, TimeSpan.FromSeconds(2)));
        Assert.Equal(MirrorState.Stopped, machine.Apply(Signal.Ready, TimeSpan.FromSeconds(3)));
    }
}
