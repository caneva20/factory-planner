using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public sealed record CreateFactoryResult(string Path, string Name, GameReference Game);

public partial class CreateFactoryPanel : UserControl {
    private readonly string _path;
    private readonly IReadOnlyList<SupportedGameMetadata> _supportedGames;

    public event Action<CreateFactoryResult>? CreateRequested;
    public event Action? CancelRequested;

    public CreateFactoryPanel(string path, IReadOnlyList<SupportedGameMetadata> games) {
        InitializeComponent();

        _path = path;
        FolderPathText.Text = path;
        _supportedGames = games;
        var gameChoices = games
            .Select(game => new GameChoice(game.Game.GameId, game.GameName))
            .DistinctBy(game => game.Id)
            .ToArray();

        GameInput.ItemsSource = gameChoices;
        SelectOnlyChoice(GameInput, gameChoices.Length);
    }

    private void OnGameSelectionChanged(object? sender, SelectionChangedEventArgs e) {
        VersionInput.SelectedItem = null;
        VersionInput.ItemsSource = null;
        VersionInput.IsEnabled = false;
        ClearVariants();

        if (GameInput.SelectedItem is not GameChoice game) {
            return;
        }

        var versionChoices = _supportedGames
            .Where(metadata => metadata.Game.GameId == game.Id)
            .Select(metadata => new VersionChoice(metadata.Game.VersionId, metadata.VersionName))
            .DistinctBy(version => version.Id)
            .ToArray();

        VersionInput.ItemsSource = versionChoices;
        VersionInput.IsEnabled = true;
        SelectOnlyChoice(VersionInput, versionChoices.Length);
    }

    private void OnVersionSelectionChanged(object? sender, SelectionChangedEventArgs e) {
        ClearVariants();

        if (GameInput.SelectedItem is not GameChoice game
            || VersionInput.SelectedItem is not VersionChoice version
           ) {
            return;
        }

        var variantChoices = _supportedGames
            .Where(metadata => metadata.Game.GameId == game.Id
                               && metadata.Game.VersionId == version.Id)
            .Select(metadata => new VariantChoice(metadata, metadata.VariantName))
            .ToArray();

        VariantInput.ItemsSource = variantChoices;
        VariantInput.IsEnabled = true;
        SelectOnlyChoice(VariantInput, variantChoices.Length);
    }

    private void ClearVariants() {
        VariantInput.SelectedItem = null;
        VariantInput.ItemsSource = null;
        VariantInput.IsEnabled = false;
    }

    private void OnCreateClick(object? sender, RoutedEventArgs e) {
        ClearValidation();
        var name = FactoryNameInput.Text?.Trim();

        if (string.IsNullOrEmpty(name)) {
            FactoryNameField.ValidationMessage = "Enter a factory name.";
            return;
        }

        if (GameInput.SelectedItem is not GameChoice) {
            GameField.ValidationMessage = "Select a game.";
            return;
        }

        if (VersionInput.SelectedItem is not VersionChoice) {
            VersionField.ValidationMessage = "Select a version.";
            return;
        }

        if (VariantInput.SelectedItem is not VariantChoice variant) {
            VariantField.ValidationMessage = "Select a variant.";
            return;
        }

        CreateRequested?.Invoke(new CreateFactoryResult(_path, name, variant.Metadata.Game));
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        CancelRequested?.Invoke();
    }

    private void ClearValidation() {
        FactoryNameField.ValidationMessage = string.Empty;
        GameField.ValidationMessage = string.Empty;
        VersionField.ValidationMessage = string.Empty;
        VariantField.ValidationMessage = string.Empty;
    }

    private static void SelectOnlyChoice(ComboBox input, int choiceCount) {
        if (choiceCount == 1) {
            input.SelectedIndex = 0;
        }
    }

    private sealed record GameChoice(string Id, string DisplayName) {
        public override string ToString() => DisplayName;
    }

    private sealed record VersionChoice(string Id, string DisplayName) {
        public override string ToString() => DisplayName;
    }

    private sealed record VariantChoice(SupportedGameMetadata Metadata, string DisplayName) {
        public override string ToString() => DisplayName;
    }
}
