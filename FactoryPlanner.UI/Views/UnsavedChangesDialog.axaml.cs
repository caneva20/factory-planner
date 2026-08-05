using Avalonia.Interactivity;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.UI.Views;

public partial class UnsavedChangesDialog : DialogWindow {
    public UnsavedChangesDialog() {
        InitializeComponent();
    }

    public UnsavedChangesDialog(
        string title,
        string prompt,
        string detail,
        string saveText,
        string discardText,
        bool showCancel
    ) : this() {
        Title = title;
        PromptText.Text = prompt;
        DetailText.Text = detail;
        SaveButton.Content = saveText;
        DiscardButton.Content = discardText;
        CancelButton.IsVisible = showCancel;
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e) {
        Close(UnsavedChangesChoice.Save);
    }

    private void OnDiscardClick(object? sender, RoutedEventArgs e) {
        Close(UnsavedChangesChoice.Discard);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(UnsavedChangesChoice.Cancel);
    }
}
