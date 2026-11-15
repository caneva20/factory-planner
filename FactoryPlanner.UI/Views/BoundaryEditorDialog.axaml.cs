using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Linq;

namespace FactoryPlanner.UI.Views;

public partial class BoundaryEditorDialog : DialogWindow {
    public BoundaryEditorViewModel Model { get; }

    public BoundaryEditorDialog(string title, BoundaryEditorViewModel model) {
        Model = model;
        InitializeComponent();
        Title = title;
        DataContext = model;
        AddHandler(KeyDownEvent, OnKeyDownConfirm, RoutingStrategies.Tunnel);
    }

    private void OnKeyDownConfirm(object? sender, KeyEventArgs e) {
        if (e.Key != Key.Enter || e.Source is not ToggleSwitch || !Model.CanSelect) return;
        OnConfirmClick(sender, e);
        e.Handled = true;
    }
    protected override void OnOpened(EventArgs e) {
        base.OnOpened(e);
        if (Model.CanChooseItem) SearchInput.Focus();
        else {
            if (Model.IsUnlimited) UnlimitedInput.Focus();
            else RateSlider.GetVisualDescendants().OfType<NumericUpDown>().FirstOrDefault()?.Focus();
        }
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) {
        if (Model.Validate() is { } result) Close(result);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);


    private void OnItemSelectionChanged(object? sender, SelectionChangedEventArgs e) {
        if (Model.CanChooseItem && e.AddedItems.Count > 0
            && e.AddedItems[0] is FactoryPlanner.Definitions.DefinitionItemDocument item)
            Model.SelectedItem = item;
    }


    private void OnItemDoubleTapped(object? sender, TappedEventArgs e) {
        if (e.Source is not Visual source
            || source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { } container
            || ItemInput.IndexFromContainer(container) < 0)
            return;

        e.Handled = true;
        OnConfirmClick(sender, e);
    }


}
