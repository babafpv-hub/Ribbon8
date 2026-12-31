using System.Collections.Immutable;

namespace Sc8Lights.Core;

/// <summary>A complete setting for all 12 lights.</summary>
/// <param name="Off">Looks for function buttons that are off. A button not listed uses its On look, dimmed.</param>
/// <param name="AllLights">0-1, dims everything together</param>
public sealed record Look(string Name, ImmutableArray<LightLook> On, ImmutableDictionary<int, LightLook> Off, double AllLights)
{
    public const double OffBrightness = 0.06;

    public LightLook For(int light, bool on) =>
        on || !Lights.IsButton(light) ? On[light]
        : Off.TryGetValue(light, out var off) ? off
        : On[light] with { Brightness = On[light].Brightness * OffBrightness };

    /// <summary>Same lights, whatever the name.</summary>
    public bool SameAs(Look o) => AllLights == o.AllLights && On.SequenceEqual(o.On)
        && Off.Count == o.Off.Count && Off.All(p => o.Off.TryGetValue(p.Key, out var l) && l == p.Value);
}

/// <summary>Everything the app remembers. Never changed in place, so any thread can read it.</summary>
/// <param name="StatusHidden">Function buttons that keep one look whether on or off.</param>
/// <param name="MuteBar">Brightness of the red on the bar while muted, the same for every look.</param>
/// <param name="MuteButtons">The same for pads and function buttons.</param>
/// <param name="MuteKeeps">Lights that keep their own look while muted instead of turning red; never all of them.</param>
public sealed record AppState(Look Current, ImmutableArray<Look> Saved, bool PadsFlashWhite, ImmutableHashSet<int> StatusHidden,
    double MuteBar = 1, double MuteButtons = 1, ImmutableHashSet<int>? MuteKeeps = null)
{
    public ImmutableHashSet<int> MuteKeeps { get; init; } = MuteKeeps ?? [];

    /// <summary>The red never goes out completely, or a muted mic would look like lights that are off.</summary>
    public const double LeastMute = .05;

    internal static double MuteLevel(double v) => Math.Max(Effects.Fraction(v), LeastMute);
}

public static class BuiltIn
{
    static readonly ImmutableDictionary<int, LightLook> Follow = ImmutableDictionary<int, LightLook>.Empty;
    static LightLook Solid(double hue, double strength = 1, double brightness = 1) => new(Effect.Solid, hue, strength, brightness, 10);

    /// <summary>As sc8tool/lights.py rainbow, but the bar runs through every colour.</summary>
    public static readonly Look Rainbow = new("Rainbow",
        [.. Enumerable.Repeat(new LightLook(Effect.Flow, 270, 1, 1, 18), 3),
         Solid(120), Solid(300),                                    // Mic Monitor, Voice Changer
         Solid(329.882), Solid(240), Solid(120), Solid(22.588),     // pads D C B A
         Solid(37.647), Solid(180), Solid(120)],                    // 48V, 7.1, EQ
        Follow, 1);

    public static readonly Look Calm = new("Calm",
        [.. Enumerable.Range(0, 12).Select(i =>
            Lights.IsButton(i) ? Solid(200, .8, .6)
            : Lights.IsPad(i) ? new(Effect.Drift, 190, .8, .5, 20)
            : new LightLook(Effect.Wave, 200, .8, .6, 12))],
        Follow, 1);

    public static readonly Look Night = new("Night",
        [.. Enumerable.Repeat(Solid(265, 1, .05), 12)],
        Lights.Buttons.ToImmutableDictionary(i => i, _ => new LightLook(Effect.Off, 265, 1, .05, 10)), 1);

    public static readonly ImmutableArray<Look> Looks = [Rainbow, Calm, Night];

    public static readonly AppState Start = new(Rainbow, [], PadsFlashWhite: true, []);
}
