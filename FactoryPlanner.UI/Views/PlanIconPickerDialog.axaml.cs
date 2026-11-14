using Avalonia.Interactivity;
using Avalonia.Input;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using System;

namespace FactoryPlanner.UI.Views;

public partial class PlanIconPickerDialog : DialogWindow {
    public PlanIconPickerDialog() { InitializeComponent(); }
    public PlanIconPickerDialog(PlanIconPickerViewModel model) : this() { DataContext = model; }

    protected override void OnOpened(EventArgs e) {
        base.OnOpened(e);
        SearchInput.Focus();
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) {
        if (DataContext is PlanIconPickerViewModel { SelectedChoice: { } choice }) Close(choice.Icon);
    }

    private void OnChoiceDoubleTapped(object? sender, TappedEventArgs e) => OnConfirmClick(sender, e);
    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);
}
