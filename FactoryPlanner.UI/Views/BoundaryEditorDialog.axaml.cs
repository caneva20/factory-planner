using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using System;

namespace FactoryPlanner.UI.Views;

public partial class BoundaryEditorDialog : DialogWindow {
    public BoundaryEditorViewModel Model { get; }

    public BoundaryEditorDialog(string title, BoundaryEditorViewModel model) {
        Model = model;
        InitializeComponent();
        Title = title;
        DataContext = model;
    }

    protected override void OnOpened(EventArgs e) {
        base.OnOpened(e);
        if (Model.CanChooseItem) ItemInput.Focus();
        else {
            RateInput.Focus();
            RateInput.SelectAll();
        }
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) {
        if (Model.Validate() is { } result) Close(result);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);
}
