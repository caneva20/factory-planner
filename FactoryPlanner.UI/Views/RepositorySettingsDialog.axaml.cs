using Avalonia.Interactivity;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using System;

namespace FactoryPlanner.UI.Views;

public partial class RepositorySettingsDialog : DialogWindow {
    public RepositorySettingsDialog() {
        InitializeComponent();
    }

    public RepositorySettingsDialog(RepositorySettingsViewModel viewModel) : this() {
        DataContext = viewModel;
    }

    protected override async void OnOpened(EventArgs e) {
        base.OnOpened(e);

        if (DataContext is RepositorySettingsViewModel viewModel) {
            await viewModel.Refresh();
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) {
        Close(null);
    }
}
