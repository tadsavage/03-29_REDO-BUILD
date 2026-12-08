using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Every in-game hotkey the player may rebind (title screen > Settings > Controls). Undo / Redo / ESC / RMB stay fixed.</summary>
public enum GameAction
{
    DevConsole, HiringBoard, EmployeeRoster, EmployeeList, ShiftManager, Contracts, WorkQueue, NewItem, Purchasing, Scheduler,
    CloseAllPanels, Quicksave, SaveWindow, Quickload,
}

/// <summary>
/// The one place that knows which key does what. Gameplay code asks <c>KeyBindings.Pressed(GameAction.X)</c> instead of reading
/// <c>Keyboard.current.digit5Key</c>, so a rebind on the title screen takes effect in the game (PlayerPrefs "Key_&lt;Action&gt;" holds
/// the <see cref="Key"/> name; absent = the default). Binding a key already in use SWAPS the two, so no key ever runs two actions.
/// </summary>
public static class KeyBindings
{
    public static readonly GameAction[] All = (GameAction[])Enum.GetValues(typeof(GameAction));

    private static readonly Dictionary<GameAction, Key> Defaults = new Dictionary<GameAction, Key>
    {
        { GameAction.DevConsole, Key.Digit1 },     { GameAction.HiringBoard, Key.Digit2 },   { GameAction.EmployeeRoster, Key.Digit3 },
        { GameAction.EmployeeList, Key.Digit4 },   { GameAction.ShiftManager, Key.Digit5 },  { GameAction.Contracts, Key.Digit6 },
        { GameAction.WorkQueue, Key.Digit7 },      { GameAction.NewItem, Key.Digit8 },       { GameAction.Purchasing, Key.Digit9 },
        { GameAction.Scheduler, Key.Digit0 },
        { GameAction.CloseAllPanels, Key.Tab },    { GameAction.Quicksave, Key.F5 },         { GameAction.SaveWindow, Key.F6 },
        { GameAction.Quickload, Key.F9 },
    };

    // Keys a binding may never take: the menu / tool back-out, the pause menu and the typing keys the UI needs.
    private static readonly HashSet<Key> Reserved = new HashSet<Key>
    {
        Key.Escape, Key.Enter, Key.NumpadEnter, Key.Space, Key.Backspace, Key.Delete, Key.None,
        Key.LeftCtrl, Key.RightCtrl, Key.LeftShift, Key.RightShift, Key.LeftAlt, Key.RightAlt, Key.LeftMeta, Key.RightMeta,
        Key.ContextMenu, Key.PrintScreen, Key.Pause,
    };

    private static readonly Dictionary<GameAction, Key> _cache = new Dictionary<GameAction, Key>();

    /// <summary>Fired after any binding changes (UI that shows key hints can refresh).</summary>
    public static event Action Changed;

    // Statics survive between Play sessions (Domain Reload is off): start every session from PlayerPrefs.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { _cache.Clear(); Changed = null; }

    private static string PrefKey(GameAction a) => "Key_" + a;

    public static Key DefaultKey(GameAction a) => Defaults.TryGetValue(a, out var k) ? k : Key.None;

    public static Key Get(GameAction a)
    {
        if (_cache.TryGetValue(a, out var k)) return k;
        k = DefaultKey(a);
        string saved = PlayerPrefs.GetString(PrefKey(a), "");
        if (!string.IsNullOrEmpty(saved) && Enum.TryParse(saved, out Key parsed) && parsed != Key.None && !Reserved.Contains(parsed)) k = parsed;
        _cache[a] = k;
        return k;
    }

    /// <summary>True on the frame the action's key went down. Safe with no keyboard attached.</summary>
    public static bool Pressed(GameAction a)
    {
        var kb = Keyboard.current;
        if (kb == null) return false;
        var key = Get(a);
        return key != Key.None && kb[key].wasPressedThisFrame;
    }

    public static bool CanBind(Key key) => key != Key.None && !Reserved.Contains(key);

    /// <summary>The action (other than <paramref name="except"/>) that currently owns <paramref name="key"/>, or null.</summary>
    public static GameAction? OwnerOf(Key key, GameAction except)
    {
        foreach (var a in All) if (a != except && Get(a) == key) return a;
        return null;
    }

    /// <summary>Binds <paramref name="key"/> to the action. If another action had it, that action takes this action's old key. Returns the action that was swapped, if any.</summary>
    public static GameAction? Rebind(GameAction a, Key key)
    {
        if (!CanBind(key)) return null;
        var old = Get(a);
        if (old == key) return null;
        GameAction? swapped = OwnerOf(key, a);
        Store(a, key);
        if (swapped.HasValue) Store(swapped.Value, old);
        PlayerPrefs.Save();
        Changed?.Invoke();
        return swapped;
    }

    public static void ResetOne(GameAction a)
    {
        // Resetting to a default another action now holds swaps it back, same rule as Rebind.
        Rebind(a, DefaultKey(a));
    }

    public static void ResetAll()
    {
        foreach (var a in All) { PlayerPrefs.DeleteKey(PrefKey(a)); }
        _cache.Clear();
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static bool IsDefault(GameAction a) => Get(a) == DefaultKey(a);

    private static void Store(GameAction a, Key key)
    {
        _cache[a] = key;
        if (key == DefaultKey(a)) PlayerPrefs.DeleteKey(PrefKey(a));
        else PlayerPrefs.SetString(PrefKey(a), key.ToString());
    }

    /// <summary>Short on-screen name for a key: "5", "TAB", "F5", "Q".</summary>
    public static string KeyName(Key key)
    {
        if (key == Key.None) return "—";
        string n = key.ToString();
        if (n.StartsWith("Digit")) return n.Substring(5);
        if (n.StartsWith("Numpad")) return "NUM " + n.Substring(6).ToUpper();
        switch (key)
        {
            case Key.Backquote: return "`";
            case Key.Minus: return "-";
            case Key.Equals: return "=";
            case Key.LeftBracket: return "[";
            case Key.RightBracket: return "]";
            case Key.Semicolon: return ";";
            case Key.Quote: return "'";
            case Key.Comma: return ",";
            case Key.Period: return ".";
            case Key.Slash: return "/";
            case Key.Backslash: return "\\";
            case Key.UpArrow: return "UP";
            case Key.DownArrow: return "DOWN";
            case Key.LeftArrow: return "LEFT";
            case Key.RightArrow: return "RIGHT";
            case Key.PageUp: return "PG UP";
            case Key.PageDown: return "PG DN";
        }
        return n.ToUpper();
    }

    public static string ActionName(GameAction a)
    {
        switch (a)
        {
            case GameAction.DevConsole: return "DEV CONSOLE";
            case GameAction.HiringBoard: return "HIRING BOARD";
            case GameAction.EmployeeRoster: return "EMPLOYEE ROSTER";
            case GameAction.EmployeeList: return "STAFF LIST";
            case GameAction.ShiftManager: return "SHIFT MANAGER";
            case GameAction.Contracts: return "ORDERS (CONTRACTS)";
            case GameAction.WorkQueue: return "WORK QUEUE";
            case GameAction.NewItem: return "NEW ITEM";
            case GameAction.Purchasing: return "PURCHASING";
            case GameAction.Scheduler: return "SCHEDULER";
            case GameAction.CloseAllPanels: return "CLOSE EVERY PANEL";
            case GameAction.Quicksave: return "QUICKSAVE";
            case GameAction.SaveWindow: return "SAVE / LOAD WINDOW";
            case GameAction.Quickload: return "QUICKLOAD";
        }
        return a.ToString().ToUpper();
    }
}
