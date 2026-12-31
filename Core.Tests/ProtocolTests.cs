namespace Sc8Lights.Core.Tests;

public class ProtocolTests
{
    [Fact] // same bytes as sc8.rgb_frame, compared 2026-12-30
    public void Bytes_match_sc8py()
    {
        var test = Enumerable.Range(0, 12).Select(i => new Rgb((byte)(i * 20), (byte)(240 - i * 20), (byte)(i * 7 + 3))).ToArray();
        Assert.Equal("00a55afe260b0c00f00314dc0a28c8113cb41850a01f648c2678782d8c6434a0503bb43c42c82849dc145016",
            Convert.ToHexStringLower(Protocol.Colors(test)));
        Assert.Equal("00a55afe0016", Convert.ToHexStringLower(Protocol.StatusQuery()));
    }

    [Fact] // a reply captured from the user's SC8, 2026-12-31
    public void Real_status_reply_parses()
    {
        var s = Protocol.ParseStatus(Convert.FromHexString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "status.hex"))));
        Assert.NotNull(s);
        Assert.Equal((16, false, 0, 12), (s.LedMode, s.Muted, s.PadLevel, s.Colors.Length));
        Assert.Equal(new Rgb(0xFF, 0x60, 0), s.Colors[8]);  // pad A
        Assert.Equal(new Rgb(0, 0, 0xFF), s.Colors[6]);     // pad C
    }

    [Fact]
    public void Short_or_foreign_replies_are_ignored()
    {
        Assert.Null(Protocol.ParseStatus([]));
        Assert.Null(Protocol.ParseStatus(new byte[257]));
        Assert.Null(Protocol.ParseStatus([0, 0xA5, 0x5A, 0xFE, 150, 1]));
    }

    static byte[] Real => Convert.FromHexString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "status.hex")));
    const int Header = 1;

    [Theory] // places from parse_status in sc8.py
    [InlineData(5, "Muted"), InlineData(7, "PadLevel"), InlineData(9, "Virtual71"), InlineData(10, "Voice")]
    [InlineData(11, "Monitor"), InlineData(12, "Phantom48V"), InlineData(16, "EqPreset")]
    public void Each_value_is_read_from_its_own_place(int at, string name)
    {
        var raw = Real;
        raw[Header + at] = 1;
        var s = Protocol.ParseStatus(raw)!;
        var on = new Dictionary<string, bool>
        {
            ["Muted"] = s.Muted, ["PadLevel"] = s.PadLevel == 1, ["Virtual71"] = s.Virtual71 == 1, ["Voice"] = s.Voice == 1,
            ["Monitor"] = s.Monitor == 1, ["Phantom48V"] = s.Phantom48V == 1, ["EqPreset"] = s.EqPreset == 1,
        };
        Assert.Equal([name], on.Where(p => p.Value).Select(p => p.Key));
    }

    [Fact]
    public void Broken_replies_are_ignored()
    {
        var empty = new byte[257];
        (empty[1], empty[2], empty[3], empty[4]) = (0xA5, 0x5A, 0xFE, 150);
        Assert.Null(Protocol.ParseStatus(empty));
        var fewer = Real;
        fewer[Header + 17] = 11;
        Assert.Null(Protocol.ParseStatus(fewer));
        var noEnd = Real;
        noEnd[Header + 4 + noEnd[Header + 3]] = 0;
        Assert.Null(Protocol.ParseStatus(noEnd));
    }
}
