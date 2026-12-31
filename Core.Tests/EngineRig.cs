using System.Collections.Concurrent;
using System.Diagnostics;

namespace Sc8Lights.Core.Tests;

static class EngineRig
{
    public static readonly Rgb Red = new(255, 0, 0);
    public static readonly AppState Blue = Solid(240), Green = Solid(120);
    public static AppState Solid(double hue) => BuiltIn.Start with
    { Current = BuiltIn.Rainbow with { On = [.. Enumerable.Repeat(new LightLook(Effect.Solid, hue, 1, 1, 5), 12)] } };

    /// <summary>Behaves like the SC8: remembers the last colours and reports them.</summary>
    public sealed class Fake : ILightDevice
    {
        public readonly ConcurrentQueue<Rgb[]> Sent = new();
        public volatile bool Muted, Broken, Silent, Overruled, Disposed;
        public volatile int OverruleReads, StatusDelay;
        public readonly ManualResetEventSlim Go = new(true);     // reset = the driver hangs
        Rgb[] shown = new Rgb[12];
        public Rgb[] Last => Sent.LastOrDefault() ?? [];

        public void SetColors(ReadOnlySpan<Rgb> c)
        {
            if (Broken) throw new IOException("unplugged");
            Go.Wait();
            Sent.Enqueue(shown = c.ToArray());
        }
        public Status? ReadStatus()
        {
            if (Broken) throw new IOException("unplugged");
            Thread.Sleep(StatusDelay);
            bool wrong = Overruled || OverruleReads-- > 0;
            return Silent ? null : new(16, Muted, 0, 1, 1, 1, 1, 1, wrong ? new Rgb[12] : shown);
        }
        public void Dispose() => Disposed = true;
    }

    public static void Until(Func<bool> ok, string what, int ms = 3000)
    {
        var w = Stopwatch.StartNew();
        while (!ok())
        {
            Assert.True(w.ElapsedMilliseconds < ms, $"waited {ms} ms for: {what}");
            Thread.Sleep(5);
        }
    }

    public static LightEngine Run(Func<ILightDevice?> open)
    {
        var e = new LightEngine(open, Blue, retry: TimeSpan.FromMilliseconds(50));
        e.Start();
        return e;
    }
}
