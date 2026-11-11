using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

public sealed record KeycapItem(string Text, bool IsSeparator);

public sealed partial class KeybindingRowViewModel : ViewModelBase {
    private readonly KeybindingService _keybindings;
    private readonly KeybindingSettingsViewModel _owner;

    public KeybindingRowViewModel(KeyActionInfo info, KeybindingService keybindings, KeybindingSettingsViewModel owner) {
        Info = info;
        _keybindings = keybindings;
        _owner = owner;
    }

    public KeyActionInfo Info { get; }
    public string Name => Info.Name;

    public bool IsCapturing => _owner.CapturingAction == Info.Action;
    public bool IsUnbound => _keybindings.GetGesture(Info.Action) == null;
    public bool IsCustomized => !_keybindings.IsDefault(Info.Action);

    public string GestureText => KeybindingService.Describe(_keybindings.GetGesture(Info.Action));

    public IReadOnlyList<KeycapItem> Keycaps => _keybindings.GetGesture(Info.Action) is { } gesture
        ? KeybindingService.DescribeParts(gesture)
            .SelectMany((part, index) => index == 0
                ? [new KeycapItem(part, false)]
                : new[] { new KeycapItem("+", true), new KeycapItem(part, false) })
            .ToArray()
        : [];

    public bool ShowsKeycaps => !IsCapturing && !IsUnbound;
    public bool ShowsUnbound => !IsCapturing && IsUnbound;

    public string ChangeLabel => IsCapturing ? "Cancel" : "Change";
    public string ChangeAutomationName => $"{(IsCapturing ? "Cancel changing" : "Change")} shortcut for {Name}";
    public string ClearAutomationName => $"Clear shortcut for {Name}";
    public string ResetAutomationName => $"Reset shortcut for {Name}";
    public string ResetTip => $"Reset to {KeybindingService.Describe(KeybindingService.GetDefaultGesture(Info.Action))}";

    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private void Change() => _owner.ToggleCapture(Info.Action);

    [RelayCommand]
    private void Clear() => _owner.Clear(Info.Action);

    [RelayCommand]
    private void Reset() => _owner.Reset(Info.Action);
}

/// <summary>Lists every configurable shortcut and rebinds one at a time by capturing the next key press.</summary>
public sealed partial class KeybindingSettingsViewModel : ViewModelBase, IDisposable {
    private readonly KeybindingService _keybindings;
    private readonly IReadOnlyList<KeybindingRowViewModel> _rows;

    public KeybindingSettingsViewModel(KeybindingService keybindings) {
        _keybindings = keybindings;
        _rows = KeyActionCatalog.All.Select(info => new KeybindingRowViewModel(info, keybindings, this)).ToArray();
        VisibleRows = new ObservableCollection<KeybindingRowViewModel>(_rows);
        _keybindings.Changed += OnKeybindingsChanged;
    }

    /// <summary>The rows matching <see cref="Filter"/>, in display order.</summary>
    public ObservableCollection<KeybindingRowViewModel> VisibleRows { get; }

    [ObservableProperty]
    public partial string Filter { get; set; } = "";

    public bool HasNoMatches => VisibleRows.Count == 0;

    public KeyAction? CapturingAction { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial string Notice { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; set; } = "";

    public bool HasNotice => Notice.Length > 0;
    public bool HasError => Error.Length > 0;

    public void ToggleCapture(KeyAction action) {
        var starting = CapturingAction != action;

        CancelCapture();

        if (starting) {
            Notice = "";
            SetCapturing(action);
        }
    }

    public void CancelCapture() => SetCapturing(null);

    /// <returns>True when a capture is active and consumed the key press.</returns>
    public bool HandleKey(Key key, KeyModifiers modifiers) {
        if (CapturingAction is not { } action) {
            return false;
        }

        if (KeybindingService.IsModifierKey(key)) {
            return true;
        }

        if (key == Key.Escape && modifiers == KeyModifiers.None) {
            CancelCapture();

            return true;
        }

        var gesture = new KeyGesture(key, modifiers);

        if (KeybindingService.Validate(action, gesture) is { } error) {
            Error = error;

            return true;
        }

        var displaced = _keybindings.Assign(action, gesture);
        CancelCapture();
        Notice = DescribeDisplacement(gesture, displaced);

        return true;
    }

    public void Clear(KeyAction action) {
        CancelCapture();
        _keybindings.Unbind(action);
        Notice = "";
    }

    public void Reset(KeyAction action) {
        CancelCapture();
        var displaced = _keybindings.Reset(action);
        Notice = DescribeDisplacement(KeybindingService.GetDefaultGesture(action), displaced);
    }

    [RelayCommand]
    private void ResetAll() {
        CancelCapture();
        _keybindings.ResetAll();
        Notice = "";
    }

    partial void OnFilterChanged(string value) => ApplyFilter();

    public void Dispose() => _keybindings.Changed -= OnKeybindingsChanged;

    private void SetCapturing(KeyAction? action) {
        CapturingAction = action;
        Error = "";
        OnKeybindingsChanged();
    }

    private static string DescribeDisplacement(KeyGesture? gesture, KeyAction? displaced) {
        return displaced is { } action
            ? $"{KeybindingService.Describe(gesture)} was in use by “{KeyActionCatalog.Get(action).Name}”, which is now unbound."
            : "";
    }

    private void OnKeybindingsChanged() {
        foreach (var row in _rows) {
            row.Refresh();
        }

        ApplyFilter();
    }

    // Rows are only replaced when the match set changes, so a click does not rebuild the row it came from.
    private void ApplyFilter() {
        var term = Filter.Trim();
        var matches = _rows
            .Where(row => term.Length == 0
                || row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.GestureText.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (matches.SequenceEqual(VisibleRows)) {
            return;
        }

        VisibleRows.Clear();

        foreach (var row in matches) {
            VisibleRows.Add(row);
        }

        OnPropertyChanged(nameof(HasNoMatches));
    }
}
