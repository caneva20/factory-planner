using Avalonia.Interactivity;
using FactoryPlanner.Models;
using FactoryPlanner.Services;
using FactoryPlanner.UI.Controls;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Views;

public partial class RetargetFactoryDialog : DialogWindow {
    public RetargetFactoryDialog() {
        InitializeComponent();
    }

    public RetargetFactoryDialog(
        GameReference currentGame,
        IReadOnlyList<SupportedGameMetadata> choices
    ) : this() {
        Title = "Retarget Factory";
        CurrentContextText.Text = $"Current: {FormatGame(currentGame)}";
        var targetChoices = choices.Select(metadata => new TargetChoice(
            metadata.Game,
            $"{metadata.VersionName} / {metadata.VariantName}"
        )).ToArray();
        TargetInput.ItemsSource = targetChoices;

        if (targetChoices.Length == 1) {
            TargetInput.SelectedIndex = 0;
        }
    }

    private void OnContinueClick(object? sender, RoutedEventArgs e) {
        if (TargetInput.SelectedItem is not TargetChoice target) {
            TargetField.ValidationMessage = "Select a version and variant.";

            return;
        }

        Close(target.Game);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(null);
    }

    private static string FormatGame(GameReference game) {
        var metadata = GameCatalog.Default.Find(game);

        return metadata == null
            ? $"{game.VersionId} / {game.VariantId}"
            : $"{metadata.VersionName} / {metadata.VariantName}";
    }

    private sealed record TargetChoice(GameReference Game, string DisplayName) {
        public override string ToString() => DisplayName;
    }
}
