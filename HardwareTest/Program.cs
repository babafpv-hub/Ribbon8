// Step one of the design: can C# drive the real SC8?
//   HardwareTest frames         print messages as hex, to compare with sc8.py (no SC8 needed)
//   HardwareTest auto           set, read back, measure timing, watch the fallback
//   HardwareTest engine SECONDS drive it with the real light engine (Rainbow) and measure
//   HardwareTest hold SECONDS   bar = blue, green, orange; all red while the mic is muted
using System.Diagnostics;
using Sc8Lights.Core;

var test = Enumerable.Range(0, 12).Select(i => new Rgb((byte)(i * 20), (byte)(240 - i * 20), (byte)(i * 7 + 3))).ToArray();
if (args is ["frames"])
{
    Console.WriteLine(Convert.ToHexStringLower(Protocol.Colors(test)));
    Console.WriteLine(Convert.ToHexStringLower(Protocol.StatusQuery()));
    return 0;
}

if (args is ["engine", var length])
{
    var probe = new Probe();
    using (var engine = new LightEngine(() => Sc8Device.Open() is { } d ? probe.Wrap(d) : null, BuiltIn.Start))
    {
        engine.Start();
        Thread.Sleep(TimeSpan.FromSeconds(double.Parse(length)));
        Console.WriteLine($"{engine.Status with { Mixer = null }}");
    }
    Console.WriteLine($"frames {probe.Frames} in {probe.Seconds:F1} s = {probe.Fps:F2} per second, worst gap {probe.WorstGap:F0} ms");
    Console.WriteLine($"status reads {probe.Reads}, no answer {probe.Missing}, colours different {probe.Wrong}, not in custom mode {probe.Fallback}, connections {probe.Opens}");
    return probe.Fps >= 14.5 && probe.WorstGap <= 150 && probe.Wrong + probe.Missing == 0 ? 0 : 1;
}

using var sc8 = Sc8Device.Open();
if (sc8 is null) { Console.WriteLine("FAIL no SC8 found"); return 1; }
Console.WriteLine($"opened, output report {sc8.OutputReportSize} bytes");
var clock = Stopwatch.StartNew();
var frame = TimeSpan.FromSeconds(1 / 15.0);

if (args is ["auto"])
{
    Console.WriteLine($"before: {Show(sc8.ReadStatus())}");
    int reads = 0, missing = 0, wrong = 0, n = 0;
    double worstGap = 0, last = 0, writeMax = 0, statusMax = 0;
    while (clock.Elapsed.TotalSeconds < 10)
    {
        var due = clock.Elapsed + frame;
        double t0 = clock.Elapsed.TotalMilliseconds;
        sc8.SetColors(test);
        double t1 = clock.Elapsed.TotalMilliseconds;
        writeMax = Math.Max(writeMax, t1 - t0);
        if (n > 0) worstGap = Math.Max(worstGap, t0 - last);
        last = t0;
        if (n++ % 3 == 0)
        {
            var s = sc8.ReadStatus();
            statusMax = Math.Max(statusMax, clock.Elapsed.TotalMilliseconds - t1);
            reads++;
            if (s is null) missing++;
            else if (!s.Colors.SequenceEqual(test)) wrong++;
        }
        var left = due - clock.Elapsed;
        if (left > TimeSpan.Zero) Thread.Sleep(left);
    }
    Console.WriteLine($"frames {n} in 10 s, worst gap {worstGap:F0} ms, slowest write {writeMax:F1} ms, slowest status {statusMax:F0} ms");
    Console.WriteLine($"status reads {reads}, no answer {missing}, colours different {wrong}");
    Console.WriteLine($"during: {Show(sc8.ReadStatus())}");
    clock.Restart();
    while (clock.Elapsed.TotalSeconds < 4)
        if (sc8.ReadStatus() is { LedMode: not 16 } s) { Console.WriteLine($"fell back after {clock.Elapsed.TotalSeconds:F1} s: mode {s.LedMode}"); break; }
    return missing + wrong == 0 ? 0 : 1;
}

if (args is ["hold", var seconds])
{
    var look = new Rgb[12];
    (look[0], look[1], look[2]) = (new(0, 0, 255), new(0, 255, 0), new(255, 90, 0));
    var red = Enumerable.Repeat(new Rgb(255, 0, 0), 12).ToArray();
    bool? muted = null;
    while (clock.Elapsed.TotalSeconds < double.Parse(seconds))
    {
        var due = clock.Elapsed + frame * 3;
        sc8.SetColors(muted == true ? red : look);
        if (sc8.ReadStatus() is { } s && s.Muted != muted)
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} mic {((muted = s.Muted) == true ? "MUTED" : "live")}");
        var left = due - clock.Elapsed;
        if (left > TimeSpan.Zero) Thread.Sleep(left);
    }
    return 0;
}
Console.WriteLine("use: frames | auto | engine SECONDS | hold SECONDS");
return 2;

static string Show(Status? s) => s is null ? "no answer"
    : $"mode {s.LedMode}, muted {s.Muted}, pad {s.PadLevel}, voice {s.Voice}, 7.1 {s.Virtual71}, monitor {s.Monitor}, 48V {s.Phantom48V}, EQ {s.EqPreset}, lights {s.Colors.Length}";

/// <summary>Sits between the engine and the SC8 and counts.</summary>
sealed class Probe : ILightDevice
{
    readonly Stopwatch clock = new();
    ILightDevice device = null!;
    Rgb[]? last;
    double lastAt;
    public int Frames, Reads, Missing, Wrong, Fallback, Opens;
    public double WorstGap, Seconds;
    public double Fps => (Frames - 1) / Seconds;

    public Probe Wrap(ILightDevice d) { device = d; Opens++; return this; }

    public void SetColors(ReadOnlySpan<Rgb> lights)
    {
        if (Frames++ == 0) clock.Start();
        Seconds = clock.Elapsed.TotalSeconds;
        WorstGap = Math.Max(WorstGap, (Seconds - lastAt) * 1000);
        lastAt = Seconds;
        device.SetColors(lights);
        last = lights.ToArray();
    }

    public Status? ReadStatus()
    {
        var s = device.ReadStatus();
        if (last is null) return s;     // before our first frame it shows whatever was there
        Reads++;
        if (s is null) Missing++;
        else
        {
            if (!s.Colors.SequenceEqual(last)) Wrong++;
            if (s.LedMode != 16) Fallback++;
        }
        return s;
    }

    public void Dispose() => device.Dispose();
}
