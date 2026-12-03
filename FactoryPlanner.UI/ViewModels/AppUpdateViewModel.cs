using System;
using System.Threading;
using System.Threading.Tasks;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using Velopack;

namespace FactoryPlanner.UI.ViewModels;

public enum AppUpdatePhase {
    Idle,
    UpToDate,
    CheckFailed,
    Staging,
    Staged,
    Available,
    Downloading,
    Ready,
    DownloadFailed
}

/// <summary>The app's update state, shared by the Home notice and the Settings section.</summary>
public sealed partial class AppUpdateViewModel : ViewModelBase {
    private readonly AppUpdateService _service;
    private readonly IAppUpdateInstaller _installer;
    private readonly SemanticVersion _current;
    private readonly IAppUpdatePreferences _preferences;

    public AppUpdateViewModel(
        AppUpdateService service,
        IAppUpdateInstaller installer,
        SemanticVersion current,
        IAppUpdatePreferences preferences
    ) {
        _service = service;
        _installer = installer;
        _current = current;
        _preferences = preferences;
        ShowOffer = preferences.AutoUpdateOfferPending && !preferences.AutoUpdateOfferAnswered;
        CheckCommand = new AsyncRelayCommand(() => CheckAsync(), () => CanCheck);
    }

    public string CurrentVersion => _current.ToString();

    public IAsyncRelayCommand CheckCommand { get; }

    public string CheckButtonText => IsChecking ? "Checking…" : "Check for updates";

    protected override void OnPropertyChanged(PropertyChangedEventArgs e) {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(CanCheck)) CheckCommand.NotifyCanExecuteChanged();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(HasNotice), nameof(NoticeSeverity), nameof(NoticeMessage),
        nameof(ActionText), nameof(CanPerformAction), nameof(CanCheck))]
    public partial AppUpdatePhase Phase { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(NoticeMessage), nameof(ActionText))]
    public partial AvailableUpdate? Update { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoticeMessage), nameof(ActionText))]
    public partial int Progress { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(NoticeMessage))]
    public partial string Error { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(CanCheck), nameof(CheckButtonText))]
    public partial bool IsChecking { get; private set; }

    [ObservableProperty]
    public partial bool ShowOffer { get; private set; }

    public string OfferMessage => $"Updated to {CurrentVersion}. Install future updates automatically?";

    [RelayCommand]
    private void EnableOffer() {
        _preferences.InstallAppUpdatesAutomatically = true;
        AnswerOffer();
    }

    [RelayCommand]
    private void DeclineOffer() => AnswerOffer();

    private void AnswerOffer() {
        _preferences.AutoUpdateOfferPending = false;
        _preferences.AutoUpdateOfferAnswered = true;
        ShowOffer = false;
    }

    public bool CanCheck => !IsChecking
        && Phase is not (AppUpdatePhase.Staging or AppUpdatePhase.Staged or AppUpdatePhase.Downloading or AppUpdatePhase.Ready);

    public string StatusText => IsChecking ? "Checking…" : Phase switch {
        AppUpdatePhase.UpToDate => "Up to date",
        AppUpdatePhase.CheckFailed => "Couldn't check for updates",
        AppUpdatePhase.Idle => string.Empty,
        AppUpdatePhase.Staging => $"Downloading {Update!.Version}",
        AppUpdatePhase.Staged => $"{Update!.Version} installs on next start",
        _ => $"{Update!.Version} available"
    };

    public bool HasNotice => Phase is >= AppUpdatePhase.Available;

    public NoticeSeverity NoticeSeverity => Phase switch {
        AppUpdatePhase.Ready => NoticeSeverity.Success,
        AppUpdatePhase.DownloadFailed => NoticeSeverity.Warning,
        _ => NoticeSeverity.Information
    };

    public string NoticeMessage => Phase switch {
        AppUpdatePhase.Downloading => $"Downloading Factory Planner {Update!.Version}.",
        AppUpdatePhase.Ready => $"Factory Planner {Update!.Version} is ready.",
        AppUpdatePhase.DownloadFailed => $"The update failed: {Error}",
        AppUpdatePhase.Available => $"Factory Planner {Update!.Version} is available.",
        _ => string.Empty
    };

    public string ActionText => Phase switch {
        AppUpdatePhase.Available when Update!.InstallKind == UpdateInstallKind.Manual => "View release",
        AppUpdatePhase.Available => $"Update to {Update!.Version}",
        AppUpdatePhase.Downloading => $"Downloading {Progress}%",
        AppUpdatePhase.Ready => "Restart",
        AppUpdatePhase.DownloadFailed => "Retry",
        _ => string.Empty
    };

    public bool CanPerformAction => HasNotice && Phase != AppUpdatePhase.Downloading;

    public async Task CheckAsync(CancellationToken cancellationToken = default) {
        if (!CanCheck) return;
        IsChecking = true;
        try {
            var update = await _service.CheckAsync(cancellationToken);
            Update = update;
            if (update is null) {
                Phase = AppUpdatePhase.UpToDate;
            } else if (update.InstallKind == UpdateInstallKind.Velopack && _preferences.InstallAppUpdatesAutomatically) {
                Phase = AppUpdatePhase.Staging;
                await StageAsync(update);
            } else {
                Phase = AppUpdatePhase.Available;
            }
        } catch (Exception exception) when (exception is not OperationCanceledException) {
            if (Update is null) Phase = AppUpdatePhase.CheckFailed;
        } finally {
            IsChecking = false;
        }
    }

    /// <summary>The notice's action: open the release page, download, or restart into the update.</summary>
    public async Task PerformActionAsync(Func<string, Task> openLink) {
        if (!CanPerformAction) return;
        switch (Phase) {
            case AppUpdatePhase.Available when Update!.InstallKind == UpdateInstallKind.Manual:
                await openLink(Update.ReleaseUrl);
                break;
            case AppUpdatePhase.Available or AppUpdatePhase.DownloadFailed:
                await DownloadAsync();
                break;
            case AppUpdatePhase.Ready:
                if (!_preferences.InstallAppUpdatesAutomatically && !_preferences.AutoUpdateOfferAnswered) {
                    _preferences.AutoUpdateOfferPending = true;
                }
                _installer.ApplyAndRestart();
                break;
        }
    }

    private async Task StageAsync(AvailableUpdate update) {
        try {
            await _installer.DownloadAsync(update, _ => { }, CancellationToken.None);
            _installer.ApplyOnExit();
            Phase = AppUpdatePhase.Staged;
        } catch (Exception) {
            Phase = AppUpdatePhase.Available;
        }
    }

    private async Task DownloadAsync() {
        Progress = 0;
        Phase = AppUpdatePhase.Downloading;
        try {
            await _installer.DownloadAsync(Update!, percent => Progress = percent, CancellationToken.None);
            Phase = AppUpdatePhase.Ready;
        } catch (Exception exception) {
            Error = exception.Message;
            Phase = AppUpdatePhase.DownloadFailed;
        }
    }
}
