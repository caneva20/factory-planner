using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using System;

namespace FactoryPlanner.UI.Views;

public partial class PlanSettingsDialog : DialogWindow {
    public PlanSettingsEditorViewModel Model { get; }

    public PlanSettingsDialog() : this(new PlanSettingsEditorViewModel(true)) { }

    public PlanSettingsDialog(PlanSettingsEditorViewModel model) {
        Model = model;
        InitializeComponent();
        Title = model.IsCreating ? "New Plan" : "Plan Settings";
        DataContext = model;
    }

    protected override void OnOpened(EventArgs e) {
        base.OnOpened(e);
        if (Model.IsCreating) NameInput.Focus();
        else if (Model.IsTargetDriven) TargetModeInput.Focus();
        else CapacityModeInput.Focus();
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) {
        if (Model.Validate() is { } result) Close(result);
        else NameInput.Focus();
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);
}
