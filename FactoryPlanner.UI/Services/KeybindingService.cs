using Avalonia.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Services;

public enum KeyAction {
    OpenSettings,
    CreateNew,
    OpenFactory,
    Save,
    SaveAll,
    Undo,
    Redo,
    RotateNodes,
    FlipNodes,
    MirrorNodes,
    DeleteNodes,
    GroupNodes,
    FitToContent
}

/// <summary>Maps key gestures to <see cref="KeyAction"/>s. Only the user's overrides are persisted, so new
/// actions and changed defaults need no migration. An override of <c>null</c> means explicitly unbound.</summary>
public sealed class KeybindingService {
    private static readonly IReadOnlyDictionary<KeyAction, KeyGesture> Defaults = new Dictionary<KeyAction, KeyGesture> {
        [KeyAction.OpenSettings] = new(Key.OemComma, KeyModifiers.Control),
        [KeyAction.CreateNew] = new(Key.N, KeyModifiers.Control),
        [KeyAction.OpenFactory] = new(Key.O, KeyModifiers.Control),
        [KeyAction.Save] = new(Key.S, KeyModifiers.Control),
        [KeyAction.SaveAll] = new(Key.S, KeyModifiers.Control | KeyModifiers.Shift),
        [KeyAction.Undo] = new(Key.Z, KeyModifiers.Control),
        [KeyAction.Redo] = new(Key.Y, KeyModifiers.Control),
        [KeyAction.RotateNodes] = new(Key.R),
        [KeyAction.FlipNodes] = new(Key.R, KeyModifiers.Shift),
        [KeyAction.MirrorNodes] = new(Key.M),
        [KeyAction.DeleteNodes] = new(Key.Delete),
        [KeyAction.GroupNodes] = new(Key.G, KeyModifiers.Control),
        [KeyAction.FitToContent] = new(Key.D0, KeyModifiers.Control)
    };

    private static readonly KeyModifiers[] ModifierOrder = [
        KeyModifiers.Control, KeyModifiers.Alt, KeyModifiers.Shift, KeyModifiers.Meta
    ];

    private readonly Action<IReadOnlyDictionary<string, string>> _persist;
    private readonly Dictionary<KeyAction, KeyGesture?> _overrides = [];
    private Dictionary<KeyAction, KeyGesture> _bindings = [];

    /// <summary>Raised after an assignment, unbinding or reset changes the effective bindings.</summary>
    public event Action? Changed;

    /// <param name="persisted">Stored overrides keyed by action name. Unknown or invalid entries are ignored.</param>
    /// <param name="persist">Receives the full set of overrides after every change.</param>
    public KeybindingService(
        IReadOnlyDictionary<string, string> persisted,
        Action<IReadOnlyDictionary<string, string>> persist
    ) {
        _persist = persist;

        foreach (var (name, text) in persisted) {
            if (!Enum.TryParse<KeyAction>(name, out var action) || !Enum.IsDefined(action)) {
                continue;
            }

            if (text.Length == 0) {
                _overrides[action] = null;
            } else if (TryParseGesture(text, out var gesture) && Validate(action, gesture) == null) {
                _overrides[action] = gesture;
            }
        }

        Rebuild();
    }

    public KeyGesture? GetGesture(KeyAction action) => _bindings.GetValueOrDefault(action);

    public static KeyGesture? GetDefaultGesture(KeyAction action) => Defaults.GetValueOrDefault(action);

    public bool IsDefault(KeyAction action) {
        var current = GetGesture(action);
        var fallback = GetDefaultGesture(action);

        return current == null || fallback == null
            ? current == fallback
            : Matches(current, fallback.Key, fallback.KeyModifiers);
    }

    public static bool IsModifierKey(Key key) {
        return key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;
    }

