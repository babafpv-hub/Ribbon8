using System.Diagnostics;

namespace Sc8Lights.Core;

public interface ILightDevice : IDisposable
{
    void SetColors(ReadOnlySpan<Rgb> lights);
    Status? ReadStatus();
}

/// <param name="Mixer">Last known state of the SC8; null while disconnected or before the first reply.</param>
/// <param name="OtherProgram">The SC8 keeps showing colours this app did not send.</param>
/// <param name="MuteTurn">Engine time when the mic was last muted or unmuted, for <see cref="Composer.Turn"/>; negative infinity if not since connecting.</param>
public sealed record EngineStatus(bool Connected, Status? Mixer, bool OtherProgram, double Fps,
    double MuteTurn = double.NegativeInfinity);

/// <summary>Keeps the SC8 showing the current state, on its own thread. Knows nothing about the window.</summary>
public sealed class LightEngine : IDisposable
{
    const int StatusEvery = 3;                          // frames
    const int MismatchesToReport = 3, MatchesToClear = 5;
    const int MissingToReconnect = 10;                  // about 2 s without an answer: a mute could go unseen

    readonly Func<ILightDevice?> open;
    readonly TimeSpan retry;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly ManualResetEvent stop = new(false);
    readonly Thread thread;
    volatile AppState state;
    volatile EngineStatus status = new(false, null, false, 0);

    public LightEngine(Func<ILightDevice?> open, AppState start, TimeSpan? retry = null)
    {
        (this.open, state, this.retry) = (open, start, retry ?? TimeSpan.FromSeconds(2));
        thread = new(Run) { IsBackground = true, Name = "SC8 lights", Priority = ThreadPriority.AboveNormal };
    }

    public AppState State { get => state; set => state = value; }
    public EngineStatus Status => status;
    /// <summary>Effect time in seconds. The screen uses it too, so it shows what the SC8 shows.</summary>
    public double Now => clock.Elapsed.TotalSeconds;
    /// <summary>Raised on the engine thread when the status changed.</summary>
    public event Action? StatusChanged;

    public void Start() => thread.Start();

    void Run()
    {
        using var timer = new FrameTimer();
        while (!stop.WaitOne(0))
        {
            try
            {
                using var device = open();
                if (device is not null) Drive(device, timer);
            }
            catch (IOException) { }                     // unplugged, or the PC slept
            catch (UnauthorizedAccessException) { }
            Publish(new(false, null, false, 0));
            stop.WaitOne(retry);
        }
    }

    void Drive(ILightDevice device, FrameTimer timer)
    {
        Status? mixer = null;
        bool other = false;
        int mismatches = 0, matches = 0, missing = 0;
        double fps = 0, since = Now, muteTurn = double.NegativeInfinity;
        for (int n = 0; ; n++)
        {
            // the first frame needs the mute state, so an unknown one is asked for before sending
            if (n == 0) mixer = device.ReadStatus();
            var frame = Composer.Frame(state, mixer, Now, muteTurn);
            device.SetColors(frame);
            // after sending, so the ~55 ms answer uses spare time in the frame
            if (n > 0 && n % StatusEvery == 0)
            {
                if (device.ReadStatus() is { } s)
                {
                    // only a change we saw: a mic that was already muted is simply red
                    if (mixer is not null && s.Muted != mixer.Muted) muteTurn = Composer.Turn(s.Muted, Now, muteTurn);
                    (mixer, missing) = (s, 0);
                    if (s.Colors.AsSpan().SequenceEqual(frame)) (matches, mismatches) = (matches + 1, 0);
                    else (matches, mismatches) = (0, mismatches + 1);
                    if (mismatches >= MismatchesToReport) other = true;
                    if (matches >= MatchesToClear) other = false;
                }
                else if (++missing >= MissingToReconnect) throw new IOException("the SC8 stopped answering");
            }
            if (n > 0 && n % 30 == 0) (fps, since) = (30 / (Now - since), Now);
            Publish(new(true, mixer, other, fps, muteTurn));
            if (!timer.Wait(stop)) return;
        }
    }

    void Publish(EngineStatus next)
    {
        var last = status;
        status = next;
        bool same = last.Connected == next.Connected && last.OtherProgram == next.OtherProgram && Same(last.Mixer, next.Mixer);
        if (!same) StatusChanged?.Invoke();
    }

    // everything except the colours, which change every frame
    static bool Same(Status? a, Status? b) =>
        a is null || b is null ? ReferenceEquals(a, b) : a with { Colors = [] } == b with { Colors = [] };

    public void Dispose()
    {
        stop.Set();
        // a hung USB driver must not keep the app from closing; the thread ends with the app
        if (thread.IsAlive && Thread.CurrentThread != thread) thread.Join(TimeSpan.FromSeconds(2));
    }
}
