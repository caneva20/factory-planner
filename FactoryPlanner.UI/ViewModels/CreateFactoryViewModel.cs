using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactoryPlanner.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.ViewModels;

public sealed record CreateFactoryResult(string Path, string Name, GameReference Game);

public sealed record GameChoice(string Id, string DisplayName) {
    public override string ToString() => DisplayName;
}

public sealed record VersionChoice(string Id, string DisplayName) {
    public override string ToString() => DisplayName;
}

public sealed record VariantChoice(SupportedGameMetadata Metadata, string DisplayName) {
    public override string ToString() => DisplayName;
}

public sealed partial class CreateFactoryViewModel : ViewModelBase {
    private readonly IReadOnlyList<SupportedGameMetadata> _supportedGames;
    private readonly Func<CreateFactoryResult, Task> _create;
    private readonly Action _cancel;

    public CreateFactoryViewModel(
        string folderPath,
        IReadOnlyList<SupportedGameMetadata> supportedGames,
        Func<CreateFactoryResult, Task> create,
        Action cancel
    ) {
        FolderPath = folderPath;
        _supportedGames = supportedGames;
        _create = create;
        _cancel = cancel;

        GameChoices = supportedGames
            .Select(game => new GameChoice(game.Game.GameId, game.GameName))
            .DistinctBy(game => game.Id)
            .ToArray();
        SelectedGame = OnlyChoice(GameChoices);
    }

    public string FolderPath { get; }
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
            : _supportedGames
                .Where(metadata => metadata.Game.GameId == value.Id)
                .Select(metadata => new VersionChoice(metadata.Game.VersionId, metadata.VersionName))
                .DistinctBy(version => version.Id)
                .ToArray();
        SelectedVersion = OnlyChoice(VersionChoices);
    }

    partial void OnSelectedVersionChanged(VersionChoice? value) {
        SelectedVariant = null;
        VariantChoices = SelectedGame is not { } game || value == null
            ? []
            : _supportedGames
                .Where(metadata => metadata.Game.GameId == game.Id
                                   && metadata.Game.VersionId == value.Id)
                .Select(metadata => new VariantChoice(metadata, metadata.VariantName))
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

        return _create(new CreateFactoryResult(FolderPath, name, variant.Metadata.Game));
    }

    [RelayCommand]
    private void Cancel() => _cancel();

    private static T? OnlyChoice<T>(IReadOnlyList<T> choices) where T : class {
        return choices.Count == 1 ? choices[0] : null;
    }
}
