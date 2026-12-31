using System.Collections.Immutable;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sc8Lights.Core;

/// <summary>Keeps everything in one readable file, looks.json.</summary>
public sealed class LookStore(string folder)
{
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        RespectRequiredConstructorParameters = true,                // a missing number would quietly become 0
        AllowDuplicateProperties = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,      // keeps accented letters readable
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false), new ColorCode() },
    };

    /// <summary>Colours as #RRGGBB.</summary>
    sealed class ColorCode : JsonConverter<Rgb>
    {
        public override Rgb Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.String && reader.GetString() is ['#', .. { Length: 6 } hex]
                && uint.TryParse(hex, System.Globalization.NumberStyles.AllowHexSpecifier, null, out uint v)
                ? new((byte)(v >> 16), (byte)(v >> 8), (byte)v) : throw new JsonException();
        public override void Write(Utf8JsonWriter writer, Rgb c, JsonSerializerOptions options) =>
            writer.WriteStringValue($"#{c.R:X2}{c.G:X2}{c.B:X2}");
    }

    readonly string file = Path.Combine(folder, "looks.json");
    bool unread;        // there is a file we could not read: never write over it

    /// <summary>Always gives a usable state. Problem is a sentence for the user, or null.</summary>
    public (AppState State, string? Problem) Load()
    {
        string text;
        try
        {
            text = File.ReadAllText(file);      // not File.Exists: it also says no when access is denied
            unread = false;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return (BuiltIn.Start, null); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            unread = true;
            return (BuiltIn.Start, "Your saved looks couldn't be opened, so the app started with Rainbow. The file is kept.");
        }
        try
        {
            if (Usable(JsonSerializer.Deserialize<AppState>(text, Json)) is { } state) return (state, null);
        }
        catch (JsonException) { }
        unread = true;
        try { SetAside("damaged"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return (BuiltIn.Start, "The saved looks file was damaged, so the app started with Rainbow. The old file is kept next to it.");
    }

    /// <summary>Null if saved, otherwise a sentence for the user.</summary>
    public string? Save(AppState state)
    {
        try
        {
            Directory.CreateDirectory(folder);
            if (unread) SetAside("unread");
            var temporary = file + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(state, Json));
            File.Move(temporary, file, overwrite: true);    // never leaves a half-written file
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "Your changes couldn't be saved to disk. They work until you quit.";
        }
    }

    void SetAside(string why)
    {
        try { File.Move(file, Path.Combine(folder, $"looks.{why}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json")); }
        catch (FileNotFoundException) { }       // already gone
        unread = false;
    }

    // null = damaged
    static AppState? Usable(AppState? s)
    {
        if (s is null || s.Saved.IsDefault || s.StatusHidden is null || Usable(s.Current) is not { } current) return null;
        var saved = ImmutableArray.CreateBuilder<Look>();
        foreach (var look in s.Saved)
        {
            if (Usable(look) is not { } l) return null;
            string name = Editor.Clean(l.Name), unique = name.Length == 0 ? "Look" : name;
            for (int n = 2; Editor.IsReserved(unique) || saved.Any(o => o.Name.Equals(unique, StringComparison.OrdinalIgnoreCase)); n++)
                unique = $"{(name.Length == 0 ? "Look" : Editor.Clean(name, 34))} {n}";     // stays within the 40 letters
            saved.Add(l with { Name = unique });
        }
        ImmutableHashSet<int> keeps = [.. s.MuteKeeps.Where(i => i is >= 0 and < Protocol.LightCount)];
        return s with
        {
            Current = current, Saved = saved.ToImmutable(), StatusHidden = [.. s.StatusHidden.Where(Lights.IsButton)],
            MuteBar = AppState.MuteLevel(s.MuteBar), MuteButtons = AppState.MuteLevel(s.MuteButtons),
            MuteKeeps = keeps.Count < Protocol.LightCount ? keeps : [],
        };
    }

    static Look? Usable(Look? l) =>
        l?.Name is null || l.On.IsDefault || l.On.Length != Protocol.LightCount || l.On.Any(x => x is null)
            || l.Off is null || l.Off.Values.Any(x => x is null) ? null
        : l with
        {
            On = [.. l.On.Select(x => x.InRange())],
            Off = l.Off.Where(p => Lights.IsButton(p.Key)).ToImmutableDictionary(p => p.Key, p => p.Value.InRange()),
            AllLights = Effects.Fraction(l.AllLights),
        };
}
