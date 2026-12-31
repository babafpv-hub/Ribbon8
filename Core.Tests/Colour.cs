namespace Sc8Lights.Core.Tests;

static class Colour
{
    public static Rgb Hex(string s)
    {
        var b = Convert.FromHexString(s);
        return new(b[0], b[1], b[2]);
    }

    /// <summary>Same colour, allowing 1 per channel for rounding.</summary>
    public static void Near(Rgb want, Rgb got) => Assert.True(
        Math.Abs(want.R - got.R) <= 1 && Math.Abs(want.G - got.G) <= 1 && Math.Abs(want.B - got.B) <= 1,
        $"want {want}, got {got}");
}
