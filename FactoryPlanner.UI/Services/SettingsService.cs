using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FactoryPlanner.UI.Services;

public sealed class SettingsService {
    private static readonly JsonSerializerOptions SerializerOptions = new() {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FactoryPlanner",
        "settings.json"
    );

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

    public SettingsService() {
        _settings = Load();
    }

    private SettingsData Load() {
        try {
            if (!File.Exists(_settingsPath)) {
                return new SettingsData();
            }

            var settings = JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(_settingsPath), SerializerOptions);

            return settings != null && Enum.IsDefined(settings.Appearance) ? settings : new SettingsData();
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException) {
            Trace.TraceWarning("Unable to load settings: {0}", exception.Message);

            return new SettingsData();
        }
    }

    private void Save() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(_settings, SerializerOptions));
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            Trace.TraceWarning("Unable to save settings: {0}", exception.Message);
        }
    }

    private sealed record SettingsData(AppearanceMode Appearance = AppearanceMode.Auto);
}
