using Avalonia.Automation;
using Avalonia.Input;
using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;
using System;

namespace FactoryPlanner.UI.Views;

public partial class TextInputDialog : DialogWindow {
    private string _initialValue = "";
    private bool _validationRequested;

    public TextInputDialog() {
        InitializeComponent();
        ValueInput.TextChanged += (_, _) => UpdateFeedback();
        ValueInput.LostFocus += (_, e) => {
            if (e is not FocusChangedEventArgs { NewFocusedElement: not null }) return;
            _validationRequested = true;
            UpdateFeedback();
        };
        UpdateFeedback();
    }

    public TextInputDialog(
        string title,
        string prompt,
        string confirmText,
        string initialValue = ""
    ) : this() {
        Title = title;
        NameField.Label = prompt;
        AutomationProperties.SetName(ValueInput, prompt);
        ConfirmButton.Content = confirmText;
        _initialValue = initialValue.Trim();
        ValueInput.Text = initialValue;
        UpdateFeedback();
    }

    protected override void OnOpened(EventArgs e) {
        base.OnOpened(e);
        ValueInput.Focus();
        ValueInput.SelectAll();
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) {
        _validationRequested = true;
        UpdateFeedback();
        var value = ValueInput.Text?.Trim();

        if (string.IsNullOrEmpty(value)) {
            ValueInput.Focus();
            return;
        }

        if (value == _initialValue) return;

        Close(value);
    }

    private void UpdateFeedback() {
        var value = ValueInput.Text?.Trim();
        var unchanged = string.Equals(value ?? "", _initialValue, StringComparison.Ordinal);
        var invalid = _validationRequested && string.IsNullOrEmpty(value);
        ConfirmButton.IsEnabled = !unchanged;
        UnchangedHint.IsVisible = unchanged && !invalid;
        NameField.ValidationMessage = invalid ? "Enter a name." : "";
        ValueInput.Classes.Set("invalid", invalid);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(null);
    }
}
