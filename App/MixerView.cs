using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Sc8Lights.Core;
using Windows.Foundation;
using Windows.UI;

namespace Sc8Lights;

/// <summary>A drawing of the SC8 with its lights live. Click a light to select it.</summary>
public sealed partial class MixerView : Grid
{
    const float W = 960, H = 590;       // drawing units, same as the mockup
    static readonly Color Ink = Rgba(0xe9ebe8), Body = Rgba(0x232527);
    static readonly Dictionary<int, string> Captions = new()
    { [3] = "MIC MON", [4] = "VOICE", [5] = "D", [6] = "C", [7] = "B", [8] = "A", [9] = "48V", [10] = "7.1", [11] = "EQ" };

    // place and corner radius of each light
    static readonly (Rect Box, float Radius)[] Spots = [.. Enumerable.Range(0, 12).Select(i => i switch
    {
        <= 2 => (new Rect(300 + (2 - i) * 122, 531, 120, 14), 3f),                             // bar: 0 is on the right
        4 => (new Rect(675, 152, 120, 54), 27f),
        >= 5 and <= 8 => (new Rect(480 + (8 - i) * 104, 376, 92, 92), 9f),                     // A B C D
        _ => (new Rect(480 + (i == 3 ? 0 : i - 8) * 104, 284, 92, 72), 9f),                    // Mic Monitor, 48V, 7.1, EQ
    })];

    readonly CanvasControl canvas = new();
    readonly Canvas buttons = new();
    readonly ToggleButton[] hits;

    public MixerView()
    {
        Children.Add(canvas);
        Children.Add(buttons);
        hits = [.. Enumerable.Range(0, 12).Select(light =>
        {
            var b = new ToggleButton { Style = Ui.Style("Chip"), Background = Ui.Brush("Clear"), CornerRadius = new(4), MinWidth = 0, MinHeight = 0 };
            b.Named(Sc8.Names[light]);
            ToolTipService.SetToolTip(b, Sc8.Names[light]);
            b.Click += (_, _) => App.Editor.Select(light, Ui.CtrlDown, App.Engine.Status.Mixer);
            return b;
        })];
        foreach (int light in Sc8.RowOrder) buttons.Children.Add(hits[light]);   // Tab goes in the same order as the ribbons
        canvas.Draw += Draw;
        SizeChanged += (_, _) => PlaceButtons();
        Unloaded += (_, _) => canvas.RemoveFromVisualTree();
    }

    public void Redraw() => canvas.Invalidate();

    public void Sync()
    {
        for (int i = 0; i < hits.Length; i++) hits[i].IsChecked = App.Editor.Selection.Contains(i);
        Redraw();
    }

    void PlaceButtons()
    {
        double k = ActualWidth / W;
        for (int i = 0; i < hits.Length; i++)
        {
            var r = Spots[i].Box;
            if (i <= 2) r = new(r.X, r.Y - 16, r.Width, r.Height + 32);     // the bar is thin: give it more to hit
            (hits[i].Width, hits[i].Height) = (r.Width * k, r.Height * k);
            Canvas.SetLeft(hits[i], r.X * k);
            Canvas.SetTop(hits[i], r.Y * k);
        }
    }

