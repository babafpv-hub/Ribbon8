using Microsoft.Graphics.Canvas;
using Sc8Lights.Core;

namespace Sc8Lights;

/// <summary>The next 12 seconds of each light: colour is colour, thickness is brightness.</summary>
static class RibbonPainter
{
    public const double Seconds = 12;

    public static void Draw(CanvasDrawingSession g, float width, float height, float step, AppState a, Status? s, double now,
        double muteTurn = double.NegativeInfinity)
    {
        float row = height / Sc8.RowOrder.Length, thin = Math.Min(2, row / 4), gap = row > 10 ? 4 : .5f;
        g.Antialiasing = CanvasAntialiasing.Aliased;    // columns touch without seams
        for (int k = 0; k < Sc8.RowOrder.Length; k++)
        {
            int light = Sc8.RowOrder[k];
            for (float x = 0; x < width; x += step)
            {
                var c = Composer.Light(a, s, light, now + x / width * Seconds, showPads: false, muteTurn);
                double b = Ui.Level(c);
                float h = thin + (row - gap - thin) * (float)b;
                var color = b <= 0 ? Windows.UI.Color.FromArgb(255, 58, 70, 78) : Ui.AtLevel(c, .25 + .75 * b);
                g.FillRectangle(x, k * row + (row - h) / 2, step, h, color);
            }
        }
        g.Antialiasing = CanvasAntialiasing.Antialiased;
    }
}
