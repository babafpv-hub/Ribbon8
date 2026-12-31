using System.Collections.Immutable;
using static Sc8Lights.Core.Tests.Colour;

namespace Sc8Lights.Core.Tests;

public class ComposerTests
{
    static readonly Rgb Red = new(255, 0, 0), White = new(255, 255, 255);
    static readonly Status AllOff = new(16, false, 0, 0, 0, 0, 0, 0, new Rgb[12]);
    static readonly Status AllOn = AllOff with { Voice = 1, Virtual71 = 1, Monitor = 1, Phantom48V = 1, EqPreset = 3 };
    static AppState State(Look look) => BuiltIn.Start with { Current = look };

    [Fact]
    public void Muted_is_full_red_even_when_everything_is_dimmed()
    {
        var dark = BuiltIn.Rainbow with { AllLights = 0, On = [.. Enumerable.Repeat(new LightLook(Effect.Off, 0, 0, 0, 1), 12)] };
        Assert.All(Composer.Frame(State(dark), AllOn with { Muted = true, PadLevel = 9 }, 3), c => Assert.Equal(Red, c));
    }

    [Fact]
    public void Pads_go_white_while_one_plays()
    {
        var idle = Composer.Frame(BuiltIn.Start, AllOff, 3);
        var playing = Composer.Frame(BuiltIn.Start, AllOff with { PadLevel = 9 }, 3);
        for (int i = 0; i < 12; i++) Assert.Equal(i is >= 5 and <= 8 ? White : idle[i], playing[i]);
        var half = Composer.Frame(State(BuiltIn.Rainbow with { AllLights = .5 }), AllOff with { PadLevel = 9 }, 3);
        Near(new(128, 128, 128), half[5]);
        Assert.Equal(idle[5], Composer.Light(BuiltIn.Start, AllOff with { PadLevel = 9 }, 5, 3, showPads: false));
    }

    [Fact]
    public void Pads_keep_their_look_when_flash_is_switched_off() => Assert.Equal(
        Composer.Frame(BuiltIn.Start, AllOff, 3),
        Composer.Frame(BuiltIn.Start with { PadsFlashWhite = false }, AllOff with { PadLevel = 9 }, 3));

    [Fact]
    public void Button_off_look_starts_at_6_percent_and_follows_the_on_look()
    {
        var f = Composer.Frame(BuiltIn.Start, AllOff, 0);
        Assert.Equal((Hex("0f000f"), Hex("0f0a00"), Hex("000f0f")), (f[4], f[9], f[10]));
        var blue = BuiltIn.Rainbow with { On = BuiltIn.Rainbow.On.SetItem(4, BuiltIn.Rainbow.On[4] with { Hue = 240 }) };
        Assert.Equal(Hex("00000f"), Composer.Frame(State(blue), AllOff, 0)[4]);
    }

    [Theory]
    [InlineData(3), InlineData(4), InlineData(9), InlineData(10), InlineData(11)]
    public void Each_button_follows_only_its_own_state(int light)
    {
        var one = light switch
        {
            3 => AllOff with { Monitor = 1 }, 4 => AllOff with { Voice = 2 }, 9 => AllOff with { Phantom48V = 1 },
            10 => AllOff with { Virtual71 = 1 }, _ => AllOff with { EqPreset = 1 },
        };
        var (idle, on, all) = (Composer.Frame(BuiltIn.Start, AllOff, 0), Composer.Frame(BuiltIn.Start, one, 0), Composer.Frame(BuiltIn.Start, AllOn, 0));
        for (int i = 0; i < 12; i++) Assert.Equal(i == light ? all[i] : idle[i], on[i]);
        Assert.NotEqual(idle[light], all[light]);
    }

    [Fact]
    public void Button_with_status_hidden_ignores_state()
    {
        var a = BuiltIn.Start with { StatusHidden = [4] };
        Assert.Equal(Hex("ff00ff"), Composer.Light(a, AllOff, 4, 0));
        Assert.Equal(Hex("000f00"), Composer.Light(a, AllOff, 3, 0));
    }

