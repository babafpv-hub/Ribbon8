using System.Collections.Immutable;
using static System.Math;

namespace Sc8Lights.Core;

public enum Effect { Solid, Breathe, Cycle, Flow, Stars, Wave, Drift, Off }

/// <param name="Hue">0-360</param>
/// <param name="Strength">0 = white, 1 = full colour</param>
/// <param name="Brightness">0-1</param>
/// <param name="Period">seconds for one cycle, 1-30</param>
/// <param name="Colors">What Cycle and Flow run through, in order. None = the whole rainbow.</param>
/// <param name="OutOfSync">Each light keeps its own time instead of moving with the others.</param>
public sealed record LightLook(Effect Effect, double Hue, double Strength, double Brightness, double Period, ImmutableArray<Rgb> Colors = default,
    bool OutOfSync = false)
{
    public const int MostColors = 8;

    public ImmutableArray<Rgb> Colors { get; init; } = Colors.IsDefault ? [] : Colors;

    /// <summary>The same look with every number in its allowed range.</summary>
    public LightLook InRange() => this with
    {
        // wrapping rounds a little, so leave a good value alone
        Hue = Hue is >= 0 and <= 360 ? Hue : double.IsFinite(Hue) ? (Hue % 360 + 360) % 360 : 0,
        Strength = Effects.Fraction(Strength),
        Brightness = Effects.Fraction(Brightness),
        Period = double.IsNaN(Period) ? 10 : Clamp(Period, 1, 30),
        Colors = Colors.Length > MostColors ? Colors[..MostColors] : Colors,
    };

    // an array only equals itself, but looks are compared by what they show
    public bool Equals(LightLook? o) => o is not null && (Effect, Hue, Strength, Brightness, Period, OutOfSync) == (o.Effect, o.Hue, o.Strength, o.Brightness, o.Period, o.OutOfSync)
        && Colors.AsSpan().SequenceEqual(o.Colors.AsSpan());
    public override int GetHashCode() => HashCode.Combine(Effect, Hue, Strength, Brightness, Period, Colors.Length, OutOfSync);
}

/// <summary>What a light shows at a moment. Depends on nothing else, so preview and hardware agree.</summary>
public static class Effects
{
    const double Trail = 1 / 12.0;              // of a cycle, per light: Flow and Wave fill all 12 lights exactly once
    const double Low = 0.12;                    // Breathe and Wave never go fully dark
    const double SlowestPeriod = 30;

    public static Rgb At(LightLook look, int light, double seconds)
    {
        double p = seconds / look.Period, b = look.Brightness;
        double place = Lights.Travel[light];
        if (look.OutOfSync && HasSync(look.Effect))
        {
            // starting points spread evenly with neighbours far apart, and up to 15% faster or slower so no pattern repeats
            p = p * (.85 + .3 * ((light * 5 + 2) % 12) / 11) + place * .618034;
            place = 0;
        }
        double along = Trail * place, onBar = light <= 2 ? along : 0;     // on the bar every effect travels
        return look.Effect switch
        {
            Effect.Solid => Hsv(look.Hue, look.Strength, b),
            Effect.Breathe => Hsv(look.Hue, look.Strength, b * (Low + (1 - Low) * Swing(p - onBar))),
            Effect.Cycle => Run(look, p - onBar),
            Effect.Flow => Run(look, p - along),
            Effect.Wave => Hsv(look.Hue, look.Strength, b * (Low + (1 - Low) * Swing(p - along))),
            Effect.Drift => Hsv(look.Hue + 28 * Sin(2 * PI * (p + along)), look.Strength, b),
            Effect.Stars => Hsv(look.Hue, look.Strength, b * Twinkle(4 * p, light)),
            _ => default,
        };
    }

    /// <summary>Whether lights with this effect move together. Stars twinkle each on their own anyway.</summary>
    public static bool HasSync(Effect e) => e is not (Effect.Solid or Effect.Stars or Effect.Off);

    public static Rgb Dim(Rgb c, double factor) => new(Byte(c.R * factor), Byte(c.G * factor), Byte(c.B * factor));

    public static double PeriodFromSpeed(double speed) => Pow(SlowestPeriod, 1 - speed);
    public static double SpeedFromPeriod(double period) => 1 - Log(period) / Log(SlowestPeriod);

    internal static double Fraction(double v) => double.IsNaN(v) ? 1 : Clamp(v, 0, 1);

    // 0 to 1 and back over one cycle
    static double Swing(double p) => (1 - Cos(2 * PI * p)) / 2;

    public static Rgb Blend(Rgb from, Rgb to, double part) => new(
        Byte(from.R + (to.R - from.R) * part), Byte(from.G + (to.G - from.G) * part), Byte(from.B + (to.B - from.B) * part));

    // once through the look's colours, or the whole rainbow
    static Rgb Run(LightLook look, double p)
    {
        p -= Floor(p);
        if (look.Colors.Length == 0) return Rainbow(p, look.Strength, look.Brightness);
        double at = p * look.Colors.Length;
        int i = (int)at % look.Colors.Length;
        var c = Blend(look.Colors[i], look.Colors[(i + 1) % look.Colors.Length], Swing((at - Floor(at)) / 2));
        return Dim(Blend(new(255, 255, 255), c, look.Strength), look.Brightness);
    }

    static Rgb Rainbow(double p, double strength, double brightness)
    {
        var (r, g, b) = HsvParts(360 * p, strength);
        // round off the corners of the straight HSV ramps
        static double Soft(double v) => (1 - Cos(PI * v)) / 2;
        return Dim(new(Byte(255 * Soft(r)), Byte(255 * Soft(g)), Byte(255 * Soft(b))), brightness);
    }

    static double Twinkle(double k, int light)
    {
        k += 9 * Hash(light);
        double slot = Floor(k) % 64;            // the pattern repeats after 64 twinkles
        return Hash(13 * slot + light) > .45 ? .08 + .92 * Sin(PI * (k - Floor(k))) : .08;
    }

    static double Hash(double n)
    {
        double x = Sin(127.1 * n) * 43758.5453;
        return x - Floor(x);
    }

    static Rgb Hsv(double hue, double strength, double brightness)
    {
        var (r, g, b) = HsvParts(hue, strength);
        return Dim(new(Byte(255 * r), Byte(255 * g), Byte(255 * b)), brightness);
    }

    static (double R, double G, double B) HsvParts(double hue, double strength)
    {
        double Part(double n)
        {
            double k = (n + hue / 60) % 6;
            if (k < 0) k += 6;
            return 1 - strength * Clamp(Min(k, 4 - k), 0, 1);
        }
        return (Part(5), Part(3), Part(1));
    }

    static byte Byte(double v) => (byte)Round(Clamp(v, 0, 255));
}
