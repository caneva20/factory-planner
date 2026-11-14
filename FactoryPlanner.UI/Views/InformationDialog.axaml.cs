using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Views;

public partial class InformationDialog : DialogWindow {
    public InformationDialog() {
        InitializeComponent();
    }

    public InformationDialog(
        string title,
        string message,
        InformationKind kind = InformationKind.Information,
        ConfirmationDetail? detail = null
    ) : this() {
        Title = title;
        MessageText.Text = message;
        KindIcon.Icon = kind switch {
            InformationKind.Error => AppIconName.Error,
            InformationKind.Warning => AppIconName.Alert,
            InformationKind.Brand => AppIconName.Brand,
            _ => AppIconName.Information
        };
        KindIcon.Classes.Add($"kind-{kind.ToString().ToLowerInvariant()}");

        if (detail != null) {
            Facts.Items = detail.Facts;
            Facts.LabelWidth = new GridLength(detail.LabelWidth);
            Facts.IsVisible = detail.Facts.Count > 0;

            var note = detail.IsCaution ? CautionNoteText : NoteText;
            note.Text = detail.Note;
            note.IsVisible = detail.Note.Length > 0;
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) {
        Close();
    }
}
