using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Sc8Lights.Core;

namespace Sc8Lights;

public sealed partial class MainWindow : Window
{
    readonly DispatcherQueueTimer frames;
    readonly MuteSettings mute = new();
    bool syncing;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(DragArea);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "app.ico"));
        var bar = AppWindow.TitleBar;
        bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = Colors.Transparent;
        bar.ButtonForegroundColor = Colors.White;

        double scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Resize(new(Math.Min((int)(1196 * scale), screen.Width), Math.Min((int)(758 * scale), screen.Height)));
        SetMinimum(scale);
        // the ribbons take the height that is left; below their minimum the window scrolls
        Scroller.SizeChanged += (_, _) => Root.MinHeight = Scroller.ActualHeight;
        Root.Loaded += (_, _) => Root.XamlRoot.Changed += (x, _) => SetMinimum(x.RasterizationScale);      // moved to another screen

        AddGroup("All", Sc8.RowOrder);
        AddGroup("Bar", Sc8.Bar);
        AddGroup("Pads", Sc8.Pads);
        AddGroup("Buttons", Sc8.Buttons);
        var reset = new Button { Content = "Reset", Style = Ui.Style("Chip"), Margin = new(22, 0, 0, 0) }.Named("Reset selected lights");
        ToolTipService.SetToolTip(reset, "Selected lights go back to their original colours");
        reset.Click += (_, _) => App.Editor.Reset();
        Groups.Children.Add(reset);
        var muteButton = new Button { Content = "Mute", Style = Ui.Style("Chip") }.Named("Mute settings");
        ToolTipService.SetToolTip(muteButton, "Which lights turn red while the mic is muted, and how bright");
        muteButton.Flyout = new Flyout { Content = mute, Placement = FlyoutPlacementMode.Bottom, ShouldConstrainToRootBounds = false };
        Groups.Children.Add(muteButton);

        // Windows would start on the first control, the All lights slider, and keys meant for another program would dim the lights
        Root.Loaded += (_, _) => ((Control)Groups.Children[1]).Focus(FocusState.Programmatic);

        App.Editor.Changed += Sync;
        App.Engine.StatusChanged += () => DispatcherQueue.TryEnqueue(Sync);
        frames = DispatcherQueue.CreateTimer();
        frames.Interval = TimeSpan.FromMilliseconds(33);
        frames.Tick += (_, _) => { if (App.Animate) Redraw(); };
        AppWindow.Changed += (_, _) => RunFrames();
        RunFrames();
        Sync();
    }

    void SetMinimum(double scale)
    {
        if (AppWindow.Presenter is not OverlappedPresenter p) return;
        var screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var (w, h) = (Math.Min((int)(1040 * scale), screen.Width), Math.Min((int)(672 * scale), screen.Height));
        if (p.PreferredMinimumWidth != w || p.PreferredMinimumHeight != h) (p.PreferredMinimumWidth, p.PreferredMinimumHeight) = (w, h);
    }

    /// <summary>Draws only while the window can be seen.</summary>
    void RunFrames()
    {
        bool visible = AppWindow.IsVisible && AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };
        if (visible == frames.IsRunning) return;
        if (visible) { frames.Start(); Redraw(); } else frames.Stop();
    }

    void Redraw()
    {
        Mixer.Redraw();
        Ribbons.Redraw();
    }

    void AddGroup(string name, int[] lights)
    {
        var b = new Button { Content = name, Style = Ui.Style("Chip") }.Named("Select " + name);
        b.Click += (_, _) => App.Editor.SelectGroup(lights, App.Engine.Status.Mixer);
        Groups.Children.Add(b);
    }

    public void Sync()
    {
        syncing = true;
        AllLights.Value = App.Editor.State.Current.AllLights * 100;
        AllLightsValue.Text = $"{AllLights.Value:0}%";
        syncing = false;
        Mixer.Sync();
        Ribbons.Sync();
        Settings.Sync();
        Looks.Sync();
        mute.Sync();
        var s = App.Engine.Status;
        Notice.Announce(App.FileProblem ?? (
            !s.Connected ? "SC8 not connected. Changes show when you plug it in."
            : s.OtherProgram ? "Another program, such as Genie, is changing the lights."
            : s.Mixer is { Muted: true } ? (App.Editor.State.MuteKeeps.Count == 0 ? "Mic is muted: all lights are red." : "Mic is muted.") : ""));
        Redraw();
    }

    void OnAllLights(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!syncing) App.Editor.SetAllLights(e.NewValue / 100);
    }

    void OnUndo(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e)
    {
        if (Looks.Asking) return;       // Ctrl+Z belongs to the text box
        App.Editor.Undo();
        e.Handled = true;
    }

    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint window);
}