    void Draw(CanvasControl sender, CanvasDrawEventArgs e)
    {
        var g = e.DrawingSession;
        g.Transform = Matrix3x2.CreateScale((float)(sender.ActualWidth / W));
        var status = App.Engine.Status;
        var colors = Composer.Frame(App.Editor.State, status.Mixer, App.Time, App.MuteTurn(status));

        Glow(sender, g, colors, Sc8.Bar, 34, .55f);
        g.FillRoundedRectangle(14, 12, 932, 540, 34, 34, Rgba(0x1a1b1d));
        g.FillRoundedRectangle(14, 12, 932, 512, 34, 34, Body);
        g.DrawRoundedRectangle(34, 30, 892, 476, 22, 22, Ink, 2);
        using (var path = new CanvasPathBuilder(sender))
        {
            path.BeginFigure(35, 112);
            path.AddLine(430, 112);
            path.AddQuadraticBezier(new(452, 112), new(466, 130));
            path.AddLine(548, 236);
            path.AddQuadraticBezier(new(562, 254), new(586, 254));
            path.AddLine(925, 254);
            path.EndFigure(CanvasFigureLoop.Open);
            using var line = CanvasGeometry.CreatePath(path);
            g.DrawGeometry(line, Rgba(0x111214), 5);
        }
        Glow(sender, g, colors, [.. Enumerable.Range(3, 9)], 12, .3f);

        for (int k = 0; k < 36; k++) g.FillRoundedRectangle(k < 18 ? 92 + k * 20 : 512 + (k - 18) * 20, 62, 9, 20, 3, 3, Rgba(0x53575a));
        Text(g, "SC8", 480, 76, 22, Ink, bold: true);
        Knob(g, 160, 222, 64, "Game / Chat");
        Knob(g, 375, 232, 50, "Output");
        Knob(g, 128, 410, 50, "Mic");
        Knob(g, 330, 410, 50, "Aux");
        (string, float, float)[] voices = [("Autotune", 735, 120), ("Elder", 846, 142), ("Monster", 872, 176), ("Robot", 848, 210),
            ("Megaphone", 735, 238), ("Baby", 626, 210), ("Female", 602, 176), ("Male", 626, 142)];
        foreach (var (name, x, y) in voices) Text(g, name, x, y, 13, Ink);

        for (int i = 0; i < colors.Length; i++)
        {
            var (r, radius) = Spots[i];
            double level = Ui.Level(colors[i]);
            var fill = level <= 0 ? Rgba(0x34373a) : Ui.AtLevel(colors[i], .16 + .84 * Math.Pow(level, .75));
            g.FillRoundedRectangle(r, radius, radius, fill);
            if (App.Editor.Selection.Contains(i))
                g.DrawRoundedRectangle(new Rect(r.X - 5, r.Y - 5, r.Width + 10, r.Height + 10), radius + 5, radius + 5, Colors.White, 4);
            if (Captions.TryGetValue(i, out var caption))
                Text(g, caption, (float)(r.X + r.Width / 2), (float)(r.Y + r.Height / 2), i is >= 5 and <= 8 ? 28 : 18,
                    fill.R * .3 + fill.G * .59 + fill.B * .11 > 95 ? Rgba(0x101113) : Colors.White, bold: true);
        }
    }

    static void Glow(ICanvasResourceCreator on, CanvasDrawingSession g, Rgb[] colors, int[] lights, float extra, float opacity)
    {
        using var shapes = new CanvasCommandList(on);
        using (var s = shapes.CreateDrawingSession())
            foreach (int i in lights)
            {
                var r = Spots[i].Box;
                s.FillRectangle((float)r.X - 6, (float)r.Y - (i <= 2 ? 0 : 6), (float)r.Width + 12, (float)r.Height + extra,
                    Color.FromArgb(255, colors[i].R, colors[i].G, colors[i].B));
            }
        using var blur = new GaussianBlurEffect { Source = shapes, BlurAmount = 26 };
        using var faded = new OpacityEffect { Source = blur, Opacity = opacity };
        g.DrawImage(faded);
    }

    static void Knob(CanvasDrawingSession g, float x, float y, float r, string name)
    {
        using (var path = new CanvasPathBuilder(g))
        {
            float a = r + 13, start = MathF.PI * .75f, sweep = MathF.PI * 1.5f;     // open at the bottom
            path.BeginFigure(x + a * MathF.Cos(start), y + a * MathF.Sin(start));
            path.AddArc(new Vector2(x, y), a, a, start, sweep);
            path.EndFigure(CanvasFigureLoop.Open);
            using var arc = CanvasGeometry.CreatePath(path);
            g.DrawGeometry(arc, Ink, 3);
        }
        g.FillCircle(x, y, r, Rgba(0x0f1011));
        g.FillCircle(x, y, r * .76f, Rgba(0x3a3d40));
        g.DrawLine(x, y - r * .38f, x, y - r * .7f, Colors.White, 5);
        Text(g, name, x, y + r + 33, 15, Ink);
    }

    static void Text(CanvasDrawingSession g, string text, float x, float y, float size, Color color, bool bold = false)
    {
        using var format = new CanvasTextFormat
        {
            FontFamily = "Bahnschrift", FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            HorizontalAlignment = CanvasHorizontalAlignment.Center, VerticalAlignment = CanvasVerticalAlignment.Center,
            WordWrapping = CanvasWordWrapping.NoWrap,
        };
        g.DrawText(text, x, y, color, format);
    }

    static Color Rgba(uint rgb) => Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
