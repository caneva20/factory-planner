using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed record CreateFactoryResult(string Path, string Name, GameOffering Offering);

public abstract record CreateFactoryOutcome;

public sealed record FactoryCreated(CreateFactoryResult Request, WorkspaceSession Workspace) : CreateFactoryOutcome;

public sealed record MoreGamesRequested : CreateFactoryOutcome;

public sealed record GameChoice(string Id, string DisplayName) {
    public override string ToString() => DisplayName;
}

public sealed record VersionChoice(string Id, string DisplayName) {
    public override string ToString() => DisplayName;
}

public sealed record VariantChoice(GameOffering Offering, string DisplayName) {
    public override string ToString() => DisplayName;
}

public sealed partial class CreateFactoryViewModel : ViewModelBase {
    private readonly IReadOnlyList<GameOffering> _offerings;
    private readonly Func<CreateFactoryResult, Task<WorkspaceSession>> _create;
    private readonly Func<string, Task<string?>> _selectFolder;
    private readonly Func<string, bool> _isLocationAvailable;

    /// <summary>Raised once the factory exists or the user asks for more games. The dialog closes with the outcome.</summary>
    public event Action<CreateFactoryOutcome>? Completed;

    public CreateFactoryViewModel(
        IReadOnlyList<GameOffering> offerings,
        string parentFolder,
        GameReference? lastGame,
        string? lastRepositoryId,
        string repositoryNotice,
        Func<CreateFactoryResult, Task<WorkspaceSession>> create,
        Func<string, Task<string?>> selectFolder,
        Func<string, bool> isLocationAvailable
    ) {
        _offerings = offerings;
        _create = create;
        _selectFolder = selectFolder;
        _isLocationAvailable = isLocationAvailable;
        RepositoryNotice = repositoryNotice;
        ParentFolder = parentFolder;
        GameChoices = offerings
            .Select(offering => new GameChoice(offering.Game.GameId, offering.Metadata.GameName))
            .DistinctBy(game => game.Id)
            .ToArray();
        SelectedGame = OnlyChoice(GameChoices);
        SelectLastOffering(offerings, lastGame, lastRepositoryId);
    }

    /// <summary>Tells the user that some configured repositories could not be read. Empty when all were.</summary>
    public string RepositoryNotice { get; }
    public bool HasRepositoryNotice => RepositoryNotice.Length > 0;
    public IReadOnlyList<GameChoice> GameChoices { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FolderPath))]
    public partial string FactoryName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVersionEnabled))]
    public partial GameChoice? SelectedGame { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<VersionChoice> VersionChoices { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVariantEnabled))]
    public partial VersionChoice? SelectedVersion { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<VariantChoice> VariantChoices { get; private set; } = [];

    [ObservableProperty]
    public partial VariantChoice? SelectedVariant { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FolderPath))]
    public partial string ParentFolder { get; private set; }

    [ObservableProperty]
    public partial string FactoryNameError { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GameError { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string VersionError { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string VariantError { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string LocationError { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCreateError))]
    public partial string CreateError { get; private set; } = string.Empty;

    public bool IsVersionEnabled => SelectedGame != null;
    public bool IsVariantEnabled => SelectedVersion != null;

    public bool HasCreateError => CreateError.Length > 0;

    /// <summary>The folder the factory is created in, named after the factory.</summary>
    public string FolderPath => Path.Combine(ParentFolder, FactoryFolderName.From(FactoryName));

    partial void OnFactoryNameChanged(string value) {
        FactoryNameError = string.Empty;
        UpdateLocationError();
    }

    partial void OnParentFolderChanged(string value) => UpdateLocationError();

    partial void OnSelectedGameChanged(GameChoice? value) {
        GameError = string.Empty;
        SelectedVersion = null;
        VersionChoices = value == null
            ? []
            : _offerings
                .Where(offering => offering.Game.GameId == value.Id)
                .Select(offering => new VersionChoice(offering.Game.VersionId, offering.Metadata.VersionName))
                .DistinctBy(version => version.Id)
                .ToArray();
        SelectedVersion = OnlyChoice(VersionChoices);
    }

    partial void OnSelectedVersionChanged(VersionChoice? value) {
        VersionError = string.Empty;
        SelectedVariant = null;
        VariantChoices = SelectedGame is not { } game || value == null
            ? []
            : _offerings
                .Where(offering => offering.Game.GameId == game.Id && offering.Game.VersionId == value.Id)
                .Select(offering => new VariantChoice(offering, VariantLabel(offering)))
                .ToArray();
        SelectedVariant = OnlyChoice(VariantChoices);
    }

    partial void OnSelectedVariantChanged(VariantChoice? value) => VariantError = string.Empty;

    [RelayCommand]
    private async Task Create() {
        CreateError = string.Empty;
        var name = FactoryName.Trim();
        FactoryNameError = name.Length == 0 ? "Enter a factory name."
            : FactoryFolderName.From(name).Length == 0 ? "This name can't be used as a folder name."
            : string.Empty;
        GameError = SelectedGame == null ? "Select a game." : string.Empty;
        VersionError = SelectedGame != null && SelectedVersion == null ? "Select a version." : string.Empty;
        VariantError = SelectedVersion != null && SelectedVariant == null ? "Select a variant." : string.Empty;
        UpdateLocationError();

        if (FactoryNameError.Length > 0 || GameError.Length > 0 || VersionError.Length > 0
            || VariantError.Length > 0 || LocationError.Length > 0 || SelectedVariant is not { } variant) {
            return;
        }

        var request = new CreateFactoryResult(FolderPath, name, variant.Offering);

        try {
            var workspace = await _create(request);
            Completed?.Invoke(new FactoryCreated(request, workspace));
        } catch (Exception exception) when (WorkspaceOperationErrors.IsExpected(exception)) {
            CreateError = exception.Message;
        }
    }

    [RelayCommand]
    private async Task ChangeLocation() {
        if (await _selectFolder("Choose Factory Location") is { } folder) {
            ParentFolder = folder;
        }
    }

    [RelayCommand]
    private void GetMoreGames() => Completed?.Invoke(new MoreGamesRequested());

    private void UpdateLocationError() {
        var isNamed = FactoryFolderName.From(FactoryName).Length > 0;

        LocationError = isNamed && !_isLocationAvailable(FolderPath)
            ? "This folder already exists and is not empty."
            : string.Empty;
    }

    private void SelectLastOffering(IReadOnlyList<GameOffering> offerings, GameReference? lastGame, string? lastRepositoryId) {
        var last = offerings.FirstOrDefault(offering => offering.Game == lastGame && offering.RepositoryId == lastRepositoryId)
                   ?? offerings.FirstOrDefault(offering => offering.Game == lastGame);

        if (last == null) {
            return;
        }

        SelectedGame = GameChoices.Single(game => game.Id == last.Game.GameId);
        SelectedVersion = VersionChoices.Single(version => version.Id == last.Game.VersionId);
        SelectedVariant = VariantChoices.Single(variant => variant.Offering == last);
    }

    /// <summary>Names the repository only when more than one offers the same game, version and variant.</summary>
    private string VariantLabel(GameOffering offering) {
        return _offerings.Count(other => other.Game == offering.Game) > 1
            ? $"{offering.Metadata.VariantName} ({offering.RepositoryName})"
            : offering.Metadata.VariantName;
    }

    private static T? OnlyChoice<T>(IReadOnlyList<T> choices) where T : class {
        return choices.Count == 1 ? choices[0] : null;
    }
}
