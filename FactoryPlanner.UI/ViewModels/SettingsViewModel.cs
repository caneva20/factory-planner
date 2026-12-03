using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI.ViewModels;

public sealed record SettingsOption(object Value, string Label);

public sealed partial class SettingsViewModel : ViewModelBase, IDisposable {
    private readonly SettingsService _settings;

    public SettingsViewModel(WorkspaceApplication workspaceApplication, SettingsService settings) {
        _settings = settings;
        Sources = new SourcesSettingsViewModel(settings.Sources, settings.ReloadSourcesAsync);
        Shortcuts = new KeybindingSettingsViewModel(settings.Keybindings);
        _settings.PreferencesChanged += OnPreferencesChanged;
    }

    public SourcesSettingsViewModel Sources { get; }

    public KeybindingSettingsViewModel Shortcuts { get; }

    public KeybindingService Keybindings => _settings.Keybindings;

    public IReadOnlyList<SettingsOption> AppearanceOptions { get; } = [
        new(AppearanceMode.Auto, "Auto"),
        new(AppearanceMode.Light, "Light"),
        new(AppearanceMode.Dark, "Dark")
    ];

    public IReadOnlyList<SettingsOption> ConnectionStyleOptions { get; } = [
        new(ConnectionStyle.Orthogonal, "Orthogonal"),
        new(ConnectionStyle.AutoRoutedOrthogonal, "Auto-routed orthogonal"),
        new(ConnectionStyle.Curved, "Curved")
    ];

    public IReadOnlyList<SettingsOption> ConnectionColorModeOptions { get; } = [
        new(ConnectionColorMode.Palette, "Per item"),
        new(ConnectionColorMode.Icon, "From item icon")
    ];

    public IReadOnlyList<SettingsOption> ConnectionBundlingOptions { get; } = [
        new(ConnectionBundling.Spread, "Side by side"),
        new(ConnectionBundling.Merge, "Shared trunk"),
        new(ConnectionBundling.None, "Independent")
    ];
    public IReadOnlyList<SettingsOption> NodeOrientationOptions { get; } = [
        new(NodeOrientation.Horizontal, "Left to right"),
        new(NodeOrientation.Vertical, "Top to bottom")
    ];

    public string SettingsDirectory => _settings.SettingsDirectory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneralPage), nameof(IsCanvasPage), nameof(IsDefinitionsPage), nameof(IsKeybindingsPage), nameof(IsAdvancedPage))]
    public partial int SelectedPage { get; set; }

    public bool IsGeneralPage => SelectedPage == 0;
    public bool IsCanvasPage => SelectedPage == 1;
    public bool IsDefinitionsPage => SelectedPage == 2;
    public bool IsKeybindingsPage => SelectedPage == 3;
    public bool IsAdvancedPage => SelectedPage == 4;

    public AppearanceMode Appearance
    {
        get => _settings.Appearance;
        set => _settings.Appearance = value;
    }

    public bool AutosaveEnabled
    {
        get => _settings.AutosaveEnabled;
        set => _settings.AutosaveEnabled = value;
    }

    public decimal? AutosaveIntervalMinutes
    {
        get => _settings.AutosaveIntervalMinutes;
        set
        {
            if (value is { } minutes) {
                _settings.AutosaveIntervalMinutes = (int)minutes;
            }
        }
    }

    public bool CheckDefinitionUpdatesOnOpen {
        get => _settings.CheckDefinitionUpdatesOnOpen;
        set => _settings.CheckDefinitionUpdatesOnOpen = value;
    }

    public AppUpdateViewModel AppUpdates => _settings.AppUpdates;
    public bool CheckForAppUpdatesOnStartup {
        get => _settings.CheckForAppUpdatesOnStartup;
        set => _settings.CheckForAppUpdatesOnStartup = value;
    }
    public bool InstallAppUpdatesAutomatically {
        get => _settings.InstallAppUpdatesAutomatically;
        set => _settings.InstallAppUpdatesAutomatically = value;
    }
    public bool ShowItemNames {
        get => _settings.ShowItemNames;
        set => _settings.ShowItemNames = value;
    }

    public bool ShowGrid
    {
        get => _settings.ShowGrid;
        set => _settings.ShowGrid = value;
    }

    public bool SnapToGrid
    {
        get => _settings.SnapToGrid;
        set => _settings.SnapToGrid = value;
    }

    public double GridStrengthPercent
    {
        get => Math.Round(_settings.GridStrength * 100);
        set => _settings.GridStrength = value / 100;
    }

    public decimal? GridStrengthPercentInput {
        get => (decimal)GridStrengthPercent;
        set {
            if (value is { } percent) GridStrengthPercent = (double)Math.Round(percent);
        }
    }

    public bool ShowMajorGridLines
    {
        get => _settings.ShowMajorGridLines;
        set => _settings.ShowMajorGridLines = value;
    }

    public ConnectionStyle ConnectionStyle
    {
        get => _settings.ConnectionStyle;
        set => _settings.ConnectionStyle = value;
    }

    public ConnectionBundling ConnectionBundling
    {
        get => _settings.ConnectionBundling;
        set => _settings.ConnectionBundling = value;
    }

    public bool IsConnectionBundlingAvailable => ConnectionStyle == ConnectionStyle.AutoRoutedOrthogonal;

    public ConnectionColorMode ConnectionColorMode
    {
        get => _settings.ConnectionColorMode;
        set => _settings.ConnectionColorMode = value;
    }

    public bool ShowPosition
    {
        get => _settings.ShowPosition;
        set => _settings.ShowPosition = value;
    }

    public bool ShowCells
    {
        get => _settings.ShowCells;
        set => _settings.ShowCells = value;
    }
    public NodeOrientation DefaultNodeOrientation
    {
        get => _settings.DefaultNodeOrientation;
        set => _settings.DefaultNodeOrientation = value;
    }
    public bool DefaultNodeMirror
    {
        get => _settings.DefaultNodeMirror;
        set => _settings.DefaultNodeMirror = value;
    }

    public void Dispose() {
        _settings.PreferencesChanged -= OnPreferencesChanged;
        Shortcuts.Dispose();
        Sources.Dispose();
    }

    partial void OnSelectedPageChanged(int value) => Shortcuts.CancelCapture();

    private void OnPreferencesChanged() => OnPropertyChanged(string.Empty);
}
