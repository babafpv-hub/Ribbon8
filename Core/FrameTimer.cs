using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Sc8Lights.Core;

/// <summary>
/// Steady ticks. Thread.Sleep rounds up to 15.6 ms steps, which gave 13 frames a second instead of 15;
/// a high-resolution timer does not, and due times are counted from the last due time so errors never add up.
/// </summary>
sealed class FrameTimer : IDisposable
{
    readonly Timer? timer;
    readonly long interval = Stopwatch.Frequency / 15;
    long due = Stopwatch.GetTimestamp();

    sealed class Timer : WaitHandle
    {
        public Timer(nint h) => SafeWaitHandle = new SafeWaitHandle(h, ownsHandle: true);
    }

    public FrameTimer()
    {
        const uint highResolution = 2, allAccess = 0x1F0003;
        var h = CreateWaitableTimerExW(0, null, highResolution, allAccess);
        if (h == 0) h = CreateWaitableTimerExW(0, null, 0, allAccess);
        if (h != 0) timer = new(h);
    }

    /// <summary>Waits for the next frame. False if <paramref name="stop"/> was set first.</summary>
    public bool Wait(WaitHandle stop)
    {
        long now = Stopwatch.GetTimestamp();
        due += interval;
        if (now - due > interval) due = now;    // far behind (sleep, slow reply): start again from here
        long left = due - now;
        if (left <= 0) return !stop.WaitOne(0);
        long relative = -(left * 10_000_000 / Stopwatch.Frequency);     // negative = from now, 100 ns units
        if (timer is not null && SetWaitableTimer(timer.SafeWaitHandle, ref relative, 0, 0, 0, false))
            return WaitHandle.WaitAny([stop, timer]) != 0;
        return !stop.WaitOne((int)(left * 1000 / Stopwatch.Frequency));     // coarser, but the lights keep going
    }

    public void Dispose() => timer?.Dispose();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateWaitableTimerExW(nint security, string? name, uint flags, uint access);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetWaitableTimer(SafeWaitHandle h, ref long due, int period, nint routine, nint arg, bool resume);
}
