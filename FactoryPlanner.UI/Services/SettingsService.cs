using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Installation;
using FactoryPlanner.Sources;
using FactoryPlanner.Models;
using FactoryPlanner.Serialization;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Services;

public sealed class SettingsService : IAppUpdatePreferences {
    public string SettingsDirectory { get; }

    private string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    private SettingsData _settings;
    private readonly FileInstallStore _installStore;
    private IReadOnlyList<InstallRecord> _installed;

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

    public bool CheckForAppUpdatesOnStartup {
        get => _settings.CheckForAppUpdatesOnStartup;
        set {
            if (_settings.CheckForAppUpdatesOnStartup == value) return;
            UpdatePreference(_settings with { CheckForAppUpdatesOnStartup = value });
        }
    }

    public bool InstallAppUpdatesAutomatically {
        get => _settings.InstallAppUpdatesAutomatically;
        set {
            if (_settings.InstallAppUpdatesAutomatically == value) return;
            UpdatePreference(_settings with { InstallAppUpdatesAutomatically = value });
        }
    }

    public bool AutoUpdateOfferPending {
        get => _settings.AutoUpdateOfferPending;
        set {
            if (_settings.AutoUpdateOfferPending == value) return;
            UpdatePreference(_settings with { AutoUpdateOfferPending = value });
        }
    }

    public bool AutoUpdateOfferAnswered {
        get => _settings.AutoUpdateOfferAnswered;
        set {
            if (_settings.AutoUpdateOfferAnswered == value) return;
            UpdatePreference(_settings with { AutoUpdateOfferAnswered = value });
        }
    }

    public IReadOnlyList<RecentFactory> RecentFactories => _settings.RecentFactories;

