using System.Diagnostics;
using static Sc8Lights.Core.Tests.EngineRig;

namespace Sc8Lights.Core.Tests;

public class LightEngineRateTests
{
    [Fact]
    public void Runs_at_15_frames_a_second()
    {
        var d = new Fake { StatusDelay = 55 };     // as slow as the real one
        using var e = Run(() => d);
        Until(() => d.Sent.Count > 3, "running");
        int before = d.Sent.Count;
        var w = Stopwatch.StartNew();
        Thread.Sleep(3000);
        Assert.InRange((d.Sent.Count - before) / w.Elapsed.TotalSeconds, 14.5, 15.5);
        Assert.InRange(e.Status.Fps, 14, 16);
    }
}
