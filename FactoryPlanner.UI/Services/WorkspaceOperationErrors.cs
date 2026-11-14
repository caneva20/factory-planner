using Avalonia.Controls;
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

    public static string HeadingFor(string title) {
        const string prefix = "Unable to ";

        return title.StartsWith(prefix, StringComparison.Ordinal)
            ? $"Could not {title[prefix.Length..].ToLowerInvariant()}."
            : title;
    }

    public static async Task Show(Control source, string title, string reason) {
        await DialogService.ShowInformation(
            source, title, HeadingFor(title), InformationKind.Error, ConfirmationDetail.Reason(reason));
    }
}
