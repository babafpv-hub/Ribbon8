using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Sc8Lights.Core;
using Windows.UI.ViewManagement;

namespace Sc8Lights;

public partial class App : Application
{
    static readonly UISettings Windows = new();

    public static LightEngine Engine { get; private set; } = null!;
    public static Editor Editor { get; private set; } = null!;
    /// <summary>Why something could not be loaded or saved, or null.</summary>
    public static string? FileProblem { get; private set; }

    /// <summary>With Windows animations off the preview stands still. The real lights still move.</summary>
    public static bool Animate => Windows.AnimationsEnabled;
    public static double Time => Animate ? Engine.Now : 2;
    /// <summary>For the preview: without animations there is no growing circle.</summary>
    public static double MuteTurn(EngineStatus s) => Animate ? s.MuteTurn : double.NegativeInfinity;

    LookStore store = null!;
    DispatcherQueueTimer saveSoon = null!;
    Tray tray = null!;
    MainWindow? window;
    bool unsaved;

    public App() => InitializeComponent();

    /// <summary>Value of --name=value, "" for a bare --name, null if not given.</summary>
    static string? Option(string name) => Environment.GetCommandLineArgs().Skip(1)
        .Where(a => a == "--" + name || a.StartsWith($"--{name}=")).Select(a => a.Contains('=') ? a[(a.IndexOf('=') + 1)..] : "").FirstOrDefault();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var ui = DispatcherQueue.GetForCurrentThread();
        store = new(Option("data") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SC8Lights"));
        (var state, FileProblem) = store.Load();
        var fake = Option("no-device");
        Engine = new(fake is null ? Sc8Device.Open : () => FakeMixer.Open(fake), state);
        Editor = new(state, () => Engine.Now);

        saveSoon = ui.CreateTimer();
        saveSoon.IsRepeating = false;
        saveSoon.Tick += (_, _) => Save();
        Editor.Changed += () =>
        {
            if (ReferenceEquals(Engine.State, Editor.State)) return;    // only the selection changed
            Engine.State = Editor.State;
            unsaved = true;
            saveSoon.Interval = TimeSpan.FromMilliseconds(500);
            saveSoon.Start();       // starts the wait again
        };
        Engine.StatusChanged += () => ui.TryEnqueue(() => { if (Engine.Status.Mixer is { } s) Editor.FirstStatus(s); });
        Engine.Start();

        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        tray = new(() => ui.TryEnqueue(Open), () => ui.TryEnqueue(Quit), () => SaveNow());
        ThreadPool.RegisterWaitForSingleObject(Program.ShowRequest, (_, _) => ui.TryEnqueue(Open), null, -1, executeOnlyOnce: false);
        if (Option("tray") is null) Open();
    }

    void Open()
    {
        if (window is null)
        {
            window = new();
            window.AppWindow.Closing += (w, e) =>
            {
                e.Cancel = true;
                if (tray.Shown) w.Hide(); else Quit();      // hidden without an icon, nobody could get it back
            };
        }
        // buttons on the mixer may have been pressed since the window was last seen
        if (!window.AppWindow.IsVisible && Engine.Status.Mixer is { } s) Editor.SelectGroup(Editor.Selection, s);
        if (window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } p) p.Restore();
        window.AppWindow.Show();
        window.Activate();
        SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(window));
    }

    void Save()
    {
        saveSoon.Stop();
        FileProblem = store.Save(Editor.State);
        unsaved = FileProblem is not null;
        if (unsaved)
        {
            saveSoon.Interval = TimeSpan.FromSeconds(10);       // the file may be free by then
            saveSoon.Start();
        }
        window?.Sync();
    }

    /// <returns>False if changes could not be saved.</returns>
    bool SaveNow()
    {
        Editor.Commit();
        if (unsaved) Save();
        return !unsaved;
    }

    void Quit()
    {
        const uint YesNoWarning = 0x34;
        const int Yes = 6;
        if (!SaveNow() && tray.Ask($"{FileProblem}\n\nQuit and lose your last changes?", YesNoWarning) != Yes) return;
        saveSoon.Stop();
        tray.Dispose();
        window?.AppWindow.Hide();
        Engine.Dispose();
        Exit();
    }

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
}