    [Fact]
    public void Edited_off_look_is_used()
    {
        var look = BuiltIn.Rainbow with { Off = BuiltIn.Rainbow.Off.SetItem(4, new(Effect.Solid, 240, 1, 1, 5)) };
        Assert.Equal(Hex("0000ff"), Composer.Light(State(look), AllOff, 4, 0));
        Assert.Equal(Hex("ff00ff"), Composer.Light(State(look), AllOn, 4, 0));
    }

    [Fact]
    public void Without_a_status_buttons_count_as_on() =>
        Assert.Equal(Composer.Frame(BuiltIn.Start, AllOn, 2), Composer.Frame(BuiltIn.Start, null, 2));

    [Fact]
    public void All_lights_scales_everything_but_mute()
    {
        var full = Composer.Frame(BuiltIn.Start, AllOn, 3);
        var half = Composer.Frame(State(BuiltIn.Rainbow with { AllLights = .5 }), AllOn, 3);
        for (int i = 0; i < 12; i++) Near(Effects.Dim(full[i], .5), half[i]);
    }

    [Fact] // the fixed colours of sc8tool/lights.py; the bar now runs through the whole rainbow
    public void Buttons_and_pads_equal_todays_lights()
    {
        const string pads = " ff0080 0000ff 00ff00 ff6000";
        Check("00ff00 ff00ff" + pads + " ffa000 00ffff 00ff00", AllOn);
        Check("000f00 0f000f" + pads + " 0f0a00 000f0f 000f00", AllOff);
        void Check(string want, Status s)
        {
            var got = Composer.Frame(BuiltIn.Start, s, 3)[3..];
            foreach (var (w, g) in want.Split(' ').Zip(got)) Near(Hex(w), g);
        }
    }

    [Fact]
    public void Night_is_very_dim_and_calm_is_not()
    {
        Assert.All(Composer.Frame(State(BuiltIn.Night), AllOn, 1), c => Assert.InRange(Math.Max(c.R, Math.Max(c.G, c.B)), 1, 15));
        Assert.Contains(Composer.Frame(State(BuiltIn.Calm), AllOn, 1), c => c.B > 100);
        Assert.All(Lights.Buttons, i => Assert.Equal(default, Composer.Light(State(BuiltIn.Night), AllOff, i, 1)));
    }

    [Fact]
    public void Mute_grows_as_a_red_circle_around_the_mic_knob()
    {
        var muted = AllOn with { Muted = true };
        Rgb[] At(double age) => Composer.Frame(State(BuiltIn.Rainbow with { AllLights = 0 }), muted, 100 + age, muteTurn: 100);
        Assert.Equal(Red, Assert.Single(At(0), c => c.R > 0));  // Bar left, the nearest, at once
        Assert.Equal(Red, At(0)[2]);
        int[] outward = [2, 1, 8, 3, 0, 7, 9, 6, 10, 4, 5, 11];
        for (double age = 0; age < Composer.FloodSeconds; age += .02)
        {
            var f = At(age);
            for (int i = 1; i < 12; i++) Assert.True(f[outward[i - 1]].R >= f[outward[i]].R);
            Assert.All(f, c => Assert.Equal((0, 0), ((int)c.G, (int)c.B)));
        }
        Assert.InRange(At(Composer.FloodSeconds / 2).Count(c => c == Red), 4, 8);
        Assert.All(At(Composer.FloodSeconds), c => Assert.Equal(Red, c));
    }

    [Fact]
    public void Unmuting_shrinks_the_circle_back_into_the_knob()
    {
        Rgb[] At(double age) => Composer.Frame(State(BuiltIn.Rainbow with { AllLights = 0 }), AllOn, 100 + age, muteTurn: 100);
        int[] outward = [2, 1, 8, 3, 0, 7, 9, 6, 10, 4, 5, 11];
        for (double age = 0; age < Composer.EbbSeconds; age += .02)
        {
            var f = At(age);
            for (int i = 1; i < 12; i++) Assert.True(f[outward[i - 1]].R >= f[outward[i]].R);
        }
        Assert.InRange(At(Composer.EbbSeconds / 2).Count(c => c == Red), 3, 8);
        Assert.True(At(.07)[11].R < 128);                       // the first change shows in the next frame: the mic is live
        Assert.All(At(Composer.EbbSeconds), c => Assert.Equal(default, c));
    }

