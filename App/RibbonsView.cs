using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Sc8Lights.Core;

namespace Sc8Lights;

/// <summary>12 named rows. Click selects, Ctrl+click adds, dragging up or down dims.</summary>
public sealed partial class RibbonsView : Grid
{
    const double DragPerPixel = .006, DragStart = 3;

    readonly CanvasControl canvas = new() { Margin = new(6, 0, 0, 0) };
    readonly ToggleButton[] names;
    double pressedAt, startBrightness;
    bool pressed, dragging;
    int? narrowTo;      // pressed inside a larger selection: a click selects only this one, a drag dims them all

    public RibbonsView()
    {
        ColumnDefinitions.Add(new() { Width = new(136) });
        ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        names = Sc8.RowOrder.Select((light, row) =>
        {
            RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) });
            var b = new ToggleButton
            {
                Style = Ui.Style("Chip"), Padding = new(8, 0, 8, 0), HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, CornerRadius = new(5),
            };
            b.Click += (_, _) => App.Editor.Select(light, Ui.CtrlDown, App.Engine.Status.Mixer);
            SetRow(b, row);
            Children.Add(b);
            return b;
        }).ToArray();
        SetColumn(canvas, 1);
        SetRowSpan(canvas, names.Length);
        Children.Add(canvas);

        canvas.Named("Ribbons: the next 12 seconds of every light");
        canvas.Draw += Draw;
        canvas.PointerPressed += Press;
        canvas.PointerMoved += Move;
        canvas.PointerReleased += (_, e) =>
        {
            if (pressed && !dragging && narrowTo is { } light) App.Editor.Select(light, false, App.Engine.Status.Mixer);
            canvas.ReleasePointerCapture(e.Pointer);
        };
        canvas.PointerCaptureLost += (_, _) => pressed = dragging = false;
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Arrow);
        Unloaded += (_, _) => canvas.RemoveFromVisualTree();
    }

    public void Redraw() => canvas.Invalidate();

    public void Sync()
    {
        for (int row = 0; row < names.Length; row++)
        {
            int light = Sc8.RowOrder[row];
            string text = Sc8.Names[light];
            if (Sc8.IsButton(light) && !App.Editor.State.StatusHidden.Contains(light))
                text += Composer.IsOn(App.Engine.Status.Mixer, light) ? "  on" : "  off";
            names[row].Content = text;
            Ui.Paint(names[row].Named(text), App.Editor.Selection.Contains(light), "Clear", "Quiet");
        }
    }

    void Draw(CanvasControl sender, CanvasDrawEventArgs e)
    {
        var g = e.DrawingSession;
        float w = (float)sender.ActualWidth, h = (float)sender.ActualHeight;
        if (w < 10 || h < 10) return;
        var status = App.Engine.Status;
        RibbonPainter.Draw(g, w, h, 3, App.Editor.State, status.Mixer, App.Time, App.MuteTurn(status));
        g.FillRectangle(0, 0, 3, h, Colors.White);      // now
    }

    void Press(object sender, PointerRoutedEventArgs e)
    {
        var p = e.GetCurrentPoint(canvas);
        if (!p.Properties.IsLeftButtonPressed) return;
        int light = Sc8.RowOrder[Math.Clamp((int)(p.Position.Y / canvas.ActualHeight * names.Length), 0, names.Length - 1)];
        var mixer = App.Engine.Status.Mixer;
        bool add = Ui.CtrlDown;
        narrowTo = !add && App.Editor.Selection.Count > 1 && App.Editor.Selection.Contains(light) ? light : null;
        if (add || !App.Editor.Selection.Contains(light)) App.Editor.Select(light, add, mixer);
        else App.Editor.SelectGroup(App.Editor.Selection, mixer);   // edit what the ribbons are showing
        if (!App.Editor.Selection.Contains(light)) return;          // just removed
        // Brightness of the grabbed ribbon, whichever light is first in the selection
        startBrightness = App.Editor.State.Current.For(light, App.Editor.EditingOn(light)).Brightness;
        pressedAt = p.Position.Y;
        pressed = canvas.CapturePointer(e.Pointer);
    }

    void Move(object sender, PointerRoutedEventArgs e)
    {
        if (!pressed) return;
        double up = pressedAt - e.GetCurrentPoint(canvas).Position.Y;
        if (!dragging && Math.Abs(up) <= DragStart) return;
        dragging = true;
        double b = Math.Clamp(startBrightness + up * DragPerPixel, 0, 1);
        App.Editor.Set(l => l with { Brightness = b }, "brightness");
    }
}
