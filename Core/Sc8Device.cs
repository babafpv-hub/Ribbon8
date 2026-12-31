using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Sc8Lights.Core;

/// <summary>USB connection to the SC8. Use from one thread; throws IOException when unplugged.</summary>
public sealed class Sc8Device : ILightDevice
{
    const string Id = "vid_3142&pid_0c88";
    const ushort VendorUsagePage = 0xFF00;
    const int InputReportSize = 257;    // report id + 256; Windows accepts nothing shorter

    readonly SafeFileHandle handle;
    public int OutputReportSize { get; }

    Sc8Device(SafeFileHandle handle, int outputReportSize) =>
        (this.handle, OutputReportSize) = (handle, outputReportSize);

    /// <summary>Null if no SC8 is plugged in.</summary>
    public static Sc8Device? Open()
    {
        foreach (var path in HidPaths().Where(p => p.Contains(Id, StringComparison.OrdinalIgnoreCase)))
        {
            const uint readWrite = 0xC0000000, shareReadWrite = 3, openExisting = 3;
            var h = CreateFileW(path, readWrite, shareReadWrite, 0, openExisting, 0, 0);
            if (!h.IsInvalid && HidD_GetPreparsedData(h, out var data))
            {
                var caps = new ushort[32];      // HIDP_CAPS: usage, usage page, input, output, ...
                HidP_GetCaps(data, caps);
                HidD_FreePreparsedData(data);
                if (caps[1] == VendorUsagePage) return new(h, caps[3]);
            }
            h.Dispose();
        }
        return null;
    }

    public void SetColors(ReadOnlySpan<Rgb> lights) => Send(Protocol.Colors(lights));

    /// <summary>Takes about 55 ms. Null if the SC8 gave no usable answer.</summary>
    public Status? ReadStatus()
    {
        Send(Protocol.StatusQuery());
        Thread.Sleep(50);       // the SC8 needs this long to prepare its answer
        var buffer = new byte[InputReportSize];
        return HidD_GetInputReport(handle, buffer, buffer.Length) ? Protocol.ParseStatus(buffer) : null;
    }

    void Send(byte[] message)
    {
        var report = new byte[Math.Max(OutputReportSize, message.Length)];
        message.CopyTo(report, 0);
        if (!WriteFile(handle, report, report.Length, out _, 0))
            throw new IOException("SC8 write failed", new Win32Exception());
    }

    public void Dispose() => handle.Dispose();

    static string[] HidPaths()
    {
        HidD_GetHidGuid(out var guid);
        if (CM_Get_Device_Interface_List_SizeW(out int size, ref guid, null, 0) != 0) return [];
        var list = new char[size];
        return CM_Get_Device_Interface_ListW(ref guid, null, list, size, 0) == 0
            ? new string(list).Split('\0', StringSplitOptions.RemoveEmptyEntries) : [];
    }

    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out nint data);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_FreePreparsedData(nint data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(nint data, [Out] ushort[] caps);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetInputReport(SafeFileHandle h, [Out] byte[] buffer, int size);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_List_SizeW(out int size, ref Guid guid, string? id, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_ListW(ref Guid guid, string? id, [Out] char[] list, int size, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFileW(string path, uint access, uint share, nint security, uint mode, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool WriteFile(SafeFileHandle h, byte[] data, int size, out int written, nint overlapped);
}
