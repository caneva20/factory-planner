using Avalonia.Controls;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;
using System;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

public static class DialogService {
    public static Task ShowInformation(
        Control source,
        string title,
        string message,
        InformationKind kind = InformationKind.Information,
        ConfirmationDetail? detail = null
    ) {
        return Show(source, new InformationDialog(title, message, kind, detail));
    }

    public static Task<bool> Confirm(
        Control source,
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel",
        ConfirmationDetail? detail = null
    ) {
        return Show<bool>(source, new ConfirmationDialog(title, message, confirmText, cancelText, detail));
    }

    public static Task<string?> Prompt(
        Control source,
        string title,
        string prompt,
        string confirmText,
        string initialValue = ""
    ) {
        return Show<string?>(source, new TextInputDialog(title, prompt, confirmText, initialValue));
    }

    public static Task<TResult> Show<TResult>(Control source, DialogWindow dialog) {
        return dialog.ShowDialog<TResult>(GetOwner(source));
    }

    private static Task Show(Control source, DialogWindow dialog) {
        return dialog.ShowDialog(GetOwner(source));
    }

    private static Window GetOwner(Control source) {
        return source as Window
            ?? TopLevel.GetTopLevel(source) as Window
            ?? throw new InvalidOperationException("The dialog source has no owner window.");
    }
}
