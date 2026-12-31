using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Sc8Lights.Core;

namespace Sc8Lights;

/// <summary>Saved looks as small pictures of their ribbons. Click applies; right-click renames, replaces or deletes.</summary>
public sealed partial class LooksBar : Grid
{
    readonly StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    readonly List<(Look Look, Button Button, CanvasControl Picture)> shown = [];

    /// <summary>A dialog is open, so window shortcuts must not act.</summary>
    public bool Asking { get; private set; }

    public LooksBar()
    {
        ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        Children.Add(new ScrollViewer
        {
            Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollMode = ScrollMode.Disabled,
        });
        var save = new Button { Content = "Save look", Style = Ui.Style("Chip"), Margin = new(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        save.Click += async (_, _) => await AskName("Save look", "Save", "", App.Editor.Save, "Replace");
        SetColumn(save, 1);
        Children.Add(save);
    }

    public void Sync()
    {
        var looks = BuiltIn.Looks.Concat(App.Editor.State.Saved).ToList();
        if (!looks.SequenceEqual(shown.Select(s => s.Look), ReferenceEqualityComparer.Instance)) Rebuild(looks);
        foreach (var (look, button, _) in shown) Ui.Paint(button, look.SameAs(App.Editor.State.Current));
    }

    void Rebuild(List<Look> looks)
    {
        row.Children.Clear();
        foreach (var s in shown) s.Picture.RemoveFromVisualTree();
        shown.Clear();
        foreach (var look in looks)
        {
            var picture = new CanvasControl { Width = 96, Height = 30 };
            var state = BuiltIn.Start with { Current = look };
            picture.Draw += (c, e) => RibbonPainter.Draw(e.DrawingSession, (float)c.ActualWidth, (float)c.ActualHeight, 2, state, null, 0);
            var name = new TextBlock { Text = look.Name, FontFamily = new("Bahnschrift"), FontSize = 13, MaxWidth = 96, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Left };
            var content = new StackPanel { Spacing = 3 };
            content.Children.Add(picture);
            content.Children.Add(name);
            var button = new Button { Content = content, Style = Ui.Style("Chip"), Padding = new(7, 7, 7, 4) }.Named("Look: " + look.Name);
            ToolTipService.SetToolTip(button, look.Name);
            button.Click += (_, _) => App.Editor.Apply(look);
            if (!BuiltIn.Looks.Contains(look, ReferenceEqualityComparer.Instance)) button.ContextFlyout = Menu(look.Name);
            row.Children.Add(button);
            shown.Add((look, button, picture));
        }
    }

    MenuFlyout Menu(string name)
    {
        MenuFlyoutItem Item(string text, Action act)
        {
            var i = new MenuFlyoutItem { Text = text };
            i.Click += (_, _) => act();
            return i;
        }
        var menu = new MenuFlyout();
        menu.Items.Add(Item("Rename", async () => await AskName("Rename look", "Rename", name, (to, _) => App.Editor.Rename(name, to), null)));
        menu.Items.Add(Item("Replace with current lights", () => App.Editor.Save(name, overwrite: true)));
        menu.Items.Add(Item("Delete", () => App.Editor.Delete(name)));     // Ctrl+Z brings it back
        return menu;
    }

    /// <param name="whenTaken">Button text that confirms replacing a look of the same name, or null if that isn't possible.</param>
    async Task AskName(string title, string button, string start, Func<string, bool, SaveResult> act, string? whenTaken)
    {
        if (Asking) return;
        var box = new TextBox { Text = start, MaxLength = 40, PlaceholderText = "Name" }.Named("Name");
        var problem = new TextBlock { Style = Ui.Style("Label"), TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 0), MinHeight = 20 };
        var panel = new StackPanel { Width = 320 };
        panel.Children.Add(box);
        panel.Children.Add(problem);
        var dialog = new ContentDialog
        { XamlRoot = XamlRoot, Title = title, Content = panel, PrimaryButtonText = button, CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary };
        bool replace = false;
        box.TextChanged += (_, _) => (replace, problem.Text, dialog.PrimaryButtonText) = (false, "", button);
        box.Loaded += (_, _) => { box.Focus(FocusState.Programmatic); box.SelectAll(); };
        dialog.PrimaryButtonClick += (_, e) =>
        {
            var result = act(box.Text, replace);
            if (result == SaveResult.Saved) return;
            e.Cancel = true;
            problem.Announce(result switch
            {
                SaveResult.NameEmpty => "Type a name first.",
                SaveResult.NameReserved => "Rainbow, Calm and Night come with the app. Pick another name.",
                _ when whenTaken is not null => "You already have a look with this name. Replace it?",
                _ => "You already have a look with this name.",
            });
            if (result == SaveResult.NameTaken && whenTaken is not null) (replace, dialog.PrimaryButtonText) = (true, whenTaken);
        };
        Asking = true;
        try { await dialog.ShowAsync(); }
        finally { Asking = false; }
    }
}
