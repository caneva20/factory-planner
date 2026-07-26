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

    public string SettingsDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FactoryPlanner"
    );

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

    public SettingsService() {
        _settings = Load();
    }

    private SettingsData Load() {
        try {
            if (!File.Exists(SettingsPath)) {
                return new SettingsData();
            }

            var settings = JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(SettingsPath), SerializerOptions);

            return settings != null
                && Enum.IsDefined(settings.Appearance)
                && Enum.IsDefined(settings.ConnectionStyle)
                    ? settings
                    : new SettingsData();
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException) {
            Trace.TraceWarning("Unable to load settings: {0}", exception.Message);

            return new SettingsData();
        }
    }

    private void Save() {
        try {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(_settings, SerializerOptions));
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            Trace.TraceWarning("Unable to save settings: {0}", exception.Message);
        }
    }

    private sealed record SettingsData(
        AppearanceMode Appearance = AppearanceMode.Auto,
        ConnectionStyle ConnectionStyle = ConnectionStyle.Orthogonal
    );
}
