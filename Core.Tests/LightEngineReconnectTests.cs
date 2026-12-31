using static Sc8Lights.Core.Tests.EngineRig;

namespace Sc8Lights.Core.Tests;

public class LightEngineReconnectTests
{
    [Fact] // unplugged, or the PC slept
    public void Reconnects_after_write_fails()
    {
        Fake first = new(), second = new();
        var opens = new Queue<ILightDevice?>([first, null, null, second]);
        using var e = Run(() => opens.Count > 0 ? opens.Dequeue() : null);
        Until(() => first.Sent.Count > 3, "running");
        first.Broken = true;
        Until(() => !e.Status.Connected, "notices");
        Until(() => second.Sent.Count > 3 && e.Status.Connected, "back");
        Assert.True(first.Disposed);
    }

    [Fact]
    public void Mute_seen_before_unplugging_is_not_kept()
    {
        Fake first = new() { Muted = true }, second = new() { Silent = true };
        var opens = new Queue<ILightDevice?>([first, second]);
        using var e = Run(() => opens.Count > 0 ? opens.Dequeue() : null);
        Until(() => first.Last.Length > 0 && first.Last[0] == Red, "red");
        first.Broken = true;
        Until(() => second.Sent.Count > 3, "back");
        Assert.Equal(255, second.Last[0].B);
    }

    [Fact]
    public void Failing_to_open_does_not_stop_the_engine()
    {
        int tries = 0;
        var d = new Fake();
        using var e = Run(() => ++tries < 3 ? throw new IOException("busy") : d);
        Until(() => d.Sent.Count > 3, "running");
    }

    [Fact] // it still takes colours, but we can no longer see a mute
    public void Reconnects_when_the_mixer_stops_answering()
    {
        Fake first = new(), second = new() { Muted = true };
        var opens = new Queue<ILightDevice?>([first, second]);
        using var e = Run(() => opens.Count > 0 ? opens.Dequeue() : null);
        Until(() => first.Sent.Count > 3, "running");
        first.Silent = true;
        Until(() => second.Last.Length > 0 && second.Last[0] == Red, "red again", 4000);
        Assert.True(first.Disposed);
    }
}
