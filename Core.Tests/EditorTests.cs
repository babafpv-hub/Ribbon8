namespace Sc8Lights.Core.Tests;

public class EditorTests
{
    static readonly Status AllOff = new(16, false, 0, 0, 0, 0, 0, 0, new Rgb[12]);
    static readonly Status VoiceOn = AllOff with { Voice = 1 };
    double now = 100;
    readonly Editor e;
    public EditorTests() => e = new(BuiltIn.Start, () => now);

    void Brightness(double b) => e.Set(l => l with { Brightness = b }, "brightness");

    [Fact]
    public void Starts_with_voice_changer() => Assert.Equal([4], e.Selection);

    [Fact]
    public void Setting_with_many_selected_changes_only_that_setting()
    {
        e.SelectGroup([0, 1, 5], null);
        Brightness(.3);
        for (int i = 0; i < 12; i++)
            Assert.Equal(BuiltIn.Rainbow.On[i] with { Brightness = i is 0 or 1 or 5 ? .3 : 1 }, e.State.Current.On[i]);
    }

    [Fact]
    public void Ctrl_click_removes_but_never_the_last_one()
    {
        e.Select(5, false, null);
        e.Select(6, true, null);
        Assert.Equal([5, 6], e.Selection.Order());
        e.Select(5, true, null);
        e.Select(6, true, null);
        Assert.Equal([6], e.Selection);
        e.SelectGroup([], null);
        Assert.Equal([6], e.Selection);
    }

    [Fact]
    public void Button_opens_on_its_current_side()
    {
        e.Select(4, false, AllOff);
        Assert.False(e.EditingOn(4));
        Assert.Equal(.06, e.Shown.Brightness, 9);
        e.Select(4, false, VoiceOn);
        Assert.True(e.EditingOn(4));
    }

    [Fact] // the mixer's button is pressed during a drag: the drag stays on the look it started on
    public void Side_does_not_change_when_mixer_button_is_pressed_mid_edit()
    {
        e.Select(4, false, VoiceOn);
        Brightness(.5);
        Assert.False(Composer.IsOn(AllOff, 4));     // now off on the mixer; the editor is not told
        Brightness(.4);
        Assert.Equal(.4, e.State.Current.On[4].Brightness);
        Assert.Empty(e.State.Current.Off);
    }

    [Fact]
    public void Editing_off_look_leaves_on_look_alone()
    {
        e.Select(4, false, VoiceOn);
        e.SetSide(false);
        e.Set(l => l with { Hue = 10 }, "hue");
        Assert.Equal(300, e.State.Current.On[4].Hue);
        Assert.Equal((10, .06), (e.State.Current.Off[4].Hue, e.State.Current.Off[4].Brightness));
        Assert.Single(e.State.Current.Off);
    }

    [Fact]
    public void Hidden_status_always_edits_the_on_look()
    {
        e.Select(4, false, AllOff);
        e.SetStatusHidden(4, true);
        Assert.True(e.EditingOn(4));
        Brightness(.7);
        Assert.Equal(.7, e.State.Current.On[4].Brightness);
        e.SetStatusHidden(4, false);
        Assert.Empty(e.State.StatusHidden);
    }

    [Fact]
    public void Values_are_kept_in_range()
    {
        e.Set(l => l with { Brightness = 3, Strength = -1, Hue = 370, Period = 0 }, "x");
        Assert.Equal((1, 0, 10, 1), (e.Shown.Brightness, e.Shown.Strength, e.Shown.Hue, e.Shown.Period));
        e.SetAllLights(double.NaN);
        Assert.Equal(1, e.State.Current.AllLights);
        e.SetAllLights(-2);
        Assert.Equal(0, e.State.Current.AllLights);
    }

    [Fact]
    public void One_drag_is_one_undo_step()
    {
        e.Select(0, false, null);
        for (int i = 0; i < 20; i++) { Brightness(1 - i * .01); now += .2; }
        now += 2;
        Brightness(.1);
        e.Undo();
        Assert.Equal(.81, e.Shown.Brightness, 9);
        e.Undo();
        Assert.Equal(1, e.Shown.Brightness);
        e.Undo();                                   // nothing left: no harm
        Assert.Equal(1, e.Shown.Brightness);
    }