    [Theory] // muting and unmuting quickly
    [InlineData(true), InlineData(false)]
    public void Turning_halfway_carries_on_from_the_same_size(bool muting)
    {
        double from = muting ? Composer.EbbSeconds : Composer.FloodSeconds;
        var before = Composer.Frame(BuiltIn.Start, AllOn with { Muted = !muting }, 100 + from * .4, 100);
        double turn = Composer.Turn(muting, 100 + from * .4, 100);
        var after = Composer.Frame(BuiltIn.Start, AllOn with { Muted = muting }, 100 + from * .4, turn);
        for (int i = 0; i < 12; i++) if (i != 2) Assert.InRange(after[i].R - before[i].R, -2, 2);
    }

    [Fact]
    public void Lights_the_flood_has_not_reached_keep_their_look()
    {
        var before = Composer.Frame(BuiltIn.Start, AllOn, 100);
        Assert.Equal(before[11], Composer.Frame(BuiltIn.Start, AllOn with { Muted = true }, 100, muteTurn: 100)[11]);
    }

    [Fact]
    public void Mute_red_is_dimmed_separately_on_the_bar_and_the_buttons()
    {
        var a = BuiltIn.Start with { MuteBar = .6, MuteButtons = .2 };
        var f = Composer.Frame(a, AllOn with { Muted = true, PadLevel = 9 }, 3);
        for (int i = 0; i < 12; i++) Assert.Equal(new Rgb((byte)(i <= 2 ? 153 : 51), 0, 0), f[i]);
        Assert.Equal(Composer.Frame(BuiltIn.Start, AllOn, 3), Composer.Frame(a, AllOn, 3));      // nothing changes while live
    }

    [Theory, InlineData(true), InlineData(false)]
    public void The_circle_keeps_its_timing_when_dimmed(bool muted)
    {
        var dark = State(BuiltIn.Rainbow with { AllLights = 0 });
        for (double age = 0; age < 1; age += .02)
        {
            var full = Composer.Frame(dark, AllOn with { Muted = muted }, 100 + age, 100);
            var dim = Composer.Frame(dark with { MuteBar = .5, MuteButtons = .5 }, AllOn with { Muted = muted }, 100 + age, 100);
            for (int i = 0; i < 12; i++) Assert.InRange(dim[i].R - full[i].R / 2.0, -1, 1);
        }
    }

    [Fact]
    public void Lights_left_out_of_mute_keep_their_own_look()
    {
        var a = BuiltIn.Start with { MuteKeeps = [2, 5, 11] };
        var live = AllOn with { PadLevel = 9 };
        for (double age = 0; age < 1.2; age += .1)
        {
            var (f, own) = (Composer.Frame(a, live with { Muted = true }, 100 + age, 100), Composer.Frame(a, live, 100 + age));
            foreach (int i in a.MuteKeeps) Assert.Equal(own[i], f[i]);
        }
        var end = Composer.Frame(a, live with { Muted = true }, 105, 100);
        for (int i = 0; i < 12; i++) if (!a.MuteKeeps.Contains(i)) Assert.Equal(Red, end[i]);
    }

    [Theory, InlineData(11), InlineData(4), InlineData(1)] // a mute shorter than the circle needs to get there
    public void The_nearest_light_that_turns_red_does_so_at_once(int nearest)
    {
        var a = BuiltIn.Start with { MuteKeeps = [.. Enumerable.Range(0, 12).Where(i => i != nearest && i != 11)] };
        var f = Composer.Frame(a, AllOn with { Muted = true }, 100, muteTurn: 100);
        Assert.Equal(Red, f[nearest]);
        if (nearest != 11) Assert.NotEqual(Red, f[11]);     // the rest still wait for the circle
    }
}
