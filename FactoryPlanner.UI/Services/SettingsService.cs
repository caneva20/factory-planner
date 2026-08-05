using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using FactoryPlanner.Serialization;
using FactoryPlanner.Sessions;

namespace FactoryPlanner.UI.Services;

public sealed class SettingsService {
    public string SettingsDirectory { get; }

    private string SettingsPath => Path.Combine(SettingsDirectory, "settings.json");

    private SettingsData _settings;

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

            _settings = _settings with { Appearance = value };
            Save();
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

            _settings = _settings with { ConnectionStyle = value };
            Save();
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

            _settings = _settings with { AutosaveEnabled = value };
            Save();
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

            _settings = _settings with { AutosaveIntervalMinutes = value };
            Save();
        }
    }

    public AutosaveOptions AutosaveOptions => new(AutosaveEnabled, AutosaveIntervalMinutes);

    public IReadOnlyList<RecentFactory> RecentFactories => _settings.RecentFactories;

    public SettingsService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FactoryPlanner"
    )) { }

    public SettingsService(string settingsDirectory) {
        SettingsDirectory = settingsDirectory;
        _settings = Load();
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

    private void Save() {
        try {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(SettingsPath, JsonSerialization.Serialize(_settings));
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            Trace.TraceWarning("Unable to save settings: {0}", exception.Message);
        }
    }

    private sealed record SettingsData {
        public AppearanceMode Appearance { get; init; } = AppearanceMode.Auto;
        public ConnectionStyle ConnectionStyle { get; init; } = ConnectionStyle.Orthogonal;
        public bool AutosaveEnabled { get; init; } = true;
        public int AutosaveIntervalMinutes { get; init; } = AutosaveOptions.DefaultIntervalMinutes;
        public IReadOnlyList<RecentFactory> RecentFactories { get; init; } = [];
    }
}
