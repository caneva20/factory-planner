using Avalonia.Controls;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

public static class InteractionExtensions {
    public static Task ShowError(this IWorkspaceTransferInteraction interaction, Control source, string title, string reason) {
        return interaction.ShowInformation(
            source, title, WorkspaceOperationErrors.HeadingFor(title), InformationKind.Error, ConfirmationDetail.Reason(reason));
    }
}
