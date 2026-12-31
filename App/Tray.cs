using System.ComponentModel;
using System.Runtime.InteropServices;
using Sc8Lights.Core;

namespace Sc8Lights;

/// <summary>Icon next to the clock. Lives on its own hidden window, so it works before the main window exists.</summary>
sealed class Tray : IDisposable
{
    const int Callback = 0x8001, EndSession = 0x16, ContextMenu = 0x7B, Timer = 0x113, Select = 0x400, KeySelect = 0x401;

    readonly Action open, quit, save;
    readonly WndProc proc;      // kept, or the collector would take it while Windows still calls it
    readonly nint window, icon;
    readonly uint taskbarCreated = RegisterWindowMessageW("TaskbarCreated");

    /// <param name="save">Called when Windows shuts down or signs out.</param>
    public Tray(Action open, Action quit, Action save)
    {
        (this.open, this.quit, this.save, proc) = (open, quit, save, Handle);
        nint module = GetModuleHandleW(null);
        var c = new WindowClass { Proc = Marshal.GetFunctionPointerForDelegate(proc), Instance = module, Name = "SC8Lights.Tray" };
        if (RegisterClassW(ref c) == 0) throw new Win32Exception();
        window = CreateWindowExW(0, c.Name, "", 0, 0, 0, 0, 0, 0, 0, module, 0);    // top level: message-only windows miss TaskbarCreated
        if (window == 0) throw new Win32Exception();
        icon = LoadImageW(0, Path.Combine(AppContext.BaseDirectory, "app.ico"), 1, GetSystemMetrics(49), GetSystemMetrics(50), 0x10);
        Add();
    }

    /// <summary>False if Windows has not taken the icon yet; it is tried again every 2 seconds.</summary>
    public bool Shown { get; private set; }

    void Add()
    {
        var d = Data();
        Shown = Shell_NotifyIconW(0, ref d) || Shell_NotifyIconW(1, ref d);     // the second: it was already there
        if (Shown) KillTimer(window, 1); else SetTimer(window, 1, 2000, 0);
        d.Version = 4;
        Shell_NotifyIconW(4, ref d);
    }

    NotifyIconData Data() => new()
    {
        Size = Marshal.SizeOf<NotifyIconData>(), Window = window, Id = 1, Flags = 1 | 2 | 4 | 0x80, Message = Callback, Icon = icon,
        Tip = "Ribbon8", Info = "", InfoTitle = "",
    };

    nint Handle(nint w, uint message, nint wp, nint lp)
    {
        if (message == taskbarCreated || message == Timer) Add();
        else if (message == EndSession && wp != 0) save();
        else if (message == Callback)
        {
            switch ((int)lp & 0xFFFF)
            {
                case Select or KeySelect: open(); break;
                case ContextMenu: Menu((short)(wp & 0xFFFF), (short)((wp >> 16) & 0xFFFF)); break;
            }
        }
        else return DefWindowProcW(w, message, wp, lp);
        return 0;
    }

    void Menu(int x, int y)
    {
        var state = App.Editor.State;
        var actions = new List<Action>();
        nint menu = CreatePopupMenu();
        void Item(string text, Action act, bool ticked = false)
        {
            actions.Add(act);
            AppendMenuW(menu, ticked ? 8u : 0, actions.Count, text.Replace("&", "&&"));
        }
        void Line() => AppendMenuW(menu, 0x800, 0, null);

        Item("Open Ribbon8", open);
        Line();
        foreach (var look in BuiltIn.Looks.Concat(state.Saved)) Item(look.Name, () => App.Editor.Apply(look), look.SameAs(state.Current));
        Line();
        Item("Pads flash white when pressed", () => App.Editor.SetPadsFlash(!state.PadsFlashWhite), state.PadsFlashWhite);
        bool startup = Startup.Enabled;
        Item("Start with Windows", () => { if (!Startup.Set(!startup)) Ask("Windows did not allow this change.", 0x30); }, startup);
        Line();
        Item("Quit", quit);

        SetForegroundWindow(window);        // or the menu stays open when clicking elsewhere
        int chosen = TrackPopupMenu(menu, 0x100 | 0x80 | 0x20, x, y, 0, window, 0);
        DestroyMenu(menu);
        if (chosen > 0) actions[chosen - 1]();
    }

    /// <param name="kind">Buttons and icon, as in MessageBox.</param>
    public int Ask(string text, uint kind) => MessageBoxW(window, text, "Ribbon8", kind | 0x10000);

    public void Dispose()
    {
        var d = Data();
        Shell_NotifyIconW(2, ref d);
        DestroyWindow(window);
        DestroyIcon(icon);
    }

    delegate nint WndProc(nint window, uint message, nint wp, nint lp);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WindowClass
    {
        public uint Style; public nint Proc; public int ClassExtra, WindowExtra; public nint Instance, Icon, Cursor, Background;
        public string? Menu; public string Name;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NotifyIconData
    {
        public int Size; public nint Window; public int Id, Flags, Message; public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public int State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public int Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public int InfoFlags; public Guid Guid; public nint BalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(int action, ref NotifyIconData data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint GetModuleHandleW(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClassW(ref WindowClass c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateWindowExW(int ex, string name, string title, int style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint DefWindowProcW(nint window, uint message, nint wp, nint lp);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint LoadImageW(nint instance, string name, uint type, int w, int h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenuW(nint menu, uint flags, nint id, string? text);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(nint window, string text, string title, uint kind);
    [DllImport("user32.dll")] static extern nint SetTimer(nint window, nint id, uint milliseconds, nint callback);
    [DllImport("user32.dll")] static extern bool KillTimer(nint window, nint id);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern nint CreatePopupMenu();
    [DllImport("user32.dll")] static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")] static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint rect);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] static extern bool DestroyIcon(nint icon);
}
