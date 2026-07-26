using Avalonia;
using Avalonia.Styling;
using System;

namespace FactoryPlanner.UI.Services;

public enum AppearanceMode {
    Auto,
    Light,
    Dark
}

public sealed class AppearanceService {
    private readonly SettingsService _settingsService;

    public AppearanceMode CurrentMode => _settingsService.Appearance;

    public AppearanceService(SettingsService settingsService) {
        _settingsService = settingsService;
    }

    public void ApplyCurrentMode() {
        if (Application.Current != null) {
            Application.Current.RequestedThemeVariant = ToThemeVariant(CurrentMode);
        }
    }

    public void SetMode(AppearanceMode mode) {
        if (CurrentMode == mode) {
            return;
        }

        _settingsService.Appearance = mode;
        ApplyCurrentMode();
    }

    private static ThemeVariant ToThemeVariant(AppearanceMode mode) {
        return mode switch {
            AppearanceMode.Auto => ThemeVariant.Default,
            AppearanceMode.Light => ThemeVariant.Light,
            AppearanceMode.Dark => ThemeVariant.Dark,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
        };
    }
}
