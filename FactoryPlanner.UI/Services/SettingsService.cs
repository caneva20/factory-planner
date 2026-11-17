using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Models;
using FactoryPlanner.Serialization;
using FactoryPlanner.Sessions;

namespace FactoryPlanner.UI.Services;

public sealed class SettingsService {
    public string SettingsDirectory { get; }

    private string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    private SettingsData _settings;

    /// <summary>Raised after an appearance, autosave, grid, connection or status-readout preference changes.</summary>
    public event Action? PreferencesChanged;

    public AppearanceMode Appearance
    {
        get => _settings.Appearance;
        set
        {
            if (!Enum.IsDefined(value)) {
                throw new ArgumentOutOfRangeException(nameof(value), value, null);
            }

            if (_settings.Appearance == value) {
                return;
            }

            UpdatePreference(_settings with { Appearance = value });
        }
    }

    public ConnectionStyle ConnectionStyle
    {
        get => _settings.ConnectionStyle;
        set
        {
            if (!Enum.IsDefined(value)) {
                throw new ArgumentOutOfRangeException(nameof(value), value, null);
            }

            if (_settings.ConnectionStyle == value) {
                return;
            }

            UpdatePreference(_settings with { ConnectionStyle = value });
        }
    }

    public ConnectionBundling ConnectionBundling
    {
        get => _settings.ConnectionBundling;
        set
        {
            if (!Enum.IsDefined(value)) {
                throw new ArgumentOutOfRangeException(nameof(value), value, null);
            }

            if (_settings.ConnectionBundling == value) {
                return;
            }

            UpdatePreference(_settings with { ConnectionBundling = value });
        }
    }

    public ConnectionColorMode ConnectionColorMode
    {
        get => _settings.ConnectionColorMode;
        set
        {
            if (!Enum.IsDefined(value)) {
                throw new ArgumentOutOfRangeException(nameof(value), value, null);
            }

            if (_settings.ConnectionColorMode == value) {
                return;
            }

            UpdatePreference(_settings with { ConnectionColorMode = value });
        }
    }

    public double GridStrength
    {
        get => _settings.GridStrength;
        set
        {
            if (!double.IsFinite(value) || value < 0 || value > 1) {
                throw new ArgumentOutOfRangeException(nameof(value), value, null);
            }

            if (_settings.GridStrength == value) return;
            UpdatePreference(_settings with { GridStrength = value });
        }
    }

    public bool ShowMajorGridLines
    {
        get => _settings.ShowMajorGridLines;
        set
        {
            if (_settings.ShowMajorGridLines == value) return;
            UpdatePreference(_settings with { ShowMajorGridLines = value });
        }
    }

    public bool ShowGrid
    {
        get => _settings.ShowGrid;
        set
        {
            if (_settings.ShowGrid == value) return;
            UpdatePreference(_settings with { ShowGrid = value });
        }
    }

    public bool SnapToGrid
    {
        get => _settings.SnapToGrid;
        set
        {
            if (_settings.SnapToGrid == value) return;
            UpdatePreference(_settings with { SnapToGrid = value });
        }
    }

    public bool ShowPosition
    {
        get => _settings.ShowPosition;
        set
        {
            if (_settings.ShowPosition == value) return;
            UpdatePreference(_settings with { ShowPosition = value });
        }
    }

    public bool ShowCells
    {
        get => _settings.ShowCells;
        set
        {
            if (_settings.ShowCells == value) return;
            UpdatePreference(_settings with { ShowCells = value });
        }
    }

