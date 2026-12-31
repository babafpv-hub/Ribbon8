namespace Sc8Lights.Core;

/// <summary>Decides what each light shows: mute, then pad flash, then button status, then the light's own look.</summary>
public static class Composer
{
    static readonly Rgb Muted = new(255, 0, 0), PadPlaying = new(255, 255, 255);
    /// <summary>How long the red circle grows after a mute, from the first light to the last.</summary>
    public const double FloodSeconds = .8;
    /// <summary>How long it shrinks after unmuting. Quicker: red while the mic is live misleads.</summary>
    public const double EbbSeconds = .5;
    const double FloodEdge = .16;       // of the circle: each light fades over about two frames, or it would move in jerks

    /// <summary>True for lights that are not function buttons, and before the first status arrives.</summary>
    public static bool IsOn(Status? s, int light) => s is null || light switch
    {
        3 => s.Monitor != 0,
        4 => s.Voice != 0,
        9 => s.Phantom48V != 0,
        10 => s.Virtual71 != 0,
        11 => s.EqPreset != 0,
        _ => true,
    };

    /// <summary>Which look a light is showing: its On look (true) or its Off look.</summary>
    public static bool ShowsOn(AppState a, Status? s, int light) => a.StatusHidden.Contains(light) || IsOn(s, light);

    public static Rgb Light(AppState a, Status? s, int light, double t, bool showPads = true, double muteTurn = double.NegativeInfinity)
    {
        double red = s is null || a.MuteKeeps.Contains(light) ? 0 : Reached(a, light, s.Muted, t - muteTurn);
        var muted = Effects.Dim(Muted, Lights.Bar.Contains(light) ? a.MuteBar : a.MuteButtons);     // ignores the other dimmers
        if (red >= 1) return muted;
        var c = showPads && a.PadsFlashWhite && s is { PadLevel: > 0 } && Lights.IsPad(light)
            ? PadPlaying
            : Effects.At(a.Current.For(light, ShowsOn(a, s, light)), light, t);
        c = Effects.Dim(c, a.Current.AllLights);
        return red <= 0 ? c : Effects.Blend(c, muted, red);
    }

    /// <summary>
    /// The moment to pass as muteTurn when the mic has just been muted or unmuted at <paramref name="t"/>. A circle
    /// that is still moving turns round where it is, so the start is set back to match its size.
    /// </summary>
    public static double Turn(bool muted, double t, double last)
    {
        double size = Size(!muted, t - last);
        return muted ? t - size * FloodSeconds : t - (1 - size) * EbbSeconds;
    }

    /// <summary>Size of the red circle, 0-1: grows while muted, shrinks after.</summary>
    static double Size(bool muted, double age) => Math.Clamp(muted ? age / FloodSeconds : 1 - age / EbbSeconds, 0, 1);

    /// <summary>How far the edge of the circle has passed a light, 0-1. On a mute the nearest light that turns red does so at once, however short the mute.</summary>
    static double Reached(AppState a, int light, bool muted, double age)
    {
        double part = Math.Clamp((Size(muted, age) - Lights.FromMicKnob[light] * (1 - FloodEdge)) / FloodEdge, 0, 1);
        return muted && part < 1 && IsNearestRed(a, light) ? 1 : part;
    }

    static bool IsNearestRed(AppState a, int light)
    {
        for (int i = 0; i < Protocol.LightCount; i++)
            if (Lights.FromMicKnob[i] < Lights.FromMicKnob[light] && !a.MuteKeeps.Contains(i)) return false;
        return true;
    }

    public static Rgb[] Frame(AppState a, Status? s, double t, double muteTurn = double.NegativeInfinity)
    {
        var frame = new Rgb[Protocol.LightCount];
        for (int i = 0; i < frame.Length; i++) frame[i] = Light(a, s, i, t, muteTurn: muteTurn);
        return frame;
    }
}
