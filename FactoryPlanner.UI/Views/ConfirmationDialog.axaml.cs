using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Views;

public partial class ConfirmationDialog : DialogWindow {
    public ConfirmationDialog() {
        InitializeComponent();
    }

    public ConfirmationDialog(
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel",
        ConfirmationDetail? detail = null
    ) : this() {
        Title = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        CancelButton.Content = cancelText;

        if (detail != null) {
            ShowDetail(detail);
        }
    }

    private void ShowDetail(ConfirmationDetail detail) {
        FactList.ItemsSource = detail.Facts;
        FactsFrame.IsVisible = detail.Facts.Count > 0;

        var note = detail.IsCaution ? CautionNoteText : NoteText;
        note.Text = detail.Note;
        note.IsVisible = detail.Note.Length > 0;
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) {
        Close(true);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(false);
    }
}
