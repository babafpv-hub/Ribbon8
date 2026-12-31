using System.Security;
using Microsoft.Win32;

namespace Sc8Lights;

/// <summary>Start with Windows, for this user only.</summary>
static class Startup
{
    const string Name = "Ribbon8";
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";    // Task Manager's on/off
    static string Command => $"\"{Environment.ProcessPath}\" --tray";

    public static bool Enabled
    {
        get
        {
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(Run);
                using var approved = Registry.CurrentUser.OpenSubKey(Approved);
                bool off = approved?.GetValue(Name) is byte[] { Length: > 0 } b && (b[0] & 1) == 1;
                return !off && run?.GetValue(Name) as string == Command;    // an old path counts as off, so turning it on repairs it
            }
            catch (Exception e) when (Refused(e)) { return false; }
        }
    }

    /// <returns>False if Windows or a policy does not allow it.</returns>
    public static bool Set(bool on)
    {
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(Run);
            if (on) run.SetValue(Name, Command); else run.DeleteValue(Name, false);
            using var approved = Registry.CurrentUser.OpenSubKey(Approved, writable: true);
            approved?.DeleteValue(Name, false);
            return true;
        }
        catch (Exception e) when (Refused(e)) { return false; }
    }

    static bool Refused(Exception e) => e is UnauthorizedAccessException or SecurityException or IOException;
}