    /// <summary>The folder that holds the last created factory, or <c>Documents/Factory Planner</c> before the first one.</summary>
    public string FactoryParentFolder => _settings.LastFactoryParentFolder ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "Factory Planner"
    );

    public GameReference? LastFactoryGame => _settings.LastFactoryGame;

    /// <summary>The repository that supplied <see cref="LastFactoryGame"/>.</summary>
    public string? LastFactoryRepositoryId => _settings.LastFactoryRepositoryId;

    public SettingsService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FactoryPlanner"
    )) { }

    public SettingsService(string settingsDirectory) {
        SettingsDirectory = settingsDirectory;
        _settings = Load();
        _installStore = new FileInstallStore(Path.Combine(SettingsDirectory, "installs.json"));
        try {
            _installed = _installStore.Load();
        } catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException
        ) {
            _installed = [];
        }
        Keybindings = new KeybindingService(_settings.Keybindings, SaveKeybindings);
        AppUpdates = CreateAppUpdates(this);
        Sources = new SourceLibrary(
            new ContentReader(SourceHttpClient),
            new FileSourceStore(Path.Combine(SettingsDirectory, "sources.json")),
            new FileIconPackStore(Path.Combine(SettingsDirectory, "icon-packs")),
            [DefaultRepository.IndexLocation]
        );
    }

    public KeybindingService Keybindings { get; }
    public SourceLibrary Sources { get; }
    public AppUpdateViewModel AppUpdates { get; internal set; }
    public string LocalSourcesDirectory => Path.Combine(SettingsDirectory, "local-sources");

    /// <summary>Raised after an install record is added or removed.</summary>
    public event Action? InstallsChanged;

    public bool IsInstallRecorded(string gameId) => _installed.Any(record => record.GameId == gameId);

    /// <summary>The drop folder plus the watch folders of installed extractors, read from the default source's catalog.</summary>
    public IReadOnlyList<string> DiscoveryFolders => [
        LocalSourcesDirectory,
        .. ExtractorCatalog
            .Where(catalog => IsInstallRecorded(catalog.Extractor.GameId))
            .SelectMany(catalog => catalog.Extractor.Watch.FoldersFor(OperatingSystem.IsWindows()))
    ];

    /// <summary>Records the extractor as installed so its watch folders are scanned.</summary>
    public async Task InstallExtractorAsync(string gameId) {
        if (IsInstallRecorded(gameId)) return;
        await ChangeInstallsAsync([.. _installed, new InstallRecord { GameId = gameId }]);
    }

    public InstallRecord? InstallRecordFor(string gameId) => _installed.FirstOrDefault(record => record.GameId == gameId);

    /// <summary>Adds or replaces the install record of the record's game.</summary>
    public Task SaveInstallAsync(InstallRecord record) =>
        ChangeInstallsAsync([.. _installed.Where(existing => existing.GameId != record.GameId), record]);

    public InstallExecutor CreateInstallExecutor() => new(new ContentReader(SourceHttpClient));

    /// <summary>Deletes the install record. Files the extractor wrote stay where they are.</summary>
    public async Task RemoveExtractorAsync(string gameId) {
        if (!IsInstallRecorded(gameId)) return;
        await ChangeInstallsAsync(_installed.Where(record => record.GameId != gameId).ToArray());
    }

    private async Task ChangeInstallsAsync(IReadOnlyList<InstallRecord> records) {
        _installStore.Save(records);
        _installed = records;
        InstallsChanged?.Invoke();
        await RescanSourcesAsync();
    }

    /// <summary>Extractors offered by the default source and by sources the user approved when adding them.</summary>
    public IReadOnlyList<CatalogExtractor> ExtractorCatalog => Sources.ExtractorCatalog();

    public Task<byte[]> ReadCatalogArtAsync(string url, CancellationToken cancellationToken) =>
        new ContentReader(SourceHttpClient).ReadAsync(new Uri(url), MaxCatalogArtBytes, cancellationToken);

    public async Task DiscoverSourcesAsync() {
        try {
            await Sources.DiscoverAsync(DiscoveryFolders);
            if (await RefreshDefaultSourceAsync(CancellationToken.None) is null) {
                await Sources.DiscoverAsync(DiscoveryFolders);
            }
        } catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException
        ) {
            // An unreadable registry is already reported in Sources; other failures leave the previous registrations.
        }
    }

    /// <summary>Picks up extractor exports written while the app runs. Stops when the app exits.</summary>
    public SourceFolderWatcher WatchDiscoveryFolders() {
        Directory.CreateDirectory(LocalSourcesDirectory);
        var watcher = new SourceFolderWatcher(() => DiscoveryFolders, RescanSourcesAsync, TimeSpan.FromSeconds(1));
        Sources.Changed += watcher.Sync;
        InstallsChanged += watcher.Sync;
        watcher.Sync();
        return watcher;
    }

    private async Task RescanSourcesAsync() {
        try {
            await Sources.DiscoverAsync(DiscoveryFolders);
        } catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException
        ) {
            // The previous registrations stay; Reload in Sources reports the failure.
        }
    }

    /// <summary>Refreshes the default source, then rescans. Returns the refresh error, which leaves the cached folders in use.</summary>
    public async Task<string?> ReloadSourcesAsync(CancellationToken cancellationToken) {
        var refreshError = await RefreshDefaultSourceAsync(cancellationToken);
        await Sources.DiscoverAsync(DiscoveryFolders, cancellationToken);
        return refreshError;
    }

    private async Task<string?> RefreshDefaultSourceAsync(CancellationToken cancellationToken) {
        var location = DefaultRepository.IndexLocation;
        if (!Sources.IsRegistered(location)) return null;
        try {
            await Sources.RefreshAsync(location, cancellationToken);
            return null;
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            return exception.Message;
        }
    }
    public IconPackLibrary IconPacks => Sources.IconPacks;
    private const int MaxCatalogArtBytes = 2 * 1024 * 1024;
    private static readonly System.Net.Http.HttpClient SourceHttpClient = CreateSourceHttpClient();

    private static AppUpdateViewModel CreateAppUpdates(IAppUpdatePreferences preferences) {
        var current = AppInstall.CurrentVersion();
        return new AppUpdateViewModel(
            new AppUpdateService(new GitHubReleaseFeed(SourceHttpClient), current, AppInstall.Detect()),
            new VelopackAppUpdateInstaller(current),
            current,
            preferences);
    }

    private static System.Net.Http.HttpClient CreateSourceHttpClient() {
        var client = new System.Net.Http.HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            $"FactoryPlanner/{typeof(SettingsService).Assembly.GetName().Version} (+https://github.com/caneva20/factory-planner)");
        return client;
    }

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

    public void RecordCreatedFactory(string path, string name, GameOffering offering) {
        _settings = _settings with {
            RecentFactories = RecentFactoryHistory.Record(
                _settings.RecentFactories,
                path,
                name,
                DateTimeOffset.UtcNow
            ),
            LastFactoryParentFolder = Path.GetDirectoryName(path) ?? _settings.LastFactoryParentFolder,
            LastFactoryGame = offering.Game,
            LastFactoryRepositoryId = offering.RepositoryId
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
                RecentFactories = RecentFactoryHistory.Normalize(settings.RecentFactories)
            };
        } catch (Exception exception) when (exception is IOException
                                                or UnauthorizedAccessException
                                                or JsonException
                                                or ArgumentException) {
            Trace.TraceWarning("Unable to load settings: {0}", exception.Message);

            return new SettingsData();
        }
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
        public bool CheckForAppUpdatesOnStartup { get; init; } = true;
        public bool InstallAppUpdatesAutomatically { get; init; }
        public bool AutoUpdateOfferPending { get; init; }
        public bool AutoUpdateOfferAnswered { get; init; }
        public IReadOnlyList<RecentFactory> RecentFactories { get; init; } = [];
        public string? LastFactoryParentFolder { get; init; }
        public GameReference? LastFactoryGame { get; init; }
        public string? LastFactoryRepositoryId { get; init; }
        public IReadOnlyDictionary<string, string> Keybindings { get; init; } = new Dictionary<string, string>();

    }
}