    [Fact]
    public void Quick_edits_of_different_things_are_separate_steps()
    {
        Brightness(.5);
        e.Set(l => l with { Hue = 10 }, "hue");
        e.Select(0, false, null);
        Brightness(.4);
        e.Select(1, false, null);
        Brightness(.3);
        e.Undo();
        Assert.Equal((.4, 1), (e.State.Current.On[0].Brightness, e.State.Current.On[1].Brightness));
        e.Undo(); e.Undo();
        Assert.Equal((.5, 300), (e.State.Current.On[4].Brightness, e.State.Current.On[4].Hue));
    }

    [Fact]
    public void Undo_restores_edit_apply_and_delete_but_not_switches()
    {
        Assert.Equal(SaveResult.Saved, e.Save("Mine", false));
        e.Apply(BuiltIn.Night);
        e.Delete("Mine");
        e.SetPadsFlash(false);
        Assert.Empty(e.State.Saved);
        e.Undo();
        Assert.Equal("Mine", Assert.Single(e.State.Saved).Name);
        Assert.True(e.State.Current.SameAs(BuiltIn.Night));
        e.Undo();
        Assert.True(e.State.Current.SameAs(BuiltIn.Rainbow));
        Assert.False(e.State.PadsFlashWhite);
    }

    [Fact]
    public void Save_refuses_blank_cuts_long_and_asks_when_taken()
    {
        Assert.Equal(SaveResult.NameEmpty, e.Save("  ", false));
        Assert.Equal(SaveResult.Saved, e.Save(" Desk ", false));
        Brightness(.2);
        Assert.Equal(SaveResult.NameTaken, e.Save("DESK", false));
        Assert.Equal(1, e.State.Saved[0].On[4].Brightness);
        Assert.Equal(SaveResult.Saved, e.Save("desk", true));
        Assert.Equal(.2, Assert.Single(e.State.Saved).On[4].Brightness);
        Assert.Equal(SaveResult.NameReserved, e.Save("rainbow", true));
        Assert.Equal(SaveResult.Saved, e.Save(new string('x', 60), false));
        Assert.Equal(40, e.State.Saved[1].Name.Length);
    }

    [Fact]
    public void Rename_follows_the_same_rules()
    {
        e.Save("A", false);
        e.Save("B", false);
        Assert.Equal(SaveResult.NameTaken, e.Rename("A", "b"));
        Assert.Equal(SaveResult.NameEmpty, e.Rename("A", ""));
        Assert.Equal(SaveResult.NameReserved, e.Rename("A", "Night"));
        Assert.Equal(SaveResult.Saved, e.Rename("A", "a"));     // same look, other capitals
        Assert.Equal(["a", "B"], e.State.Saved.Select(l => l.Name));
    }

    [Fact]
    public void Undo_keeps_100_steps()
    {
        for (int i = 0; i <= 120; i++) { now += 5; Brightness(i / 200.0); }
        for (int i = 0; i < 200; i++) e.Undo();
        Assert.Equal(20 / 200.0, e.Shown.Brightness, 9);
    }

    [Fact]
    public void Changed_is_raised()
    {
        int n = 0;
        e.Changed += () => n++;
        e.Select(1, false, null); Brightness(.5); e.Undo();
        Assert.Equal(3, n);
    }

    [Fact]
    public void Edits_before_and_after_hiding_status_are_separate_steps()
    {
        e.Select(4, false, AllOff);
        Brightness(.3);
        e.SetStatusHidden(4, true);
        Brightness(.8);
        e.Undo();
        Assert.Equal((1, .3), (e.State.Current.On[4].Brightness, e.State.Current.Off[4].Brightness));
    }

    [Fact]
    public void Long_name_is_not_cut_through_an_emoji()
    {
        e.Save(new string('A', 39) + char.ConvertFromUtf32(0x1F600), false);
        Assert.Equal(new string('A', 39), e.State.Saved[0].Name);
    }

    void SpeedLater(double period) => e.SetLater(l => l with { Period = period }, "speed");

