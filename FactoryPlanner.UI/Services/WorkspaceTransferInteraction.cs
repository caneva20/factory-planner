using Avalonia.Controls;
using Avalonia.Platform.Storage;
using FactoryPlanner.Models;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Views;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

internal sealed class WorkspaceTransferInteraction : IWorkspaceTransferInteraction {
    private static readonly FilePickerFileType PlanFileType = new("Factory Planner Plan") {
        Patterns = ["*.json"]
    };

    public async Task<string?> SelectPlanToImport(Control source) {
        var files = await GetStorageProvider(source).OpenFilePickerAsync(new FilePickerOpenOptions {
            Title = "Import Plan",
            AllowMultiple = false,
            FileTypeFilter = [PlanFileType]
        });

        return files.Count == 0 ? null : GetLocalPath(files[0], "plan file");
    }

    public async Task<string?> SelectPlanExportDestination(Control source, string suggestedFileName) {
        var file = await GetStorageProvider(source).SaveFilePickerAsync(new FilePickerSaveOptions {
            Title = "Export Plan",
            SuggestedFileName = SanitizeFileName(suggestedFileName),
            DefaultExtension = "json",
            FileTypeChoices = [PlanFileType]
        });

        return file == null ? null : GetLocalPath(file, "export destination");
    }

    public async Task<string?> SelectSourceFactory(Control source) {
        var folders = await GetStorageProvider(source).OpenFolderPickerAsync(new FolderPickerOpenOptions {
            Title = "Import Plans From Factory",
            AllowMultiple = false
        });

        return folders.Count == 0 ? null : GetLocalPath(folders[0], "source factory");
    }

    public async Task<string?> SelectFactoryDestination(Control source, string title) {
        var folders = await GetStorageProvider(source).OpenFolderPickerAsync(new FolderPickerOpenOptions {
            Title = title,
            AllowMultiple = false
        });

        return folders.Count == 0 ? null : GetLocalPath(folders[0], "factory destination");
    }

    public Task<GameReference?> SelectRetargetGame(Control source, GameReference currentGame) {
        var choices = GameCatalog.Default.SupportedGames
            .Where(metadata => metadata.Game.GameId == currentGame.GameId && metadata.Game != currentGame)
            .ToArray();

        if (choices.Length == 0) {
            throw new InvalidOperationException("No other supported version or variant is available for this game.");
        }

        return DialogService.Show<GameReference?>(source, new RetargetFactoryDialog(currentGame, choices));
    }

    public Task<IReadOnlyList<Guid>?> SelectSourcePlans(
        Control source,
        FactoryPlanImportPreview preview
    ) {
        return DialogService.Show<IReadOnlyList<Guid>?>(source, new ImportPlansDialog(preview));
    }

    public Task<bool> Confirm(
        Control source,
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel"
    ) {
        return DialogService.Confirm(source, title, message, confirmText, cancelText);
    }

    public Task ShowInformation(Control source, string title, string message) {
        return DialogService.ShowInformation(source, title, message);
    }

    private static IStorageProvider GetStorageProvider(Control source) {
        return TopLevel.GetTopLevel(source)?.StorageProvider
               ?? throw new InvalidOperationException("The workspace has no storage provider.");
    }

    private static string GetLocalPath(IStorageItem item, string description) {
        return item.TryGetLocalPath()
               ?? throw new InvalidOperationException($"The selected {description} is not a local path.");
    }

    private static string SanitizeFileName(string fileName) {
        var invalidCharacters = Path.GetInvalidFileNameChars().ToHashSet();

        return string.Concat(fileName.Select(character => invalidCharacters.Contains(character) ? '-' : character));
    }
}
