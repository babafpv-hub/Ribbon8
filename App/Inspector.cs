using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Sc8Lights.Core;
using Windows.UI;

namespace Sc8Lights;

/// <summary>Settings of the selected lights.</summary>
public sealed partial class Inspector : StackPanel
{
    readonly TextBlock title = new() { FontFamily = new("Bahnschrift"), FontSize = 30, FontWeight = FontWeights.SemiBold };
    readonly ToggleButton whenOn = Chip("When on"), whenOff = Chip("When off"), outOfSync = Chip("Out of sync"), showStatus = Chip("Show button status");
    readonly StackPanel sides = new() { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock hint = new() { Style = Ui.Style("Label"), Foreground = Ui.Brush("Quiet"), FontSize = 13, MinHeight = 18 };
    readonly RadioButton[] effects;
    readonly (Slider Slider, TextBlock Value) hue, strength, brightness, speed;
    readonly UIElement hueRow;
    readonly ColorsRow colors = new();      // takes the place of Colour for Cycle and Flow
    readonly DispatcherQueueTimer speedSoon;
    bool syncing, speedHeld;

    static ToggleButton Chip(string text) => new() { Content = text, Style = Ui.Style("Chip") };

    public Inspector()
    {
        var head = new Grid { MinHeight = 40, ColumnSpacing = 16 };
        head.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(sides, 1);
        foreach (var b in new[] { showStatus, whenOn, whenOff }) sides.Children.Add(b);
        whenOn.Click += (_, _) => App.Editor.SetSide(true);
        whenOff.Click += (_, _) => App.Editor.SetSide(false);
        showStatus.Click += (_, _) =>
        {
            bool hide = SelectedButtons().Any(i => !App.Editor.State.StatusHidden.Contains(i));
            foreach (int i in SelectedButtons()) App.Editor.SetStatusHidden(i, hide);
        };
        ToolTipService.SetToolTip(showStatus, "Bright when the button is on, dim when it is off");
        head.Children.Add(title);
        head.Children.Add(sides);
        Children.Add(head);
        Children.Add(hint);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new(0, 6, 0, 8) };
        effects = [.. Enum.GetValues<Effect>().Select(fx =>
        {
            var b = new RadioButton { Content = fx.ToString(), Style = Ui.Style("Chip"), GroupName = "effect", MinWidth = 0 };
            b.Click += (_, _) => App.Editor.Set(l => l with { Effect = fx }, "effect");
            // arrow keys move the choice without a click
            b.Checked += (_, _) => { if (!syncing && App.Editor.Shown.Effect != fx) App.Editor.Set(l => l with { Effect = fx }, "effect"); };
            row.Children.Add(b);
            return b;
        })];
        Children.Add(new ScrollViewer      // only scrolls with large Windows text
        {
            Content = row, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });

        hue = Row("Colour", 359, v => App.Editor.Set(l => l with { Hue = v }, "hue"));
        hueRow = Children[^1];
        Children.Add(colors);
        strength = Row("Strength", 100, v => App.Editor.Set(l => l with { Strength = v / 100 }, "strength"));
        brightness = Row("Brightness", 100, v => App.Editor.Set(l => l with { Brightness = v / 100 }, "brightness"));
        speed = Row("Speed", 100, _ => SpeedMoved());
        Rainbow(hue.Slider);

        var speedRow = (Grid)Children[^1];
        speedRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        outOfSync.Padding = new(12, 5, 12, 5);
        outOfSync.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(outOfSync, 3);
        speedRow.Children.Add(outOfSync);
        ToolTipService.SetToolTip(outOfSync, "Each light keeps its own time");
        outOfSync.Click += (_, _) =>
        {
            bool v = !App.Editor.Shown.OutOfSync;
            App.Editor.Set(l => l with { OutOfSync = v }, "out of sync");
        };

        // Speed waits until the slider is let go: changing it moves the real lights to another moment
        // of their cycle, so doing that all through a drag would make them jump about.
        speedSoon = DispatcherQueue.CreateTimer();
        speedSoon.Interval = TimeSpan.FromMilliseconds(300);
        speedSoon.IsRepeating = false;
        speedSoon.Tick += (_, _) => { if (!speedHeld) App.Editor.Commit(); };
        speed.Slider.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => speedHeld = true), true);
        speed.Slider.AddHandler(PointerReleasedEvent, new PointerEventHandler((_, _) => SpeedReleased()), true);
        speed.Slider.AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, _) => SpeedReleased()), true);
    }

    (Slider, TextBlock) Row(string name, double max, Action<double> changed)
    {
        var (grid, slider, value) = Ui.SliderRow(name, name, max);
        slider.ValueChanged += (_, e) => { if (!syncing) changed(e.NewValue); };
        Children.Add(grid);
        return (slider, value);
    }

    static void Rainbow(Slider s)
    {
        var strip = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 0) };
        for (int i = 0; i <= 6; i++)
        {
            var c = Effects.At(new(Effect.Solid, i * 60, 1, 1, 1), 0, 0);
            strip.GradientStops.Add(new() { Offset = i / 6.0, Color = Color.FromArgb(255, c.R, c.G, c.B) });
        }
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
        {
            s.Resources["SliderTrackFill" + state] = strip;
            s.Resources["SliderTrackValueFill" + state] = Ui.Brush("Clear");
        }
        s.Background = strip;
        s.Foreground = Ui.Brush("Clear");
    }

    static IEnumerable<int> SelectedButtons() => App.Editor.Selection.Where(Sc8.IsButton);

    void SpeedMoved()
    {
        speed.Value.Text = $"{speed.Slider.Value:0}%";
        double period = Effects.PeriodFromSpeed(speed.Slider.Value / 100);
        App.Editor.SetLater(l => l with { Period = period }, "speed");
        speedSoon.Start();
    }

    void SpeedReleased()
    {
        speedHeld = false;
        App.Editor.Commit();
    }

    public void Sync()
    {
        syncing = true;
        var editor = App.Editor;
        var selected = editor.Selection;
        var look = editor.Shown;
        title.Text = selected.Count switch { 1 => Sc8.Names[selected[0]], 12 => "All 12 lights", var n => $"{n} lights" };

        bool allButtons = selected.All(Sc8.IsButton);
        bool hidden = selected.All(editor.State.StatusHidden.Contains);
        sides.Visibility = allButtons ? Visibility.Visible : Visibility.Collapsed;
        whenOn.Visibility = whenOff.Visibility = editor.OnlyNormalLook ? Visibility.Collapsed : Visibility.Visible;
        bool on = editor.EditingOn(selected[0]);
        Ui.Paint(whenOn, on);
        Ui.Paint(whenOff, !on);
        Ui.Paint(showStatus, !hidden, "Clear", "Quiet");
        if (!hidden) (showStatus.Background, showStatus.Foreground) = (Ui.Brush("Clear"), Ui.Brush("Light"));
        showStatus.Content = hidden ? "Button status hidden" : "Button status shown";
        bool showing = Composer.ShowsOn(editor.State, App.Engine.Status.Mixer, selected[0]);
        hint.Text = allButtons && selected.Count == 1 && !hidden && showing != on
            ? $"{Sc8.Names[selected[0]]} is {(showing ? "on" : "off")} now, so this look isn't showing." : "";

        foreach (var b in effects)
        {
            bool chosen = (string)b.Content == look.Effect.ToString();
            Ui.Paint(b, chosen);
        }
        bool many = look.Effect is Effect.Cycle or Effect.Flow;
        hueRow.Visibility = many ? Visibility.Collapsed : Visibility.Visible;
        colors.Visibility = many ? Visibility.Visible : Visibility.Collapsed;
        colors.Show(look.Colors);
        Show(hue, look.Hue, "°", look.Effect != Effect.Off);
        Show(strength, look.Strength * 100, "%", look.Effect != Effect.Off);
        Show(brightness, look.Brightness * 100, "%", look.Effect != Effect.Off);
        Ui.Paint(outOfSync, look.OutOfSync && Effects.HasSync(look.Effect));
        outOfSync.IsEnabled = Effects.HasSync(look.Effect);
        if (!editor.IsWaiting)
            Show(speed, Effects.SpeedFromPeriod(look.Period) * 100, "%", look.Effect is not (Effect.Solid or Effect.Off));
        syncing = false;
    }

    static void Show((Slider Slider, TextBlock Value) row, double v, string unit, bool enabled)
    {
        row.Slider.Value = v;
        row.Slider.IsEnabled = enabled;
        row.Slider.Opacity = row.Value.Opacity = enabled ? 1 : .35;
        row.Value.Text = $"{v:0}{unit}";
    }
}
