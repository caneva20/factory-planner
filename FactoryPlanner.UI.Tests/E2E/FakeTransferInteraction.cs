using Avalonia.Controls;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Tests.E2E;

/// <summary>Stands in for the file pickers and prompts of import, export and copy flows.</summary>
public sealed class FakeTransferInteraction : IWorkspaceTransferInteraction {
    public string? PlanToImport { get; set; }

    public string? PlanExportDestination { get; set; }

    public string? FactoryDestination { get; set; }

    public bool Confirmation { get; set; }

    public List<string> Confirmations { get; } = [];

    public List<string> InformationTitles { get; } = [];

    public Task<string?> SelectPlanToImport(Control source) => Task.FromResult(PlanToImport);

    public Task<string?> SelectPlanExportDestination(Control source, string suggestedFileName) =>
        Task.FromResult(PlanExportDestination);

    public Task<string?> SelectSourceFactory(Control source) => Task.FromResult<string?>(null);

    public Task<string?> SelectFactoryDestination(Control source, string title) => Task.FromResult(FactoryDestination);

    public Task<GameReference?> SelectRetargetGame(Control source, SupportedGameMetadata current, IReadOnlyList<SupportedGameMetadata> choices) =>
        Task.FromResult<GameReference?>(null);

    public Task<IReadOnlyList<Guid>?> SelectSourcePlans(Control source, FactoryPlanImportPreview preview) =>
        Task.FromResult<IReadOnlyList<Guid>?>(null);

    public Task<bool> Confirm(
        Control source,
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel",
        ConfirmationDetail? detail = null
    ) {
        Confirmations.Add(title);

        return Task.FromResult(Confirmation);
    }

    public Task ShowInformation(
        Control source,
        string title,
        string message,
        InformationKind kind = InformationKind.Information,
        ConfirmationDetail? detail = null
    ) {
        InformationTitles.Add(title);

        return Task.CompletedTask;
    }
}
