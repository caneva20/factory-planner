using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Definitions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed record CreateFactoryResult(string Path, string Name, GameOffering Offering);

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
    private readonly Func<CreateFactoryResult, Task> _create;
    private readonly Action _cancel;
    private readonly Action _getMoreGames;

    public CreateFactoryViewModel(
        string folderPath,
        IReadOnlyList<GameOffering> offerings,
        string repositoryNotice,
        Func<CreateFactoryResult, Task> create,
        Action cancel,
        Action getMoreGames
    ) {
        FolderPath = folderPath;
        _offerings = offerings;
        RepositoryNotice = repositoryNotice;
        _create = create;
        _cancel = cancel;
        _getMoreGames = getMoreGames;

        GameChoices = offerings
            .Select(offering => new GameChoice(offering.Game.GameId, offering.Metadata.GameName))
            .DistinctBy(game => game.Id)
            .ToArray();
        SelectedGame = OnlyChoice(GameChoices);
    }

    public string FolderPath { get; }

    /// <summary>Tells the user that some configured repositories could not be read. Empty when all were.</summary>
    public string RepositoryNotice { get; }
    public bool HasRepositoryNotice => RepositoryNotice.Length > 0;
    public IReadOnlyList<GameChoice> GameChoices { get; }

    [ObservableProperty]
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
    public partial string FactoryNameError { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string GameError { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string VersionError { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string VariantError { get; private set; } = string.Empty;

    public bool IsVersionEnabled => SelectedGame != null;
    public bool IsVariantEnabled => SelectedVersion != null;

    partial void OnSelectedGameChanged(GameChoice? value) {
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
        SelectedVariant = null;
        VariantChoices = SelectedGame is not { } game || value == null
            ? []
            : _offerings
                .Where(offering => offering.Game.GameId == game.Id
                                   && offering.Game.VersionId == value.Id)
                .Select(offering => new VariantChoice(offering, VariantLabel(offering)))
                .ToArray();
        SelectedVariant = OnlyChoice(VariantChoices);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Create() {
        FactoryNameError = string.Empty;
        GameError = string.Empty;
        VersionError = string.Empty;
        VariantError = string.Empty;

        var name = FactoryName.Trim();

        if (name.Length == 0) {
            FactoryNameError = "Enter a factory name.";

            return Task.CompletedTask;
        }

        if (SelectedGame == null) {
            GameError = "Select a game.";

            return Task.CompletedTask;
        }

        if (SelectedVersion == null) {
            VersionError = "Select a version.";

            return Task.CompletedTask;
        }

        if (SelectedVariant is not { } variant) {
            VariantError = "Select a variant.";

            return Task.CompletedTask;
        }

        return _create(new CreateFactoryResult(FolderPath, name, variant.Offering));
    }

    [RelayCommand]
    private void Cancel() => _cancel();

    [RelayCommand]
    private void GetMoreGames() => _getMoreGames();

    /// <summary>Names the repository only when more than one offers the same game, version and variant.</summary>
    private string VariantLabel(GameOffering offering) {
        var isDuplicated = _offerings.Count(other => other.Game == offering.Game) > 1;

        return isDuplicated
            ? $"{offering.Metadata.VariantName} ({offering.RepositoryName})"
            : offering.Metadata.VariantName;
    }

    private static T? OnlyChoice<T>(IReadOnlyList<T> choices) where T : class {
        return choices.Count == 1 ? choices[0] : null;
    }
}
