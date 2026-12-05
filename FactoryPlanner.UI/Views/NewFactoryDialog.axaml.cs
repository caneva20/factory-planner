using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using System;

namespace FactoryPlanner.UI.Views;

/// <summary>Closes with the <see cref="CreateFactoryOutcome"/>, or null when cancelled.</summary>
public partial class NewFactoryDialog : DialogWindow {
    public CreateFactoryViewModel Model { get; } = null!;

    public NewFactoryDialog() {
        InitializeComponent();
    }

    public NewFactoryDialog(CreateFactoryViewModel model) : this() {
        Model = model;
        Title = "New Factory";
        DataContext = model;
        model.Completed += outcome => Close(outcome);
    }

    protected override void OnOpened(EventArgs e) {
        base.OnOpened(e);
        NameInput.Focus();
    }

    // Closing mid-creation would leave a created factory that never opens.
    protected override void OnClosing(WindowClosingEventArgs e) {
        base.OnClosing(e);
        if (!e.IsProgrammatic && Model.CreateCommand.IsRunning) e.Cancel = true;
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);
}
