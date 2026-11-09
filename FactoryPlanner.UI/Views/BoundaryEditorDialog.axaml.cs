using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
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
        RateSlider.PropertyChanged += OnRateSliderPropertyChanged;
        foreach (var rate in model.SnapPoints) {
            var button = new Button {
                Content = rate.ToString(System.Globalization.CultureInfo.CurrentCulture),
                Tag = rate, FontSize = 10, Padding = new Thickness(3, 2), MinWidth = 26,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left
            };
            button.Classes.Add("snap");
            Avalonia.Automation.AutomationProperties.SetName(button, $"Set rate to {rate} {model.RateUnitSuffix}");
            button.Click += OnSnapClick;
            SnapLabels.Children.Add(button);
        }
    }

    protected override void OnOpened(EventArgs e) {
        base.OnOpened(e);
        if (Model.CanChooseItem) SearchInput.Focus();
        else {
            RateInput.Focus();
            RateInput.SelectAll();
        }
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e) {
        if (Model.Validate() is { } result) Close(result);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);

    private void OnSnapClick(object? sender, RoutedEventArgs e) {
        if (sender is Button { Tag: double rate }) Model.SetRate(rate);
    }

    private void OnItemSelectionChanged(object? sender, SelectionChangedEventArgs e) {
        if (Model.CanChooseItem && e.AddedItems.Count > 0
            && e.AddedItems[0] is FactoryPlanner.Definitions.DefinitionItemDocument item)
            Model.SelectedItem = item;
    }

    private void OnSnapLabelsSizeChanged(object? sender, SizeChangedEventArgs e) {
        foreach (var child in SnapLabels.Children) {
            if (child is Button { Tag: double rate } button)
                button.Margin = new Thickness(Math.Max(0, 8 + (SnapLabels.Bounds.Width - 16) * rate / 600 - 13), 0, 0, 0);
        }
    }

    private void OnItemDoubleTapped(object? sender, TappedEventArgs e) {
        if (e.Source is not Visual source
            || source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { } container
            || ItemInput.IndexFromContainer(container) < 0)
            return;

        e.Handled = true;
        OnConfirmClick(sender, e);
    }

    private void OnRateGotFocus(object? sender, RoutedEventArgs e) {
        if (Model.IsUnlimited) RateInput.SelectAll();
    }

    private void OnRateSliderPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e) {
        if (e.Property != Slider.ValueProperty || RateSlider.Value == Model.SliderValue) return;
        Model.SliderValue = RateSlider.Value;
        RateSlider.SetCurrentValue(Slider.ValueProperty, Model.SliderValue);
    }

    private void OnHeaderPointerPressed(object? sender, PointerPressedEventArgs e) {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            && e.Source is Visual source && source.FindAncestorOfType<Button>(includeSelf: true) == null)
            BeginMoveDrag(e);
    }
}
