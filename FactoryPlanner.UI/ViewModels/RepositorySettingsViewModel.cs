using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Definitions;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class RepositorySettingsViewModel : ViewModelBase {
    private readonly WorkspaceApplication _workspaceApplication;
    private readonly SettingsService _settingsService;

    public RepositorySettingsViewModel(WorkspaceApplication workspaceApplication, SettingsService settingsService) {
        _workspaceApplication = workspaceApplication;
        _settingsService = settingsService;
    }

    [ObservableProperty]
    public partial IReadOnlyList<RepositoryRowViewModel> Repositories { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarnings))]
    public partial string Warnings { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string NewLocation { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LocationError { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoRepositories))]
    public partial bool IsLoading { get; private set; }

    public bool HasWarnings => Warnings.Length > 0;
    public bool HasNoRepositories => !IsLoading && Repositories.Count == 0;

    partial void OnRepositoriesChanged(IReadOnlyList<RepositoryRowViewModel> value) => OnPropertyChanged(nameof(HasNoRepositories));

    [RelayCommand]
    public async Task Refresh() {
        IsLoading = true;

        try {
            var listing = await _workspaceApplication.ListGamesAsync();

            Repositories = listing.Repositories.Select(repository => new RepositoryRowViewModel(repository, Remove)).ToArray();
            Warnings = string.Join(Environment.NewLine, RepositoryWarnings.Find(listing));
        } finally {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task Add() {
        LocationError = string.Empty;

        if (string.IsNullOrWhiteSpace(NewLocation)) {
            LocationError = "Enter a repository index URL or path.";

            return;
        }

        try {
            if (!_settingsService.AddRepository(NewLocation)) {
                LocationError = "That repository is already configured.";

                return;
            }
        } catch (InvalidDataException exception) {
            LocationError = exception.Message;

            return;
        }

        NewLocation = string.Empty;
        await Refresh();
    }

    [RelayCommand]
    private async Task Reset() {
        _settingsService.ResetRepositories();
        await Refresh();
    }

    private async void Remove(string location) {
        _settingsService.RemoveRepository(location);
        await Refresh();
    }
}
