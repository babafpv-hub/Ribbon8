using Sc8Lights.Core;

namespace Sc8Lights;

/// <summary>Stands in for the SC8 with --no-device[=muted|mute|off|pad|unplugged|genie], so the window can be tried without touching the lights.</summary>
sealed class FakeMixer(string mode) : ILightDevice
{
    Rgb[] shown = new Rgb[Protocol.LightCount];
    int on = mode == "off" ? 0 : 1;

    public static ILightDevice? Open(string mode) => mode == "unplugged" ? null : new FakeMixer(mode);
    public void SetColors(ReadOnlySpan<Rgb> lights) => shown = lights.ToArray();
    public Status? ReadStatus() => new(16, mode == "muted" || mode == "mute" && Environment.TickCount64 / 3000 % 2 == 1, mode == "pad" ? 9 : 0, on, on, on, on, on,
        mode == "genie" ? new Rgb[Protocol.LightCount] : shown);
    public void Dispose() { }
}
