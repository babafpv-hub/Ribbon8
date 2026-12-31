using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Sc8Lights;

static class Program
{
    // trying the app with a pretend mixer must not disturb the real one
    static readonly string Name = @"Local\SC8Lights" + (Environment.GetCommandLineArgs().Any(a => a.StartsWith("--no-device")) ? ".Try" : "");

    /// <summary>Set by a second copy to ask the first one to show its window.</summary>
    public static readonly EventWaitHandle ShowRequest = new(false, EventResetMode.AutoReset, Name + ".Show");

    [STAThread]
    static void Main(string[] args)
    {
        _ = ShowRequest;        // must exist before the mutex, or a second copy could signal it and take it away again
        using var only = new Mutex(false, Name + ".Running");
        if (!Take(only, 0))
        {
            if (args.Contains("--tray")) return;
            AllowSetForegroundWindow(-1);
            ShowRequest.Set();
            if (!Take(only, 3000)) return;      // still there, so it has shown itself; if it was just quitting, take over
        }
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(start =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App();
        });
    }

    static bool Take(Mutex m, int wait)
    {
        try { return m.WaitOne(wait); }
        catch (AbandonedMutexException) { return true; }    // the other copy crashed
    }

    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
}
