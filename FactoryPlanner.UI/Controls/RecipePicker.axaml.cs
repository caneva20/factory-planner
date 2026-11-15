using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using FactoryPlanner.Definitions;
using FactoryPlanner.UI.ViewModels;
using System;

namespace FactoryPlanner.UI.Controls;

public partial class RecipePicker : UserControl {
    public RecipePickerViewModel Model { get; }
    public event Action<RecipeChoice?>? Completed;
    public event Action<BoundaryChoice>? BoundaryRequested;

    public RecipePicker(RecipePickerViewModel model) {
        Model = model;
        InitializeComponent();
        DataContext = model;
        model.PropertyChanged += (_, e) => {
            if (e.PropertyName == nameof(model.SelectedOption) && model.SelectedOption is { } option)
                ChoiceList.ScrollIntoView(option);
            if (e.PropertyName == nameof(model.SelectedBoundary) && model.SelectedBoundary is { } boundary)
                BoundaryList.ScrollIntoView(boundary);
        };
        AddHandler(KeyDownEvent, OnPickerKeyDown, RoutingStrategies.Tunnel);
    }

    public void FocusSearch() => SearchInput.Focus();

    private void OnPickerKeyDown(object? sender, KeyEventArgs e) {
        switch (e.Key) {
            case Key.Escape:
                Completed?.Invoke(null);
                e.Handled = true;
                break;
            case Key.Enter when e.Source is TextBox or ListBox or ListBoxItem:
                Select();
                e.Handled = true;
                break;
            case Key.Up or Key.Down when e.Source is TextBox or ListBox or ListBoxItem:
                Model.MoveSelection(e.Key == Key.Down ? 1 : -1);
                e.Handled = true;
                break;
        }
    }

    private void Select() {
        if (Model.SelectedBoundary is { } boundary) {
            BoundaryRequested?.Invoke(boundary);
            Completed?.Invoke(null);
        } else if (Model.SelectedChoice is { } choice) Completed?.Invoke(choice);
    }

    private void OnMachineChosen(object? sender, SelectionChangedEventArgs e) {
        if (e.AddedItems.Count == 1 && e.AddedItems[0] is RecipeChoice choice) Model.SelectedChoice = choice;
    }

    private void OnSelect(object? sender, RoutedEventArgs e) => Select();
    private void OnChoose(object? sender, TappedEventArgs e) => Select();
    private void OnClose(object? sender, RoutedEventArgs e) => Completed?.Invoke(null);
    private void OnClearSearch(object? sender, RoutedEventArgs e) {
        Model.Search = string.Empty;
        FocusSearch();
    }
}