    [Fact] // speed waits for the slider to be let go
    public void Waiting_edit_goes_to_the_lights_it_was_made_for()
    {
        e.Select(5, false, null);
        SpeedLater(3);
        Assert.Equal(BuiltIn.Rainbow.On[5], e.State.Current.On[5]);
        e.Select(6, false, null);
        Assert.Equal(3, e.State.Current.On[5].Period);
        Assert.Equal(BuiltIn.Rainbow.On[6], e.State.Current.On[6]);
        Assert.False(e.IsWaiting);
    }

    [Fact]
    public void Waiting_edit_is_applied_before_changing_side_saving_or_applying_a_look()
    {
        SpeedLater(3);
        e.SetSide(false);
        Assert.Equal(3, e.State.Current.On[4].Period);
        Assert.Empty(e.State.Current.Off);
        SpeedLater(4);
        e.Save("Mine", false);
        Assert.Equal(4, e.State.Saved[0].Off[4].Period);
        SpeedLater(5);
        e.Apply(BuiltIn.Calm);
        Assert.True(e.State.Current.SameAs(BuiltIn.Calm));
        e.Undo();
        Assert.Equal(5, e.State.Current.Off[4].Period);
    }

    [Fact]
    public void Undo_drops_a_waiting_edit_and_nothing_else()
    {
        Brightness(.5);
        SpeedLater(3);
        e.Undo();
        Assert.False(e.IsWaiting);
        Assert.Equal(BuiltIn.Rainbow.On[4] with { Brightness = .5 }, e.State.Current.On[4]);
    }

    [Fact]
    public void Edit_that_changes_nothing_is_not_an_undo_step()
    {
        Brightness(.5);
        now += 5;
        Brightness(.5);
        e.SetAllLights(e.State.Current.AllLights);
        e.Undo();
        Assert.Equal(BuiltIn.Rainbow.On[4], e.State.Current.On[4]);
    }

    [Fact] // a toggle button has already unticked itself by then
    public void Refusing_to_empty_the_selection_still_tells_the_window()
    {
        int told = 0;
        e.Changed += () => told++;
        e.Select(4, true, null);
        Assert.Equal([4], e.Selection);
        Assert.Equal(1, told);
    }

    [Fact]
    public void First_status_opens_the_side_the_mixer_shows_unless_already_editing()
    {
        e.FirstStatus(AllOff);
        Assert.False(e.EditingOn(4));
        e.FirstStatus(VoiceOn);
        Assert.False(e.EditingOn(4));

        var busy = new Editor(BuiltIn.Start, () => now);
        busy.Set(l => l with { Brightness = .5 }, "brightness");
        busy.FirstStatus(AllOff);
        Assert.True(busy.EditingOn(4));
    }

    [Fact] // otherwise an off button would light up like the rest, and turn its old colour when pressed
    public void Editing_buttons_together_with_other_lights_changes_their_normal_look()
    {
        e.SelectGroup(Lights.RowOrder, AllOff);
        e.Set(l => l with { Effect = Effect.Solid, Hue = 240, Brightness = .7 }, "x");
        Assert.All(e.State.Current.On, l => Assert.Equal(240, l.Hue));
        Assert.Empty(e.State.Current.Off);
    }

    [Fact]
    public void Adding_another_kind_of_light_moves_a_button_to_its_normal_look()
    {
        e.Select(4, false, AllOff);
        Assert.False(e.EditingOn(4));
        e.Select(5, true, AllOff);
        Assert.True(e.EditingOn(4));
    }

    [Fact] // the window has one When on / When off choice for all of them
    public void Buttons_selected_together_are_edited_on_the_same_side()
    {
        e.SelectGroup(Lights.Buttons, VoiceOn);
        Assert.Single(Lights.Buttons.Select(e.EditingOn).Distinct());

        e.Select(4, false, VoiceOn);
        e.Select(11, true, VoiceOn);
        Assert.True(e.EditingOn(4));
        Assert.True(e.EditingOn(11));
    }

