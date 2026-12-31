using System.Collections.Immutable;

namespace Sc8Lights.Core;

public enum SaveResult { Saved, NameEmpty, NameTaken, NameReserved }

/// <summary>Selection, edits, saved looks and undo. Use from the window's thread.</summary>
public sealed class Editor(AppState start, Func<double> now)
{
    const int UndoSteps = 100, NameLength = 40;
    const double SameEdit = 1;          // seconds; closer edits of one setting are one undo step

    readonly LinkedList<(Look Current, ImmutableArray<Look> Saved)> undo = new();
    readonly Dictionary<int, bool> side = Lights.Buttons.ToDictionary(i => i, _ => true);
    List<int> selection = [4];          // first one is shown in the inspector
    string? lastEdit;
    double lastEditAt;
    (Func<LightLook, LightLook> Change, string What)? waiting;
    bool touched;       // the user has selected or edited something

    public AppState State { get; private set; } = start;
    public IReadOnlyList<int> Selection => selection;
    public event Action? Changed;

    /// <param name="add">Add or remove instead of replacing (Ctrl+click).</param>
    /// <param name="s">Buttons open on the look the first one is showing now, and stay on it until selected again. Together with other lights: on their normal look.</param>
    public void Select(int light, bool add, Status? s) => SelectGroup(
        !add ? [light] : selection.Contains(light) ? selection.Where(i => i != light) : selection.Append(light), s, add);

    public void SelectGroup(IEnumerable<int> lights, Status? s) => SelectGroup(lights, s, false);

    void SelectGroup(IEnumerable<int> lights, Status? s, bool keepSides)
    {
        Commit();
        touched = true;
        var next = lights.Distinct().ToList();
        if (next.Count == 0) next = selection;      // still told below: the clicked button has already unticked itself
        // One side for all: the window shows a single choice, and none at all next to other lights
        bool on = !next.All(Lights.IsButton)
            || (keepSides && selection.Contains(next[0]) ? side[next[0]] : Composer.IsOn(s, next[0]));
        foreach (int i in next.Where(Lights.IsButton)) side[i] = on;
        selection = next;
        lastEdit = null;
        Changed?.Invoke();
    }

    /// <summary>True if edits to this light go to its normal (On) look.</summary>
    public bool EditingOn(int light) => !Lights.IsButton(light) || State.StatusHidden.Contains(light) || side[light]
        || (OnlyNormalLook && selection.Contains(light));

    /// <summary>A selected button with hidden status has no Off look, so the whole selection is edited on its normal look.</summary>
    public bool OnlyNormalLook => selection.Any(State.StatusHidden.Contains);

    /// <summary>The mixer has answered for the first time: open the side it shows, unless the user is already at work.</summary>
    public void FirstStatus(Status s)
    {
        if (!touched) SelectGroup(selection, s);
    }

    public void SetSide(bool on)
    {
        Commit();
        touched = true;
        foreach (int i in selection.Where(Lights.IsButton)) side[i] = on;
        lastEdit = null;
        Changed?.Invoke();
    }

    public LightLook Shown => State.Current.For(selection[0], EditingOn(selection[0]));

    /// <param name="what">Name of the setting, so one drag becomes one undo step.</param>
    public void Set(Func<LightLook, LightLook> change, string what)
    {
        Commit();
        touched = true;
        var look = State.Current;
        if (selection.All(i => change(look.For(i, EditingOn(i))).InRange() == look.For(i, EditingOn(i)))) return;
        Remember(what);
        foreach (int i in selection)
        {
            var next = change(look.For(i, EditingOn(i))).InRange();
            if (next == look.For(i, EditingOn(i))) continue;        // an Off look that follows the On look goes on doing so
            look = EditingOn(i) ? look with { On = look.On.SetItem(i, next) } : look with { Off = look.Off.SetItem(i, next) };
        }
        Update(State with { Current = look });
    }

    public bool IsWaiting => waiting is not null;

    /// <summary>Holds an edit until <see cref="Commit"/>. Anything else the user does commits it first, so it can't land on other lights.</summary>
    public void SetLater(Func<LightLook, LightLook> change, string what) => (waiting, touched) = ((change, what), true);

    public void Commit()
    {
        if (waiting is not { } w) return;
        waiting = null;
        Set(w.Change, w.What);
    }

    public void SetAllLights(double v)
    {
        Commit();
        v = Effects.Fraction(v);
        if (v == State.Current.AllLights) return;
        Remember("all lights");
        Update(State with { Current = State.Current with { AllLights = v } });
    }

