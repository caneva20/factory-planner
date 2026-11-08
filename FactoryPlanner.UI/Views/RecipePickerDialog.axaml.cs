using Avalonia.Input;
using Avalonia.Interactivity;
using FactoryPlanner.Definitions;
using FactoryPlanner.UI.Controls;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Views;

public partial class RecipePickerDialog : DialogWindow {
    private readonly IReadOnlyList<RecipeChoice> _choices;

    public RecipePickerDialog(IReadOnlyList<RecipeChoice> choices) {
        _choices = choices;
        InitializeComponent();
        SearchInput.TextChanged += (_, _) => ApplyFilter();
        SearchInput.KeyDown += OnSearchKeyDown;
        Opened += (_, _) => SearchInput.Focus();
        ApplyFilter();
    }

    private void ApplyFilter() {
        var terms = (SearchInput.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var matches = _choices
            .Where(choice => terms.All(term =>
                choice.RecipeName.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || choice.MachineName.Contains(term, StringComparison.CurrentCultureIgnoreCase)))
            .ToList();

        ChoiceList.ItemsSource = matches;
        ChoiceList.SelectedIndex = matches.Count > 0 ? 0 : -1;
        EmptyText.IsVisible = matches.Count == 0;
        SelectButton.IsEnabled = matches.Count > 0;
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e) {
        var count = ChoiceList.ItemCount;

        if (count == 0 || e.Key is not (Key.Down or Key.Up)) {
            return;
        }

        var step = e.Key == Key.Down ? 1 : -1;
        ChoiceList.SelectedIndex = Math.Clamp(ChoiceList.SelectedIndex + step, 0, count - 1);
        e.Handled = true;
    }

    private void OnChoiceDoubleTapped(object? sender, TappedEventArgs e) {
        if (ChoiceList.SelectedItem is RecipeChoice choice) {
            Close(choice);
        }
    }

    private void OnSelectClick(object? sender, RoutedEventArgs e) {
        Close(ChoiceList.SelectedItem as RecipeChoice);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(null);
    }
}
