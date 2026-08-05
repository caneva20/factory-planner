using Avalonia.Interactivity;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Views;

public partial class ImportPlansDialog : DialogWindow {
    public ImportPlansDialog() {
        InitializeComponent();
    }

    public ImportPlansDialog(FactoryPlanImportPreview preview) : this() {
        Title = "Import From Factory";
        PromptText.Text = $"Plans in {preview.FactoryName}";
        PlansList.ItemsSource = preview.Plans;
    }

    private void OnImportClick(object? sender, RoutedEventArgs e) {
        var selectedPlanIds = PlansList.SelectedItems?
            .OfType<PlanImportPreview>()
            .Select(plan => plan.SourcePlanId)
            .ToArray() ?? [];

        if (selectedPlanIds.Length == 0) {
            ValidationText.Text = "Select at least one plan.";
            ValidationText.IsVisible = true;

            return;
        }

        Close(selectedPlanIds);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(null);
    }
}
