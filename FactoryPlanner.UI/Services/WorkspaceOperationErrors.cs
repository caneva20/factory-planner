using Avalonia.Controls;
using FactoryPlanner.UI.Views;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

internal static class WorkspaceOperationErrors {
    public static bool IsExpected(Exception exception) {
        return exception is IOException
            or UnauthorizedAccessException
            or InvalidDataException
            or InvalidOperationException
            or NotSupportedException
            or ArgumentException
            or JsonException;
    }

    public static async Task Show(Control source, string title, string message) {
        if (TopLevel.GetTopLevel(source) is not Window owner) {
            throw new InvalidOperationException("The workspace error has no owner window.");
        }

        await new InformationDialog(title, message).ShowDialog(owner);
    }
}