    [Fact]
    public void Reset_restores_only_the_selected_lights_in_one_undo_step()
    {
        e.SelectGroup(Lights.RowOrder, VoiceOn);
        e.Set(l => l with { Effect = Effect.Cycle, Hue = 1, Brightness = .2, OutOfSync = true, Colors = [new(1, 2, 3)] }, "x");
        e.Select(4, false, AllOff);
        e.Set(l => l with { Hue = 9 }, "y");
        var edited = e.State.Current;

        e.SelectGroup([0, 1, 2, 4], AllOff);
        e.Reset();
        foreach (int i in new[] { 0, 1, 2, 4 }) Assert.Equal(BuiltIn.Rainbow.On[i], e.State.Current.On[i]);
        Assert.False(e.State.Current.Off.ContainsKey(4));
        foreach (int i in new[] { 3, 5, 6, 7, 8, 9, 10, 11 }) Assert.Equal(edited.On[i], e.State.Current.On[i]);
        e.Undo();
        Assert.True(edited.SameAs(e.State.Current));
    }

    [Fact]
    public void Reset_drops_a_waiting_speed_and_does_nothing_twice()
    {
        e.SelectGroup(Lights.Bar, null);
        e.Set(l => l with { Hue = 5 }, "x");
        e.SetLater(l => l with { Period = 2 }, "speed");
        e.Reset();
        Assert.False(e.IsWaiting);
        Assert.True(e.State.Current.SameAs(BuiltIn.Rainbow));
        e.Reset();                                              // already original: no undo step
        e.Undo();
        Assert.False(e.State.Current.SameAs(BuiltIn.Rainbow));
    }

    [Fact]
    public void Mute_brightness_is_set_apart_never_goes_out_and_belongs_to_no_look()
    {
        e.SetMute(bar: .4);
        Assert.Equal((.4, 1.0), (e.State.MuteBar, e.State.MuteButtons));
        e.SetMute(buttons: 0);
        Assert.Equal((.4, AppState.LeastMute), (e.State.MuteBar, e.State.MuteButtons));
        e.Apply(BuiltIn.Night);
        e.Undo();
        Assert.Equal((.4, AppState.LeastMute), (e.State.MuteBar, e.State.MuteButtons));
    }

    [Fact]
    public void The_last_light_that_turns_red_cannot_be_switched_off()
    {
        for (int i = 0; i < 12; i++) e.SetRedWhenMuted(i, false);
        Assert.Equal(Enumerable.Range(0, 11), e.State.MuteKeeps.Order());
        e.SetRedWhenMuted(3, true);
        e.SetRedWhenMuted(11, false);
        Assert.DoesNotContain(3, e.State.MuteKeeps);
        Assert.Contains(11, e.State.MuteKeeps);
    }

    [Theory, InlineData(3, 4), InlineData(4, 3)]
    public void A_button_with_hidden_status_puts_the_whole_selection_on_the_normal_look(int first, int second)
    {
        e.SetStatusHidden(3, true);
        e.SelectGroup([first, second], AllOff);
        e.SetSide(false);
        Assert.All(e.Selection, i => Assert.True(e.EditingOn(i)));
        Brightness(.4);
        Assert.Empty(e.State.Current.Off);
        Assert.All(new[] { 3, 4 }, i => Assert.Equal(.4, e.State.Current.On[i].Brightness));
    }

    [Fact]
    public void Hiding_status_while_editing_off_looks_moves_the_whole_selection()
    {
        e.SelectGroup([3, 4], AllOff);
        e.SetStatusHidden(3, true);
        Brightness(.4);
        Assert.Empty(e.State.Current.Off);
        e.Select(4, false, AllOff);
        Assert.False(e.EditingOn(4));       // alone again it has both looks
    }

    [Fact]
    public void A_group_edit_leaves_a_light_it_does_not_change_following_its_on_look()
    {
        e.Select(4, false, AllOff);
        e.Set(l => l with { Effect = Effect.Breathe }, "effect");
        e.SelectGroup([3, 4], AllOff);
        e.Set(l => l with { Effect = Effect.Solid }, "effect");     // Mic Monitor is Solid already
        Assert.False(e.State.Current.Off.ContainsKey(3));
        Assert.Equal(Effect.Solid, e.State.Current.Off[4].Effect);
    }
}
