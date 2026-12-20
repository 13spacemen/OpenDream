using System.Runtime.InteropServices;
using System.Threading;
using Robust.Shared.Asynchronous;

namespace OpenDreamRuntime;

/// <summary>
/// Runs something on the main thread when the process is asked to stop with SIGTERM, which is how supervisors and
/// service managers stop a server. Since .NET 10 the runtime doesn't handle SIGTERM by itself, so the process would
/// end at once, without the ProcessExit event RobustToolbox shuts down on.
/// </summary>
/// <remarks>
/// RobustToolbox handles SIGINT (Ctrl+C). SIGHUP is left alone, as handling it would stop a server that was started
/// with nohup to outlive its terminal. Windows gives a process no SIGTERM to act on.
/// </remarks>
public sealed class StopSignal {
    /// <summary>
    /// How long after the first signal another one ends the process at once. The main thread may be stuck, and then
    /// what should run never does.
    /// </summary>
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(30);

    private readonly ITaskManager _taskManager;
    private readonly ISawmill _sawmill;
    private readonly Action _onStop;
    private readonly PosixSignalRegistration _registration; // Handles the signal until it's collected

    // Only used in the signal handler
    private readonly Lock _lock = new();
    private TimeSpan? _firstSignal;

    private StopSignal(ITaskManager taskManager, ISawmill sawmill, Action onStop) {
        _taskManager = taskManager;
        _sawmill = sawmill;
        _onStop = onStop;
        _registration = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context => {
            context.Cancel = Handle(TimeSpan.FromMilliseconds(Environment.TickCount64)); // If not, the process ends now
        });
    }

    public static StopSignal? Register(ITaskManager taskManager, ISawmill sawmill, Action onStop) {
        return OperatingSystem.IsWindows() ? null : new StopSignal(taskManager, sawmill, onStop);
    }

    /// <returns>False if the signal should end the process at once</returns>
    private bool Handle(TimeSpan now) {
        lock (_lock) {
            if (_firstSignal is { } first)
                return now - first < GiveUpAfter;

            _firstSignal = now;
        }

        _sawmill.Info("Got SIGTERM, stopping");
        _taskManager.RunOnMainThread(_onStop);
        return true;
    }
}
