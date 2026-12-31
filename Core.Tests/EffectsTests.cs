using static Sc8Lights.Core.Tests.Colour;

namespace Sc8Lights.Core.Tests;

public class EffectsTests
{
    static LightLook Look(Effect e, double hue = 210, double b = 1, double period = 18) => new(e, hue, 1, b, period);

    [Fact]
    public void Cycle_and_flow_run_through_the_whole_rainbow()
    {
        foreach (var e in new[] { Effect.Cycle, Effect.Flow })
            for (int light = 0; light < 12; light++)
            {
                var seen = Enumerable.Range(0, 720).Select(i => Effects.At(Look(e), light, i * 18 / 720.0)).ToArray();
                foreach (var want in new[] { "ff0000", "ffff00", "00ff00", "00ffff", "0000ff", "ff00ff" })
                {
                    var c = Hex(want);
                    Assert.Contains(seen, s => Math.Abs(s.R - c.R) + Math.Abs(s.G - c.G) + Math.Abs(s.B - c.B) < 12);
                }
            }
    }

    static readonly Rgb Red = Hex("ff0000"), Teal = Hex("008080"), White = Hex("ffffff");

    [Fact]
    public void Own_colours_come_in_order_and_go_round()
    {
        var look = Look(Effect.Cycle) with { Colors = [Red, Teal, White] };
        for (int i = 0; i < 7; i++) Near(new[] { Red, Teal, White }[i % 3], Effects.At(look, 0, i * 6));
        Near(Hex("804040"), Effects.At(look, 0, 3));                                    // halfway from red to teal
        Near(Hex("400000"), Effects.At(look with { Brightness = .25 }, 0, 0));
        Near(White, Effects.At(look with { Strength = 0 }, 0, 0));
        Near(Effects.At(look, 0, 5), Effects.At(look with { Effect = Effect.Flow }, 0, 5));
        Assert.NotEqual(Effects.At(look with { Effect = Effect.Flow }, 0, 5), Effects.At(look with { Effect = Effect.Flow }, 2, 5));
    }

    [Fact]
    public void One_own_colour_stays_and_other_effects_ignore_them()
    {
        for (int t = 0; t < 18; t++) Near(Teal, Effects.At(Look(Effect.Cycle) with { Colors = [Teal] }, 3, t));
        Assert.Equal(Effects.At(Look(Effect.Solid), 3, 1), Effects.At(Look(Effect.Solid) with { Colors = [Teal] }, 3, 1));
    }

    [Fact]
    public void Every_timed_effect_travels_along_the_bar()
    {
        foreach (var e in Timed)
            for (int i = 0; i < 40; i++)
            {
                double t = 20 + i * .45, trail = 18 / 12.0;
                if (e != Effect.Drift) Near(Effects.At(Look(e), 0, t), Effects.At(Look(e), 1, t + trail));
                if (e != Effect.Drift) Near(Effects.At(Look(e), 0, t), Effects.At(Look(e), 2, t + 2 * trail));
                Assert.NotEqual(Effects.At(Look(e), 0, t + .2), Effects.At(Look(e), 2, t + .2));
            }
        Assert.Equal(Effects.At(Look(Effect.Cycle), 5, 4), Effects.At(Look(Effect.Cycle), 11, 4));     // the others still change together
    }

    static readonly Effect[] Timed = [Effect.Breathe, Effect.Cycle, Effect.Flow, Effect.Wave, Effect.Drift];

    [Fact]
    public void Out_of_sync_lights_differ_and_never_fall_into_step()
    {
        foreach (var e in Timed)
        {
            var look = Look(e) with { OutOfSync = true };
            foreach (double from in new[] { 0, 600, 36000 })     // still after hours
                for (int a = 0; a < 12; a++)
                    for (int b = 0; b < a; b++)
                    {
                        double apart = Enumerable.Range(0, 90).Average(i =>
                        {
                            var (x, y) = (Effects.At(look, a, from + i), Effects.At(look, b, from + i));
                            return Math.Abs(x.R - y.R) + Math.Abs(x.G - y.G) + Math.Abs(x.B - y.B);
                        });
                        Assert.True(apart > 3, $"{e} {a} {b} from {from}: {apart}");
                    }
        }
    }