    /// <summary>The orientation given to nodes created in the editor. Only the two natural
    /// orientations are offerable; the rotated ones stay reachable through rotation.</summary>
    public NodeOrientation DefaultNodeOrientation
    {
        get => _settings.DefaultNodeOrientation;
        set
        {
            if (value is not (NodeOrientation.Horizontal or NodeOrientation.Vertical)) {
                throw new ArgumentOutOfRangeException(nameof(value), value, null);
            }
            if (_settings.DefaultNodeOrientation == value) return;
            UpdatePreference(_settings with { DefaultNodeOrientation = value });
        }
    }
    public bool DefaultNodeMirror
    {
        get => _settings.DefaultNodeMirror;
        set
        {
            if (_settings.DefaultNodeMirror == value) return;
            UpdatePreference(_settings with { DefaultNodeMirror = value });
        }
    }

    public bool AutosaveEnabled
    {
        get => _settings.AutosaveEnabled;
        set
        {
            if (_settings.AutosaveEnabled == value) {
                return;
            }

            UpdatePreference(_settings with { AutosaveEnabled = value });
        }
    }

    public int AutosaveIntervalMinutes
    {
        get => _settings.AutosaveIntervalMinutes;
        set
        {
            _ = new AutosaveOptions(true, value);

            if (_settings.AutosaveIntervalMinutes == value) {
                return;
            }

            UpdatePreference(_settings with { AutosaveIntervalMinutes = value });
        }
    }

    public AutosaveOptions AutosaveOptions => new(AutosaveEnabled, AutosaveIntervalMinutes);

    public bool CheckDefinitionUpdatesOnOpen {
        get => _settings.CheckDefinitionUpdatesOnOpen;
        set {
            if (_settings.CheckDefinitionUpdatesOnOpen == value) {
                return;
            }

            UpdatePreference(_settings with { CheckDefinitionUpdatesOnOpen = value });
        }
    }

    public IReadOnlyList<RecentFactory> RecentFactories => _settings.RecentFactories;

    public IReadOnlyList<string> Repositories => _settings.Repositories;

    /// <exception cref="InvalidDataException">The location is not a valid URL or path.</exception>
    /// <returns>False when the repository is already configured.</returns>
    public bool AddRepository(string location) {
        location = location.Trim();
        var resolved = LocationResolver.FromUserInput(location);

        if (_settings.Repositories.Any(existing => existing == location || TryResolve(existing) == resolved)) {
            return false;
        }

        _settings = _settings with { Repositories = [.. _settings.Repositories, location] };
        Save();

        return true;
    }

    public void RemoveRepository(string location) {
        _settings = _settings with { Repositories = _settings.Repositories.Where(existing => existing != location).ToArray() };
        Save();
    }

    public void ResetRepositories() {
        _settings = _settings with { Repositories = SettingsData.DefaultRepositories };
        Save();
    }

