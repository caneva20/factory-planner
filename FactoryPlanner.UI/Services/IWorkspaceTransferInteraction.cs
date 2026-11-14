using Avalonia.Controls;
using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

public interface IWorkspaceTransferInteraction {
    Task<string?> SelectPlanToImport(Control source);
    Task<string?> SelectPlanExportDestination(Control source, string suggestedFileName);
    Task<string?> SelectSourceFactory(Control source);
    Task<string?> SelectFactoryDestination(Control source, string title);
    Task<GameReference?> SelectRetargetGame(
        Control source,
        SupportedGameMetadata current,
        IReadOnlyList<SupportedGameMetadata> choices
    );

    Task<IReadOnlyList<Guid>?> SelectSourcePlans(
        Control source,
        FactoryPlanImportPreview preview
    );

    Task<bool> Confirm(
        Control source,
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel",
        ConfirmationDetail? detail = null
    );

    Task ShowInformation(
        Control source,
        string title,
        string message,
        InformationKind kind = InformationKind.Information,
        ConfirmationDetail? detail = null
    );
}