    [Fact]
    public void Out_of_sync_moves_smoothly_and_leaves_still_effects_alone()
    {
        foreach (var e in Timed)
            for (int light = 0; light < 12; light++)
                for (int i = 0; i < 1000; i++)
                {
                    var look = Look(e) with { OutOfSync = true };
                    var (a, b) = (Effects.At(look, light, i / 15.0), Effects.At(look, light, (i + 1) / 15.0));
                    Assert.InRange(Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))), 0, 22);
                }
        foreach (var e in new[] { Effect.Solid, Effect.Stars, Effect.Off })
            Assert.Equal(Effects.At(Look(e), 4, 5), Effects.At(Look(e) with { OutOfSync = true }, 4, 5));
        Assert.NotEqual(Look(Effect.Cycle), Look(Effect.Cycle) with { OutOfSync = true });
    }

    [Fact] // the editor, undo and saving all compare looks
    public void Looks_with_equal_colours_are_equal()
    {
        var a = Look(Effect.Cycle) with { Colors = [Red, Teal] };
        var b = Look(Effect.Cycle) with { Colors = [Red, Teal] };
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b with { Colors = [Teal, Red] });
        Assert.NotEqual(a, b with { Hue = 1 });
        Assert.Equal(Look(Effect.Cycle), Look(Effect.Cycle) with { Colors = default });
        Assert.Equal(8, (a with { Colors = [.. Enumerable.Repeat(Red, 20)] }).InRange().Colors.Length);
    }

    [Theory]
    [InlineData(270.118, "8000ff")]
    [InlineData(22.588, "ff6000")]
    [InlineData(329.882, "ff0080")]
    [InlineData(37.647, "ffa000")]
    [InlineData(360, "ff0000")]
    public void Solid_gives_exact_colour(double hue, string hex) =>
        Assert.Equal(Hex(hex), Effects.At(Look(Effect.Solid, hue), 4, 7));

    [Fact]
    public void Every_effect_repeats()
    {
        foreach (var e in Enum.GetValues<Effect>())
            for (int light = 0; light < 12; light++)
                for (double t = 0.013; t < 18; t += 0.77)
                    Near(Effects.At(Look(e), light, t), Effects.At(Look(e), light, t + 18 * (e == Effect.Stars ? 16 : 1)));
    }

    [Fact]
    public void Moving_effects_move_and_do_not_jump()
    {
        foreach (var e in new[] { Effect.Breathe, Effect.Cycle, Effect.Flow, Effect.Stars, Effect.Wave, Effect.Drift })
        {
            for (int light = 0; light < 12; light++)
            {
                int biggest = 0;
                for (int i = 0; i < 18 * 15 * 4; i++)
                {
                    var (a, b) = (Effects.At(Look(e), light, i / 15.0), Effects.At(Look(e), light, (i + 1) / 15.0));
                    biggest = Math.Max(biggest, Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))));
                }
                Assert.InRange(biggest, 1, 20);
            }
        }
    }

    [Fact]
    public void Brightness_zero_is_black()
    {
        foreach (var e in Enum.GetValues<Effect>())
            for (int i = 0; i < 50; i++) Assert.Equal(default, Effects.At(Look(e, b: 0), i % 12, i * 0.7));
    }

    [Fact]
    public void Off_is_black() => Assert.Equal(default, Effects.At(Look(Effect.Off), 3, 5));

    [Fact]
    public void Dimming_keeps_colour() => Assert.Equal(Hex("0f0a00"), Effects.Dim(Hex("ffa000"), .06));

    [Fact]
    public void Speed_ends_are_30s_and_1s()
    {
        Assert.Equal(30, Effects.PeriodFromSpeed(0), 9);
        Assert.Equal(1, Effects.PeriodFromSpeed(1), 9);
        for (double s = 0; s <= 1; s += .1) Assert.Equal(s, Effects.SpeedFromPeriod(Effects.PeriodFromSpeed(s)), 9);
    }

    [Fact]
    public void Each_light_has_one_row_and_one_place()
    {
        Assert.Equal(Enumerable.Range(0, 12), Lights.RowOrder.Order());
        Assert.Equal(Enumerable.Range(0, 12), Lights.Travel.Order());
        Assert.Equal(Enumerable.Range(0, 12), Lights.Bar.Concat(Lights.Pads).Concat(Lights.Buttons).Order());
        Assert.Equal(["Bar left", "Bar middle", "Bar right"], Lights.RowOrder[..3].Select(i => Lights.Names[i]));
    }
}