    public SettingsService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FactoryPlanner"
    )) { }

    public SettingsService(string settingsDirectory) {
        SettingsDirectory = settingsDirectory;
        _settings = Load();
        Keybindings = new KeybindingService(_settings.Keybindings, SaveKeybindings);
        IconPacks = new IconPackLibrary(
            new IconPackClient(new ContentReader(IconPackHttpClient)),
            new FileIconPackStore(Path.Combine(SettingsDirectory, "icon-packs"))
        );
    }

    public KeybindingService Keybindings { get; }
    public IconPackLibrary IconPacks { get; }
    private static readonly System.Net.Http.HttpClient IconPackHttpClient = new();

    private void SaveKeybindings(IReadOnlyDictionary<string, string> overrides) {
        _settings = _settings with { Keybindings = overrides };
        Save();
    }

    public void RecordRecentFactory(string path, string name) {
        _settings = _settings with {
            RecentFactories = RecentFactoryHistory.Record(
                _settings.RecentFactories,
                path,
                name,
                DateTimeOffset.UtcNow
            )
        };

        Save();
    }

    public void ForgetRecentFactory(string path) {
        _settings = _settings with {
            RecentFactories = RecentFactoryHistory.Forget(_settings.RecentFactories, path)
        };

        Save();
    }

    private SettingsData Load() {
        try {
            if (!File.Exists(SettingsPath)) {
                return new SettingsData();
            }

            var settings = JsonSerialization.DeserializeOrNull<SettingsData>(
                File.ReadAllText(SettingsPath)
            );

            if (settings == null
                || !Enum.IsDefined(settings.Appearance)
                || !Enum.IsDefined(settings.ConnectionStyle)
                || !Enum.IsDefined(settings.ConnectionColorMode)
                || !Enum.IsDefined(settings.ConnectionBundling)
                || settings.DefaultNodeOrientation is not (NodeOrientation.Horizontal or NodeOrientation.Vertical)
                || !double.IsFinite(settings.GridStrength)
                || settings.GridStrength < 0 || settings.GridStrength > 1
                || settings.AutosaveIntervalMinutes <= 0
               ) {
                return new SettingsData();
            }

            return settings with {
                RecentFactories = RecentFactoryHistory.Normalize(settings.RecentFactories),
                Repositories = NormalizeRepositories(settings.Repositories)
            };
        } catch (Exception exception) when (exception is IOException
                                                or UnauthorizedAccessException
                                                or JsonException
                                                or ArgumentException) {
            Trace.TraceWarning("Unable to load settings: {0}", exception.Message);

            return new SettingsData();
        }
    }

    private static Uri? TryResolve(string location) {
        try {
            return LocationResolver.FromUserInput(location);
        } catch (InvalidDataException) {
            return null;
        }
    }

    private static IReadOnlyList<string> NormalizeRepositories(IReadOnlyList<string>? repositories) {
        return repositories?
                   .Where(location => !string.IsNullOrWhiteSpace(location))
                   .Select(location => location.Trim())
                   .Distinct()
                   .ToArray()
               ?? SettingsData.DefaultRepositories;
    }

    private void UpdatePreference(SettingsData updated) {
        _settings = updated;
        Save();
        PreferencesChanged?.Invoke();
    }

    private void Save() {
        try {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(SettingsPath, JsonSerialization.Serialize(_settings));
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            Trace.TraceWarning("Unable to save settings: {0}", exception.Message);
        }
    }

    public bool ShowItemNames {
        get => _settings.ShowItemNames;
        set {
            if (_settings.ShowItemNames == value) return;
            UpdatePreference(_settings with { ShowItemNames = value });
        }
    }

    private sealed record SettingsData {
        public bool ShowItemNames { get; init; } = true;
        public AppearanceMode Appearance { get; init; } = AppearanceMode.Auto;
        public ConnectionStyle ConnectionStyle { get; init; } = ConnectionStyle.AutoRoutedOrthogonal;
        public ConnectionColorMode ConnectionColorMode { get; init; } = ConnectionColorMode.Palette;
        public ConnectionBundling ConnectionBundling { get; init; } = ConnectionBundling.Spread;
        public double GridStrength { get; init; } = EditorConstants.DefaultGridStrength;
        public bool ShowMajorGridLines { get; init; } = true;
        public bool ShowGrid { get; init; } = true;
        public bool SnapToGrid { get; init; } = true;
        public bool ShowPosition { get; init; } = true;
        public bool ShowCells { get; init; } = true;
        public NodeOrientation DefaultNodeOrientation { get; init; } = NodeOrientation.Horizontal;
        public bool DefaultNodeMirror { get; init; }
        public bool AutosaveEnabled { get; init; } = true;
        public int AutosaveIntervalMinutes { get; init; } = AutosaveOptions.DefaultIntervalMinutes;
        public bool CheckDefinitionUpdatesOnOpen { get; init; }
        public IReadOnlyList<RecentFactory> RecentFactories { get; init; } = [];
        public IReadOnlyList<string> Repositories { get; init; } = DefaultRepositories;
        public IReadOnlyDictionary<string, string> Keybindings { get; init; } = new Dictionary<string, string>();

        public static IReadOnlyList<string> DefaultRepositories { get; } = [DefaultRepository.IndexLocation];
    }
}
