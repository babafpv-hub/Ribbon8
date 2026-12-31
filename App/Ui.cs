using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Sc8Lights.Core;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;

namespace Sc8Lights;

static class Ui
{
    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];
    public static Style Style(string key) => (Style)Application.Current.Resources[key];

    /// <summary>Selected = light block with dark text.</summary>
    public static void Paint(ButtonBase b, bool on, string idle = "Raised", string idleText = "Light")
    {
        b.Background = Brush(on ? "Light" : idle);
        b.Foreground = Brush(on ? "Slate" : idleText);
        if (b is ToggleButton t) t.IsChecked = on;      // also undoes the button's own toggling, and tells screen readers
    }

    public static T Named<T>(this T e, string name) where T : DependencyObject
    {
        AutomationProperties.SetName(e, name);
        return e;
    }

    /// <summary>Label, slider and value in one line.</summary>
    public static (Grid Row, Slider Slider, TextBlock Value) SliderRow(string label, string spokenName, double max)
    {
        var grid = new Grid { MinHeight = 34 };
        grid.ColumnDefinitions.Add(new() { Width = new(102) });
        grid.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new() { Width = new(58) });
        var slider = new Slider { Maximum = max, StepFrequency = 1, SmallChange = 1, LargeChange = 10, IsThumbToolTipEnabled = false, VerticalAlignment = VerticalAlignment.Center }.Named(spokenName);
        var value = new TextBlock { Style = Style("Label"), Margin = new(12, 0, 0, 0) };
        Grid.SetColumn(slider, 1);
        Grid.SetColumn(value, 2);
        foreach (var c in new UIElement[] { new TextBlock { Text = label, Style = Style("Label") }, slider, value }) grid.Children.Add(c);
        return (grid, slider, value);
    }

    /// <summary>Shows a message and has screen readers say it.</summary>
    public static void Announce(this TextBlock t, string text)
    {
        if (t.Text == text) return;
        t.Text = text;
        AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite);
        if (text != "") FrameworkElementAutomationPeer.CreatePeerForElement(t)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    public static bool CtrlDown => InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);

    public static double Level(Rgb c) => Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0;

    /// <summary>The colour's own hue at another brightness, so that dim lights can still be recognised on screen.</summary>
    public static Color AtLevel(Rgb c, double level)
    {
        double k = level / Math.Max(Level(c), 1 / 255.0);
        byte B(byte v) => (byte)Math.Clamp(v * k, 0, 255);
        return Color.FromArgb(255, B(c.R), B(c.G), B(c.B));
    }
}
