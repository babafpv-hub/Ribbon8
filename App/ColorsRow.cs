using System.Collections.Immutable;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Sc8Lights.Core;
using Windows.UI;

namespace Sc8Lights;

/// <summary>What Cycle and Flow run through: the whole rainbow, or the user's own colours.</summary>
public sealed partial class ColorsRow : Grid
{
    // offered in this order when a colour is added; the first two start a new list
    static readonly Rgb[] Suggestions =
        [new(0, 0, 255), new(255, 0, 128), new(0, 255, 255), new(0, 255, 0), new(255, 200, 0), new(255, 80, 0), new(255, 0, 0), new(255, 255, 255)];

    readonly ToggleButton rainbow = new() { Content = "Rainbow", Style = Ui.Style("Chip"), Padding = new(12, 5, 12, 5) };
    readonly Button add = new() { Content = "+", Style = Ui.Style("Chip"), Padding = new(0), Width = 28, Height = 28 };
    readonly Button[] swatches;
    readonly ColorPicker picker = new()
    { IsAlphaEnabled = false, IsColorChannelTextInputVisible = false, IsColorSliderVisible = false, IsHexInputVisible = true };
    readonly Flyout flyout;
    ImmutableArray<Rgb> shown = [];
    int editing;
    bool syncing;

    public ColorsRow()
    {
        MinHeight = 34;
        ColumnDefinitions.Add(new() { Width = new(102) });
        ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        Children.Add(new TextBlock { Text = "Colours", Style = Ui.Style("Label") });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        SetColumn(row, 1);
        Children.Add(row);

        row.Children.Add(rainbow.Named("Whole rainbow"));
        ToolTipService.SetToolTip(rainbow, "Every colour");
        rainbow.Click += (_, _) =>
        {
            Set([]);        // even if the first light has none: others in the selection may
            Show(shown);    // the click has flipped the button; when nothing changed nobody else puts it back
        };
        // all made now and shown as needed: the picker stays attached to one while its colour changes
        swatches = [.. Enumerable.Range(0, LightLook.MostColors).Select(i =>
        {
            var b = new Button { Style = Ui.Style("Chip"), Padding = new(0), Width = 28, Height = 28 };
            b.Click += (_, _) => Edit(i);
            row.Children.Add(b);
            return b;
        })];
        row.Children.Add(add.Named("Add a colour"));
        ToolTipService.SetToolTip(add, "Add your own colour");
        add.Click += (_, _) =>
        {
            Rgb Next(ImmutableArray<Rgb> have) => Suggestions.FirstOrDefault(c => !have.Contains(c), Suggestions[0]);
            var next = shown.Add(Next(shown));
            if (next.Length == 1) next = next.Add(Next(next));      // one colour alone would stand still
            Set(next);
            UpdateLayout();
            Edit(next.Length - 1);
        };

        var remove = new Button { Content = "Remove this colour", Style = Ui.Style("Chip"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new(0, 12, 0, 0) };
        var panel = new StackPanel { RequestedTheme = ElementTheme.Dark };
        panel.Children.Add(picker);
        panel.Children.Add(remove);
        flyout = new() { Content = panel, Placement = FlyoutPlacementMode.Bottom, ShouldConstrainToRootBounds = false };
        picker.ColorChanged += (_, e) =>
        {
            if (!syncing && editing < shown.Length) Set(shown.SetItem(editing, new(e.NewColor.R, e.NewColor.G, e.NewColor.B)), "colour " + editing);
        };
        remove.Click += (_, _) =>
        {
            flyout.Hide();
            if (editing < shown.Length) Set(shown.RemoveAt(editing));
        };
    }

    static void Set(ImmutableArray<Rgb> colors, string what = "colours") => App.Editor.Set(l => l with { Colors = colors }, what);

    void Edit(int i)
    {
        syncing = true;
        editing = i;
        picker.Color = Color.FromArgb(255, shown[i].R, shown[i].G, shown[i].B);
        syncing = false;
        flyout.ShowAt(swatches[i]);
    }

    public void Show(ImmutableArray<Rgb> colors)
    {
        shown = colors;
        Ui.Paint(rainbow, colors.Length == 0);
        for (int i = 0; i < swatches.Length; i++)
        {
            swatches[i].Visibility = i < colors.Length ? Visibility.Visible : Visibility.Collapsed;
            if (i >= colors.Length) continue;
            var c = colors[i];
            swatches[i].Background = new SolidColorBrush(Color.FromArgb(255, c.R, c.G, c.B));
            swatches[i].Named($"Colour {i + 1}, #{c.R:X2}{c.G:X2}{c.B:X2}");
        }
        add.Visibility = colors.Length < swatches.Length ? Visibility.Visible : Visibility.Collapsed;
    }
}
