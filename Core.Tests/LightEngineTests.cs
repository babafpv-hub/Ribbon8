using static Sc8Lights.Core.Tests.EngineRig;

namespace Sc8Lights.Core.Tests;

public class LightEngineTests
{
    [Fact]
    public void Sends_the_composed_frame_and_new_state_quickly()
    {
        var d = new Fake();
        using var e = Run(() => d);
        Until(() => d.Last is [{ B: 255, G: 0 }, ..], "blue");
        int before = d.Sent.Count;
        e.State = Green;
        Until(() => d.Last is [{ G: 255, B: 0 }, ..], "green");
        Assert.InRange(d.Sent.Skip(before).TakeWhile(f => f[0].B == 255).Count(), 0, 2);
        Assert.True(e.Status.Connected);
    }

    [Fact]
    public void Muting_grows_over_many_frames()
    {
        var d = new Fake();
        using var e = Run(() => d);
        Until(() => d.Sent.Count > 3, "running");
        d.Muted = true;
        Until(() => d.Last.All(c => c == Red), "red", 1500);
        var flood = d.Sent.Where(f => f.Any(c => c == Red) && f.Any(c => c != Red)).ToArray();
        Assert.InRange(flood.Length, 8, 14);
        Assert.All(flood, f => Assert.Equal(Red, f[2]));
        int n = d.Sent.Count;
        d.Muted = false;
        Until(() => d.Last.All(c => c.B == 255), "blue again", 1200);
        Assert.InRange(d.Sent.Skip(n).Count(f => f.Any(c => c.R > 0) && f.Any(c => c.B > 0)), 4, 10);
    }

    [Fact]
    public void Already_muted_at_the_start_is_red_at_once()
    {
        var d = new Fake { Muted = true };
        using var e = Run(() => d);
        Until(() => d.Sent.Count > 3, "running");
        Assert.All(d.Sent, f => Assert.All(f, c => Assert.Equal(Red, c)));
    }

    [Fact]
    public void Muting_again_floods_again()
    {
        var d = new Fake();
        using var e = Run(() => d);
        Until(() => d.Sent.Count > 3, "running");
        for (int round = 0; round < 2; round++)
        {
            int n = d.Sent.Count;
            d.Muted = true;
            Until(() => d.Last.All(c => c == Red), "red", 1500);
            Assert.Contains(d.Sent.Skip(n), f => f[2] == Red && f[11] != Red);
            d.Muted = false;
            Until(() => d.Last.All(c => c.B == 255), "blue again", 1200);
        }
    }

    [Fact]
    public void Missing_status_reply_keeps_last_status()
    {
        var d = new Fake { Muted = true };
        using var e = Run(() => d);
        Until(() => d.Last.Length > 0 && d.Last[0] == Red, "red");
        d.Silent = true;
        int n = d.Sent.Count;
        Until(() => d.Sent.Count > n + 8, "more frames");
        Assert.All(d.Sent.Skip(n), f => Assert.Equal(Red, f[0]));
        Assert.True(e.Status.Mixer!.Muted);
    }

    [Fact]
    public void Reports_other_program_after_3_mismatches_and_clears()
    {
        var d = new Fake();
        using var e = Run(() => d);
        Until(() => d.Sent.Count > 12, "running");
        Assert.False(e.Status.OtherProgram);
        d.Overruled = true;
        Until(() => e.Status.OtherProgram, "notice");
        d.Overruled = false;
        Until(() => !e.Status.OtherProgram, "cleared");
    }

    [Fact]
    public void Dispose_stops_sending()
    {
        var d = new Fake();
        var e = Run(() => d);
        Until(() => d.Sent.Count > 3, "running");
        e.Dispose();
        int n = d.Sent.Count;
        Thread.Sleep(250);
        Assert.Equal(n, d.Sent.Count);
        Assert.True(d.Disposed);
    }

    [Fact]
    public void Two_mismatches_are_not_reported()
    {
        var d = new Fake();
        bool reported = false;
        using var e = Run(() => d);
        e.StatusChanged += () => reported |= e.Status.OtherProgram;
        Until(() => d.Sent.Count > 6, "running");
        d.OverruleReads = 2;
        int n = d.Sent.Count;
        Until(() => d.Sent.Count > n + 15, "more frames");
        Assert.False(reported);
    }

    [Fact]
    public void Dispose_from_the_status_event_does_not_hang()
    {
        var d = new Fake();
        var e = new LightEngine(() => d, Blue);
        e.StatusChanged += e.Dispose;
        e.Start();
        Until(() => d.Disposed, "stopped");
    }

    [Fact]
    public async Task Dispose_is_quick_and_does_not_wait_for_a_stuck_driver()
    {
        var d = new Fake();
        var e = Run(() => d);
        Until(() => d.Sent.Count > 3, "running");
        d.Go.Reset();
        Thread.Sleep(200);                  // now stuck inside a write
        await Task.Run(e.Dispose).WaitAsync(TimeSpan.FromSeconds(4));
        d.Go.Set();
    }
}
