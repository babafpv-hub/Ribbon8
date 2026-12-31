namespace Sc8Lights.Core;

public readonly record struct Rgb(byte R, byte G, byte B);

/// <summary>What the SC8 reports about itself. Values are raw; 0 means off.</summary>
public sealed record Status(
    int LedMode, bool Muted, int PadLevel, int Voice, int Virtual71,
    int Monitor, int Phantom48V, int EqPreset, Rgb[] Colors);

/// <summary>SC8 messages. Same bytes as sc8tool/sc8.py.</summary>
public static class Protocol
{
    public const int LightCount = 12;
    const byte End = 0x16;

    // report id, header, length, command and its data, end mark
    static byte[] Frame(params ReadOnlySpan<byte> body) =>
        [0x00, 0xA5, 0x5A, 0xFE, (byte)body.Length, .. body, End];

    public static byte[] StatusQuery() => Frame();

    public static byte[] Colors(ReadOnlySpan<Rgb> lights)
    {
        if (lights.Length != LightCount)
            throw new ArgumentException($"need {LightCount} colours, got {lights.Length}");
        var body = new byte[2 + LightCount * 3];
        body[0] = 0x0B;
        body[1] = LightCount;
        for (int i = 0; i < LightCount; i++)
            (body[2 + i * 3], body[3 + i * 3], body[4 + i * 3]) = (lights[i].R, lights[i].G, lights[i].B);
        return Frame(body);
    }

    /// <summary>Null if this is not a full status reply.</summary>
    public static Status? ParseStatus(ReadOnlySpan<byte> raw)
    {
        int start = raw.IndexOf([(byte)0xA5, (byte)0x5A, (byte)0xFE]);
        if (start < 0) return null;
        var d = raw[start..];
        if (d.Length < 20 || d[3] < 100 || d.Length < 5 + d[3] || d[4 + d[3]] != End) return null;
        int count = d[17];
        if (count != LightCount) return null;
        var colors = new Rgb[count];
        for (int i = 0; i < count; i++)
            colors[i] = new(d[18 + i * 3], d[19 + i * 3], d[20 + i * 3]);
        return new(d[4], d[5] != 0, d[7], d[10], d[9], d[11], d[12], d[16], colors);
    }
}
