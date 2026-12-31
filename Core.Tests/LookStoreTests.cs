namespace Sc8Lights.Core.Tests;

public sealed class LookStoreTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), "sc8lights-test-" + Guid.NewGuid().ToString("N"));
    string FilePath => Path.Combine(folder, "looks.json");
    LookStore Store => new(folder);
    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    static AppState Full()
    {
        var e = new Editor(BuiltIn.Start, () => 0);
        e.Select(4, false, null);
        e.SetSide(false);
        e.Set(l => l with { Hue = 12.5, Effect = Effect.Stars, Colors = [new(255, 0, 128), new(1, 2, 3)], OutOfSync = true }, "x");
        e.SetAllLights(.4);
        e.Save("Masa ışığı", false);
        e.Apply(BuiltIn.Calm);
        e.SetPadsFlash(false);
        e.SetStatusHidden(9, true);
        return e.State;
    }

    static void Same(AppState want, AppState got)
    {
        Assert.True(want.Current.SameAs(got.Current));
        Assert.Equal(want.Saved.Length, got.Saved.Length);
        foreach (var (a, b) in want.Saved.Zip(got.Saved)) { Assert.Equal(a.Name, b.Name); Assert.True(a.SameAs(b)); }
        Assert.Equal(want.PadsFlashWhite, got.PadsFlashWhite);
        Assert.Equal(want.StatusHidden.Order(), got.StatusHidden.Order());
    }

    [Fact]
    public void Everything_survives_save_and_load()
    {
        Assert.Null(Store.Save(Full()));
        var (state, problem) = Store.Load();
        Assert.Null(problem);
        Same(Full(), state);
        Assert.Contains("\"Stars\"", File.ReadAllText(FilePath));       // readable, words not numbers
        Assert.Null(Store.Save(BuiltIn.Start));                         // over an existing file
        Same(BuiltIn.Start, Store.Load().State);
        Assert.Equal([FilePath], Directory.GetFiles(folder));
    }

    [Fact] // files from before there were own colours
    public void Older_files_without_colours_still_open()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(Edited(t => t + " "))!;
        foreach (var l in node["Current"]!["On"]!.AsArray()) { l!.AsObject().Remove("Colors"); l.AsObject().Remove("OutOfSync"); }
        File.WriteAllText(FilePath, node.ToJsonString());
        var (state, problem) = Store.Load();
        Assert.Null(problem);
        Same(BuiltIn.Start, state);
    }

    [Fact]
    public void Colours_are_saved_as_readable_codes_and_bad_ones_count_as_damaged()
    {
        var e = new Editor(BuiltIn.Start, () => 0);
        e.Set(l => l with { Colors = [new(255, 0, 128)] }, "x");
        Store.Save(e.State);
        var text = File.ReadAllText(FilePath);
        Assert.Contains("\"#FF0080\"", text);
        Damaged(text.Replace("#FF0080", "pink"));
    }

    [Fact]
    public void Missing_file_starts_with_rainbow_and_no_problem()
    {
        var (state, problem) = Store.Load();
        Assert.Null(problem);
        Same(BuiltIn.Start, state);
    }

    void Damaged(string text)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(FilePath, text);
        var (state, problem) = Store.Load();
        Assert.NotNull(problem);
        Same(BuiltIn.Start, state);
        Assert.Equal(text, File.ReadAllText(Assert.Single(Directory.GetFiles(folder, "looks.damaged-*.json"))));
        Assert.False(File.Exists(FilePath));
    }

    [Theory]
    [InlineData(""), InlineData("not json"), InlineData("null"), InlineData("{}"), InlineData("[1]"), InlineData("{\"Current\":{\"Name\":\"x\"}}")]
    public void Damaged_file_is_kept_aside_and_app_starts(string text) => Damaged(text);

    string Edited(Func<string, string> change)
    {
        Store.Save(BuiltIn.Start);
        var text = File.ReadAllText(FilePath);
        var next = change(text);
        Assert.NotEqual(text, next);
        return next;
    }

    [Fact]
    public void Eleven_lights_counts_as_damaged()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(Edited(t => t + " "))!;
        node["Current"]!["On"]!.AsArray().RemoveAt(0);
        Damaged(node.ToJsonString());
    }

    [Fact]
    public void Unknown_effect_or_missing_light_counts_as_damaged()
    {
        var text = Edited(t => t.Replace("\"Flow\"", "\"Disco\""));
        Damaged(text);
    }

    [Fact]
    public void Null_light_counts_as_damaged()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(Edited(t => t + " "))!;
        node["Current"]!["On"]!.AsArray()[2] = null;
        Damaged(node.ToJsonString());
    }

    [Fact]
    public void Mute_brightness_is_kept_and_older_files_have_full_red()
    {
        Assert.Null(Store.Save(BuiltIn.Start with { MuteBar = .4, MuteButtons = .2 }));
        var (state, problem) = Store.Load();
        Assert.Null(problem);
        Assert.Equal((.4, .2), (state.MuteBar, state.MuteButtons));

        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(FilePath))!.AsObject();
        (node["MuteBar"], node["MuteButtons"]) = (-3, 7);
        File.WriteAllText(FilePath, node.ToJsonString());
        (state, problem) = Store.Load();
        Assert.Null(problem);
        Assert.Equal((AppState.LeastMute, 1.0), (state.MuteBar, state.MuteButtons));

        node.Remove("MuteBar");
        node.Remove("MuteButtons");
        File.WriteAllText(FilePath, node.ToJsonString());
        (state, problem) = Store.Load();
        Assert.Null(problem);
        Assert.Equal((1.0, 1.0), (state.MuteBar, state.MuteButtons));
    }

    [Fact]
    public void Lights_left_out_of_mute_are_kept_but_never_all()
    {
        AppState Reload(string? keeps)
        {
            Assert.Null(Store.Save(BuiltIn.Start with { MuteKeeps = [3, 7] }));
            var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(FilePath))!.AsObject();
            if (keeps == "missing") node.Remove("MuteKeeps");
            else if (keeps is not null) node["MuteKeeps"] = System.Text.Json.Nodes.JsonNode.Parse(keeps);
            File.WriteAllText(FilePath, node.ToJsonString());
            var (state, problem) = Store.Load();
            Assert.Null(problem);
            return state;
        }
        Assert.Equal([3, 7], Reload(null).MuteKeeps.Order());
        Assert.Empty(Reload("missing").MuteKeeps);
        Assert.Empty(Reload("null").MuteKeeps);
        Assert.Equal([4], Reload("[4,-1,99]").MuteKeeps);
        Assert.Empty(Reload("[0,1,2,3,4,5,6,7,8,9,10,11]").MuteKeeps);
    }

    [Fact]
    public void Out_of_range_numbers_are_clamped()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(Edited(t => t + " "))!;
        var light = node["Current"]!["On"]![0]!;
        (light["Hue"], light["Strength"], light["Brightness"], light["Period"]) = (-10, 7, -1, 0);
        node["Current"]!["AllLights"] = 5;
        node["Current"]!["Off"] = System.Text.Json.Nodes.JsonNode.Parse("""{"0":{"Effect":"Solid","Hue":1,"Strength":1,"Brightness":1,"Period":1}}""");
        node["StatusHidden"] = new System.Text.Json.Nodes.JsonArray(4, 0, 99);
        File.WriteAllText(FilePath, node.ToJsonString());
        var (state, problem) = Store.Load();
        Assert.Null(problem);
        Assert.Equal(new LightLook(Effect.Flow, 350, 1, 0, 1), state.Current.On[0]);
        Assert.Equal(1, state.Current.AllLights);
        Assert.Empty(state.Current.Off);            // light 0 is not a button
        Assert.Equal([4], state.StatusHidden);
    }

    [Fact]
    public void Unwritable_folder_reports_a_problem_and_does_not_throw()
    {
        Directory.CreateDirectory(folder);
        var blocked = Path.Combine(folder, "file");
        File.WriteAllText(blocked, "");
        Assert.NotNull(new LookStore(blocked).Save(BuiltIn.Start));
        Same(BuiltIn.Start, new LookStore(blocked).Load().State);
    }

    [Fact] // e.g. a backup program has it open: nothing is lost
    public void Locked_file_is_not_treated_as_damaged()
    {
        Store.Save(Full());
        using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.NotNull(Store.Load().Problem);
        Same(Full(), Store.Load().State);
    }

    [Fact] // saving later must not wipe the looks that couldn't be read
    public void Locked_file_is_kept_when_the_app_saves_later()
    {
        Store.Save(Full());
        var before = File.ReadAllText(FilePath);
        var store = Store;
        using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.NotNull(store.Load().Problem);
            Assert.NotNull(store.Save(BuiltIn.Start));      // still locked: refuses
        }
        Assert.Null(store.Save(BuiltIn.Start));
        Assert.Equal(before, File.ReadAllText(Assert.Single(Directory.GetFiles(folder, "looks.unread-*.json"))));
        Assert.Null(store.Save(BuiltIn.Start));             // only once
        Assert.Equal(2, Directory.GetFiles(folder).Length);
    }

    [Fact]
    public void Saved_names_are_made_usable()
    {
        Store.Save(Full());
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(FilePath))!;
        var saved = node["Saved"]!.AsArray();
        foreach (var name in new[] { "Masa ışığı", " ", "Rainbow" })
        {
            var copy = saved[0]!.DeepClone();
            copy["Name"] = name;
            saved.Add(copy);
        }
        File.WriteAllText(FilePath, node.ToJsonString());
        var names = Store.Load().State.Saved.Select(l => l.Name).ToArray();
        Assert.Equal(4, names.Length);
        Assert.Equal(4, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.DoesNotContain("Rainbow", names);
        Assert.All(names, n => Assert.False(string.IsNullOrWhiteSpace(n)));
    }

    [Fact] // otherwise a missing AllLights would mean 0: everything dark
    public void Missing_settings_count_as_damaged()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(Edited(t => t + " "))!;
        node["Current"]!.AsObject().Remove("AllLights");
        Damaged(node.ToJsonString());
    }

    [Fact]
    public void Empty_light_counts_as_damaged()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(Edited(t => t + " "))!;
        node["Current"]!["On"]![3] = new System.Text.Json.Nodes.JsonObject();
        Damaged(node.ToJsonString());
    }

    [Fact] // the second one would silently replace the user's looks
    public void Same_setting_twice_counts_as_damaged()
    {
        Store.Save(Full());
        Damaged(File.ReadAllText(FilePath).TrimEnd().TrimEnd('}') + ", \"Saved\": [] }");
    }

    [Fact]
    public void Repaired_long_names_still_point_at_their_own_look()
    {
        var e = new Editor(BuiltIn.Start, () => 0);
        e.Save(new string('A', 40), false);
        Store.Save(e.State);
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(FilePath))!;
        node["Saved"]!.AsArray().Add(node["Saved"]![0]!.DeepClone());
        File.WriteAllText(FilePath, node.ToJsonString());

        var after = new Editor(Store.Load().State, () => 0);
        after.Apply(BuiltIn.Night);
        Assert.Equal(SaveResult.Saved, after.Save(after.State.Saved[1].Name, overwrite: true));
        Assert.True(after.State.Saved[0].SameAs(BuiltIn.Rainbow));
        Assert.True(after.State.Saved[1].SameAs(BuiltIn.Night));
    }

    [Fact]
    public void Good_load_after_a_locked_one_needs_no_copy()
    {
        Store.Save(Full());
        var store = Store;
        using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.None)) store.Load();
        Same(Full(), store.Load().State);
        Assert.Null(store.Save(BuiltIn.Start));
        Assert.Equal([FilePath], Directory.GetFiles(folder));
    }

    [Fact] // Windows then says "no such file", which must not be believed
    public void Looks_are_kept_when_access_was_denied_at_start()
    {
        Store.Save(Full());
        var before = File.ReadAllText(FilePath);
        var store = Store;
        var info = new DirectoryInfo(folder);
        var me = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
        var deny = new System.Security.AccessControl.FileSystemAccessRule(me, System.Security.AccessControl.FileSystemRights.ReadAndExecute,
            System.Security.AccessControl.InheritanceFlags.ObjectInherit, 0, System.Security.AccessControl.AccessControlType.Deny);
        var acl = info.GetAccessControl();
        acl.AddAccessRule(deny);
        info.SetAccessControl(acl);
        try { Assert.NotNull(store.Load().Problem); }
        finally
        {
            acl.RemoveAccessRule(deny);
            info.SetAccessControl(acl);
        }
        Assert.Null(store.Save(BuiltIn.Start));
        Assert.Equal(before, File.ReadAllText(Assert.Single(Directory.GetFiles(folder, "looks.unread-*.json"))));
    }
}
