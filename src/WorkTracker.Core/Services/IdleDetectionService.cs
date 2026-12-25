using System.Runtime.InteropServices;
using WorkTracker.Core.Abstractions;
using WorkTracker.Core.Models;

namespace WorkTracker.Core.Services;

/// <summary>
/// Windows last-input detection. When idle beyond threshold while a timer runs:
/// pause the timer, BACKDATE the pause to the last real activity, and keep the gap
/// as an IdlePeriod for one-click classification.
/// </summary>
public sealed class IdleDetectionService(TimerService timer, IIdleRepo idle, Func<int> thresholdMinutes)
{
    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    public static int IdleSeconds()
    {
        var lii = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref lii)) return 0;
        var diff = unchecked((uint)Environment.TickCount - lii.dwTime);
        return (int)(diff / 1000);
    }

    public event Action<IdlePeriod>? IdleDetected;

    public async Task TickAsync()
    {
        if (!timer.IsRunning) return;
        var idleSec = IdleSeconds();
        if (idleSec < thresholdMinutes() * 60) return;

        var lastActivityUtc = DateTime.UtcNow.AddSeconds(-idleSec);
        var st = await timer.StateSnapshotAsync();
        if (st is null) return;

        var taskId = timer.RunningTaskId;
        await timer.CloseRunningAtAsync(lastActivityUtc);
        var period = new IdlePeriod
        {
            TaskId = taskId,
            StartTime = lastActivityUtc,
            EndTime = DateTime.UtcNow
        };
        await idle.AddAsync(period);
        timer.MarkPaused();
        IdleDetected?.Invoke(period);
    }
}
