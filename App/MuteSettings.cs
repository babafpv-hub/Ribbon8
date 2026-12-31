using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Sc8Lights.Core;

namespace Sc8Lights;

/// <summary>Which lights turn red while the mic is muted, and how bright. Opens from the Mute button.</summary>
public sealed partial class MuteSettings : StackPanel
{
    readonly Dictionary<int, ToggleButton> lights = [];
    readonly (Grid Row, Slider Slider, TextBlock Value) bar = Ui.SliderRow("Bar", "Bar brightness when muted", 100);
    readonly (Grid Row, Slider Slider, TextBlock Value) buttons = Ui.SliderRow("Pads, buttons", "Pads and buttons brightness when muted", 100);
    bool syncing;

    public MuteSettings()
    {
        Width = 420;
        RequestedTheme = ElementTheme.Dark;

        Heading("Turn red when muted");
        LightRow("Bar", (2, "Left"), (1, "Middle"), (0, "Right"));
        LightRow("Pads", (8, "A"), (7, "B"), (6, "C"), (5, "D"));
        LightRow("Buttons", (3, "Mic Mon"), (4, "Voice"), (9, "48V"), (10, "7.1"), (11, "EQ"));
        Quiet("The others keep their own colours. At least one light turns red.");

        Heading("Brightness of the red").Margin = new(0, 16, 0, 4);
        foreach (var (row, slider, _) in new[] { bar, buttons })
        {
            slider.Minimum = AppState.LeastMute * 100;
            Children.Add(row);
        }
        bar.Slider.ValueChanged += (_, e) => { if (!syncing) App.Editor.SetMute(bar: e.NewValue / 100); };
        buttons.Slider.ValueChanged += (_, e) => { if (!syncing) App.Editor.SetMute(buttons: e.NewValue / 100); };
        Quiet("Mute the mic to see it on the SC8.");
    }

    TextBlock Heading(string text)
    {
        var t = new TextBlock { Text = text, Style = Ui.Style("Label"), Margin = new(0, 0, 0, 4) };
        Children.Add(t);
        return t;
    }

    void Quiet(string text) => Children.Add(new TextBlock
    { Text = text, TextWrapping = TextWrapping.Wrap, Style = Ui.Style("Label"), Foreground = Ui.Brush("Quiet"), FontSize = 13, Margin = new(0, 4, 0, 0) });

    void LightRow(string name, params (int Light, string Text)[] items)
    {
        var grid = new Grid { MinHeight = 36 };
        grid.ColumnDefinitions.Add(new() { Width = new(102) });
        grid.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        grid.Children.Add(new TextBlock { Text = name, Style = Ui.Style("Label"), Foreground = Ui.Brush("Quiet") });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(row, 1);
        grid.Children.Add(row);
        foreach (var (light, text) in items)
        {
            var b = new ToggleButton { Content = text, Style = Ui.Style("Chip"), Padding = new(10, 5, 10, 5), MinWidth = 0 }.Named($"{Sc8.Names[light]} turns red when muted");
            b.Click += (_, _) => App.Editor.SetRedWhenMuted(light, App.Editor.State.MuteKeeps.Contains(light));
            lights[light] = b;
            row.Children.Add(b);
        }
        Children.Add(grid);
    }

    public void Sync()
    {
        syncing = true;
        foreach (var (light, b) in lights) Ui.Paint(b, !App.Editor.State.MuteKeeps.Contains(light));
        Show(bar, App.Editor.State.MuteBar);
        Show(buttons, App.Editor.State.MuteButtons);
        syncing = false;
    }

    static void Show((Grid Row, Slider Slider, TextBlock Value) row, double level)
    {
        row.Slider.Value = level * 100;
        row.Value.Text = $"{level * 100:0}%";
    }
}