    public void SetPadsFlash(bool v) => Update(State with { PadsFlashWhite = v });

    /// <summary>Brightness of the red while muted; null leaves that part as it is. Not part of a look, so not undone.</summary>
    public void SetMute(double? bar = null, double? buttons = null) => Update(State with
    {
        MuteBar = AppState.MuteLevel(bar ?? State.MuteBar),
        MuteButtons = AppState.MuteLevel(buttons ?? State.MuteButtons),
    });

    /// <summary>Whether a light turns red while muted. The last one stays, or a mute would not show at all.</summary>
    public void SetRedWhenMuted(int light, bool red)
    {
        var keeps = red ? State.MuteKeeps.Remove(light) : State.MuteKeeps.Add(light);
        Update(keeps.Count < Protocol.LightCount ? State with { MuteKeeps = keeps } : State);   // told either way: the switch has already flipped itself
    }

    public void SetStatusHidden(int light, bool hidden)
    {
        Commit();
        lastEdit = null;    // edits may now go to the other look
        Update(State with { StatusHidden = hidden ? State.StatusHidden.Add(light) : State.StatusHidden.Remove(light) });
    }

    /// <summary>Gives the selected lights their original colours back; function buttons for both on and off.</summary>
    public void Reset()
    {
        Commit();
        var look = State.Current;
        look = look with
        {
            On = [.. look.On.Select((l, i) => selection.Contains(i) ? BuiltIn.Rainbow.On[i] : l)],
            Off = look.Off.RemoveRange(selection),
        };
        if (look.SameAs(State.Current)) return;
        touched = true;
        Remember(null);
        Update(State with { Current = look });
    }

    public void Apply(Look look)
    {
        Commit();
        Remember(null);
        Update(State with { Current = look });
    }

    public SaveResult Save(string name, bool overwrite)
    {
        name = Clean(name);
        int at = Find(name);
        if (Check(name) is not SaveResult.Saved and var bad) return bad;
        if (at >= 0 && !overwrite) return SaveResult.NameTaken;
        Commit();
        Remember(null);
        var look = State.Current with { Name = at < 0 ? name : State.Saved[at].Name };
        Update(State with { Saved = at < 0 ? State.Saved.Add(look) : State.Saved.SetItem(at, look) });
        return SaveResult.Saved;
    }

    public SaveResult Rename(string from, string to)
    {
        to = Clean(to);
        int at = Find(from), taken = Find(to);
        if (Check(to) is not SaveResult.Saved and var bad) return bad;
        if (taken >= 0 && taken != at) return SaveResult.NameTaken;
        if (at < 0) return SaveResult.Saved;
        Remember(null);
        Update(State with { Saved = State.Saved.SetItem(at, State.Saved[at] with { Name = to }) });
        return SaveResult.Saved;
    }

    public void Delete(string name)
    {
        int at = Find(name);
        if (at < 0) return;
        Remember(null);
        Update(State with { Saved = State.Saved.RemoveAt(at) });
    }

    /// <summary>Takes back the last change to the lights or saved looks. Switches are not affected.</summary>
    public void Undo()
    {
        if (IsWaiting)      // that was the last change
        {
            waiting = null;
            Changed?.Invoke();
            return;
        }
        if (undo.Last is not { } last) return;
        undo.RemoveLast();
        lastEdit = null;
        Update(State with { Current = last.Value.Current, Saved = last.Value.Saved });
    }

    internal static string Clean(string name, int length = NameLength)
    {
        name = name.Trim();
        if (name.Length <= length) return name;
        if (char.IsHighSurrogate(name[length - 1])) length--;       // do not cut an emoji in half
        return name[..length].TrimEnd();
    }
    internal static bool IsReserved(string name) => BuiltIn.Looks.Any(l => Equal(l.Name, name));
    static bool Equal(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    static SaveResult Check(string name) =>
        name.Length == 0 ? SaveResult.NameEmpty : IsReserved(name) ? SaveResult.NameReserved : SaveResult.Saved;

    int Find(string name)
    {
        for (int i = 0; i < State.Saved.Length; i++) if (Equal(State.Saved[i].Name, name)) return i;
        return -1;
    }

    void Remember(string? edit)
    {
        double t = now();
        bool sameEdit = edit is not null && edit == lastEdit && t - lastEditAt < SameEdit;
        (lastEdit, lastEditAt) = (edit, t);
        if (sameEdit) return;
        undo.AddLast((State.Current, State.Saved));
        if (undo.Count > UndoSteps) undo.RemoveFirst();
    }

    void Update(AppState next)
    {
        State = next;
        Changed?.Invoke();
    }
}
