using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;
using System;

namespace FactoryPlanner.UI.Views;

public partial class TextInputDialog : DialogWindow {
    public TextInputDialog() {
        InitializeComponent();
    }

    public TextInputDialog(
        string title,
        string prompt,
        string confirmText,
        string initialValue = ""
    ) : this() {
        Title = title;
        PromptText.Text = prompt;
        ConfirmButton.Content = confirmText;
        ValueInput.Text = initialValue;
    }

    protected override void OnOpened(EventArgs e) {
        base.OnOpened(e);
        ValueInput.Focus();
        ValueInput.SelectAll();
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) {
        var value = ValueInput.Text?.Trim();

        if (string.IsNullOrEmpty(value)) {
            ValidationText.Text = "Enter a name.";
            ValidationText.IsVisible = true;
            return;
        }

        Close(value);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(null);
    }
}
