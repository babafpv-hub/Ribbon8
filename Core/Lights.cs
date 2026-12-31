namespace Sc8Lights.Core;

/// <summary>The 12 lights, by their number on the device (0-11).</summary>
public static class Lights
{
    public static readonly string[] Names =
        ["Bar right", "Bar middle", "Bar left", "Mic Monitor", "Voice Changer",
         "Pad D", "Pad C", "Pad B", "Pad A", "48V", "7.1", "EQ"];

    public static readonly int[] Bar = [0, 1, 2], Pads = [5, 6, 7, 8], Buttons = [3, 4, 9, 10, 11];

    /// <summary>Ribbons from top to bottom.</summary>
    public static readonly int[] RowOrder = [2, 1, 0, 8, 7, 6, 5, 3, 4, 9, 10, 11];

    /// <summary>Each light's place in Flow and Wave. Runs right to left, as the device numbers the bar and pads.</summary>
    public static readonly int[] Travel = [0, 1, 2, 10, 11, 3, 4, 5, 6, 9, 8, 7];

    /// <summary>Distance from the Mic knob, which mutes when pressed: 0 is the nearest light, 1 the farthest. Measured on the drawing of the SC8.</summary>
    public static readonly double[] FromMicKnob = [.51, .25, 0, .32, .85, .99, .76, .53, .29, .54, .77, 1];

    public static bool IsButton(int light) => Buttons.Contains(light);
    public static bool IsPad(int light) => Pads.Contains(light);
}
