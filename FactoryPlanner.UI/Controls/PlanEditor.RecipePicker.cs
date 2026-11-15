using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Definitions;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    private RecipePicker? _recipePicker;
    private TaskCompletionSource<RecipeChoice?>? _recipeSelection;
    private IInputElement? _pickerPreviousFocus;
    private Point _pickerAnchor;

    private Task<RecipeChoice?> PickRecipe(IReadOnlyList<RecipeChoice> choices, Point anchor,
        string title = "Add node", string context = "", IReadOnlyList<BoundaryChoice>? boundaries = null,
        Action<BoundaryChoice>? boundaryRequested = null, RecipeChoice? current = null) {
        CompleteRecipePicker(null);
        if (_disposed) return Task.FromResult<RecipeChoice?>(null);

        _pickerPreviousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        _pickerAnchor = anchor;
        var model = new RecipePickerViewModel(_recipes, choices, title, context, boundaries,
            _planSession.Plan.Settings.MachineDefaults, current);
        var picker = new RecipePicker(model);
        if (boundaryRequested != null) picker.BoundaryRequested += boundaryRequested;
        var completion = new TaskCompletionSource<RecipeChoice?>();
        _recipeSelection = completion;
        _recipePicker = picker;
        picker.Completed += CompleteRecipePicker;
        PickerCanvas.Children.Add(picker);
        PickerLayer.IsVisible = true;
        PickerLayer.AddHandler(PointerPressedEvent, OnPickerLayerPressed, RoutingStrategies.Tunnel);
        SizeChanged += OnPickerEditorSizeChanged;
        DetachedFromVisualTree += OnPickerEditorDetached;
        PositionRecipePicker();
        Dispatcher.UIThread.Post(() => {
            if (ReferenceEquals(_recipePicker, picker)) picker.FocusSearch();
        }, DispatcherPriority.Input);
        return completion.Task;
    }

    private void CompleteRecipePicker(RecipeChoice? choice) {
        if (_recipePicker is not { } picker) return;
        var completion = _recipeSelection;
        picker.Completed -= CompleteRecipePicker;
        PickerLayer.RemoveHandler(PointerPressedEvent, OnPickerLayerPressed);
        SizeChanged -= OnPickerEditorSizeChanged;
        DetachedFromVisualTree -= OnPickerEditorDetached;
        PickerCanvas.Children.Clear();
        PickerLayer.IsVisible = false;
        _recipePicker = null;
        _recipeSelection = null;
        if (!_disposed && TopLevel.GetTopLevel(this) != null) {
            if (_pickerPreviousFocus is not Control { IsEffectivelyVisible: false }
                && _pickerPreviousFocus?.Focus() == true) {
                _pickerPreviousFocus = null;
            } else {
                Focus();
            }
        }
        _pickerPreviousFocus = null;
        completion?.SetResult(choice);
    }

    private void OnPickerLayerPressed(object? sender, PointerPressedEventArgs e) {
        if (_recipePicker is not { } picker || ReferenceEquals(e.Source, picker)
            || e.Source is Visual source && (picker.IsVisualAncestorOf(source) || source.FindAncestorOfType<PopupRoot>() is not null)) return;
        CompleteRecipePicker(null);
        e.Handled = true;
    }

    private void OnPickerEditorSizeChanged(object? sender, SizeChangedEventArgs e) => PositionRecipePicker();
    private void OnPickerEditorDetached(object? sender, VisualTreeAttachmentEventArgs e) => CompleteRecipePicker(null);

    private void PositionRecipePicker() {
        if (_recipePicker is not { } picker) return;
        var bounds = GetRecipePickerBounds(_pickerAnchor, Bounds.Size);
        picker.Width = bounds.Width;
        picker.Height = bounds.Height;
        Canvas.SetLeft(picker, bounds.X);
        Canvas.SetTop(picker, bounds.Y);
    }

    internal static Rect GetRecipePickerBounds(Point anchor, Size viewport) {
        const double padding = 8;
        const double gap = 14;
        var width = Math.Min(560, Math.Max(0, viewport.Width - padding * 2));
        var height = Math.Min(580, Math.Max(0, viewport.Height - padding * 2));
        var left = anchor.X + gap;
        if (left + width > viewport.Width - padding) left = anchor.X - gap - width;
        return new Rect(
            Math.Clamp(left, padding, Math.Max(padding, viewport.Width - padding - width)),
            Math.Clamp(anchor.Y - 34, padding, Math.Max(padding, viewport.Height - padding - height)),
            width, height);
    }
}