    /// <returns>Why the gesture cannot be bound to the action, or null when it can.</returns>
    public static string? Validate(KeyAction action, KeyGesture gesture) {
        if (gesture.Key == Key.None || IsModifierKey(gesture.Key)) {
            return "Press a key together with any modifiers.";
        }

        if (gesture.Key == Key.Escape) {
            return "Escape is reserved for closing and cancelling.";
        }

        var hasCommandModifier = (gesture.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0;

        return KeyActionCatalog.Get(action).Scope == KeyActionScope.Application && !hasCommandModifier
            ? "Application shortcuts need Ctrl, Alt or Meta, so typing in a text box does not trigger them."
            : null;
    }

    public KeyAction? Resolve(Key key, KeyModifiers modifiers) {
        foreach (var (action, gesture) in _bindings) {
            if (Matches(gesture, key, modifiers)) {
                return action;
            }
        }

        return null;
    }

    /// <summary>Binds the gesture to the action, unbinding any other action that held it.</summary>
    /// <returns>The action that lost the gesture, if any.</returns>
    /// <exception cref="ArgumentException">The gesture fails <see cref="Validate"/>.</exception>
    public KeyAction? Assign(KeyAction action, KeyGesture gesture) {
        if (Validate(action, gesture) is { } error) {
            throw new ArgumentException(error, nameof(gesture));
        }

        var displaced = Displace(action, gesture);
        _overrides[action] = gesture;
        Commit();

        return displaced;
    }

    public void Unbind(KeyAction action) {
        _overrides[action] = null;
        Commit();
    }

    /// <summary>Restores the default gesture, unbinding any other action that currently holds it.</summary>
    /// <returns>The action that lost the gesture, if any.</returns>
    public KeyAction? Reset(KeyAction action) {
        var displaced = Defaults.TryGetValue(action, out var gesture) ? Displace(action, gesture) : null;
        _overrides.Remove(action);
        Commit();

        return displaced;
    }

    public void ResetAll() {
        _overrides.Clear();
        Commit();
    }

    private KeyAction? Displace(KeyAction action, KeyGesture gesture) {
        if (Resolve(gesture.Key, gesture.KeyModifiers) is not { } holder || holder == action) {
            return null;
        }

        _overrides[holder] = null;

        return holder;
    }

    private void Commit() {
        Rebuild();
        _persist(_overrides
            .OrderBy(entry => entry.Key)
            .ToDictionary(entry => entry.Key.ToString(), entry => entry.Value == null ? "" : FormatGesture(entry.Value)));
        Changed?.Invoke();
    }

    /// <summary>Overrides win over defaults, so a default yields when a user binding or an earlier action
    /// already holds its gesture. This also resolves duplicates in a hand-edited settings file.</summary>
    private void Rebuild() {
        var bindings = new Dictionary<KeyAction, KeyGesture>();

        foreach (var (action, gesture) in _overrides.OrderBy(entry => entry.Key)) {
            if (gesture != null && !IsTaken(bindings, gesture)) {
                bindings[action] = gesture;
            }
        }

        foreach (var (action, gesture) in Defaults) {
            if (!_overrides.ContainsKey(action) && !IsTaken(bindings, gesture)) {
                bindings[action] = gesture;
            }
        }

        _bindings = bindings;
    }

    private static bool IsTaken(Dictionary<KeyAction, KeyGesture> bindings, KeyGesture gesture) {
        return bindings.Values.Any(existing => Matches(existing, gesture.Key, gesture.KeyModifiers));
    }

    /// <summary>Numpad digits match their top-row digit, so Ctrl+0 works from either.</summary>
    private static bool Matches(KeyGesture gesture, Key key, KeyModifiers modifiers) {
        return NormalizeDigit(gesture.Key) == NormalizeDigit(key) && gesture.KeyModifiers == modifiers;
    }

    private static Key NormalizeDigit(Key key) {
        return key is >= Key.NumPad0 and <= Key.NumPad9 ? key - Key.NumPad0 + Key.D0 : key;
    }

    private static readonly IReadOnlyDictionary<Key, string> KeyLabels = new Dictionary<Key, string> {
        [Key.OemComma] = ",", [Key.OemPeriod] = ".", [Key.OemMinus] = "-", [Key.OemPlus] = "=",
        [Key.OemSemicolon] = ";", [Key.OemQuestion] = "/", [Key.OemTilde] = "`", [Key.OemOpenBrackets] = "[",
        [Key.OemPipe] = "\\", [Key.OemCloseBrackets] = "]", [Key.OemQuotes] = "'",
        [Key.Delete] = "Del", [Key.Back] = "Backspace", [Key.Return] = "Enter", [Key.Prior] = "Page Up",
        [Key.Next] = "Page Down", [Key.Insert] = "Ins", [Key.Up] = "↑", [Key.Down] = "↓", [Key.Left] = "←",
        [Key.Right] = "→"
    };

    /// <summary>The text shown to the user, such as <c>Ctrl + .</c>. Unlike <see cref="KeyGesture.ToString"/>
    /// it avoids raw key names like OemPeriod.</summary>
    public static string Describe(KeyGesture? gesture) {
        return gesture == null ? "Unbound" : string.Join(" + ", DescribeParts(gesture));
    }

    /// <summary>The modifiers then the key, each as its own label, for rendering as separate keycaps.</summary>
    public static IReadOnlyList<string> DescribeParts(KeyGesture gesture) {
        var key = gesture.Key switch {
            >= Key.D0 and <= Key.D9 => ((char)('0' + (gesture.Key - Key.D0))).ToString(),
            >= Key.NumPad0 and <= Key.NumPad9 => $"Num {gesture.Key - Key.NumPad0}",
            _ => KeyLabels.GetValueOrDefault(gesture.Key) ?? gesture.Key.ToString()
        };
        var modifiers = ModifierOrder
            .Where(modifier => gesture.KeyModifiers.HasFlag(modifier))
            .Select(modifier => modifier == KeyModifiers.Control ? "Ctrl" : modifier.ToString());

        return modifiers.Append(key).ToArray();
    }

    // A platform-independent form, unlike KeyGesture.ToString, which uses localized names such as Cmd.
    private static string FormatGesture(KeyGesture gesture) {
        var parts = ModifierOrder
            .Where(modifier => gesture.KeyModifiers.HasFlag(modifier))
            .Select(modifier => modifier.ToString())
            .Append(gesture.Key.ToString());

        return string.Join('+', parts);
    }

    private static bool TryParseGesture(string text, out KeyGesture gesture) {
        gesture = null!;
        var parts = text.Split('+');
        var modifiers = KeyModifiers.None;

        if (!Enum.TryParse<Key>(parts[^1], out var key) || key == Key.None || !Enum.IsDefined(key)) {
            return false;
        }

        foreach (var part in parts[..^1]) {
            if (!Enum.TryParse<KeyModifiers>(part, out var modifier)
                || !ModifierOrder.Contains(modifier)) {
                return false;
            }

            modifiers |= modifier;
        }

        gesture = new KeyGesture(key, modifiers);

        return true;
    }
}
