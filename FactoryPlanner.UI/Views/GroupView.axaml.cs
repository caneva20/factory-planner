using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using System;
using System.Globalization;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

public partial class GroupView : UserControl {
    private bool _isDragging;
    private Point _dragStartPoint;
    private Point _dragStartPosition;
    private Visual? _parentCanvas;
    private bool _isRenaming;
    private string? _colorClass;
    private TopLevel? _renameTopLevel;

    public required NodeGroup Group { get; init; }
    public Action? OnActivated { get; init; }
    public Action<GroupView, Point>? OnDragged { get; init; }
    public Action? OnDragCompleted { get; init; }
    public Action<string>? OnRenameRequested { get; init; }
    public Point DragStartPosition => _dragStartPosition;

    public bool IsSelected
    {
        set => SetVisualState("selected", value);
    }

    public bool IsTargeted
    {
        set => SetVisualState("targeted", value);
    }

    public GroupView() {
        InitializeComponent();
        GroupLayout.RowDefinitions[0].Height = new GridLength(GridSpacing);
        GroupLayout.RowDefinitions[1].Height = new GridLength(GridSpacing);
    }

    public void Refresh() {
        GroupNameText.Text = Group.Name;

        if (_colorClass != null) {
            GroupBorder.Classes.Remove(_colorClass);
            GroupNameBackground.Classes.Remove(_colorClass);
        }

        _colorClass = $"color-{Group.Color.ToString().ToLower(CultureInfo.InvariantCulture)}";
        GroupBorder.Classes.Add(_colorClass);
        GroupNameBackground.Classes.Add(_colorClass);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
        base.OnAttachedToVisualTree(e);
        _parentCanvas = this.FindAncestorOfType<Canvas>() ?? throw new NullReferenceException("Parent canvas not found");
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
        StopWatchingForOutsideClick();
        _isRenaming = false;
        _parentCanvas = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        var pointerPoint = e.GetCurrentPoint(this);

        if (_isRenaming || pointerPoint.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed) {
            return;
        }

        OnActivated?.Invoke();
        e.Pointer.Capture(this);
        _isDragging = true;
        _dragStartPoint = e.GetPosition(_parentCanvas);
        _dragStartPosition = new Point(Canvas.GetLeft(this), Canvas.GetTop(this));
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        if (!_isDragging) {
            return;
        }

        e.Pointer.Capture(null);
        _isDragging = false;
        e.Handled = true;

        OnDragCompleted?.Invoke();
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        if (!_isDragging) {
            return;
        }

        OnDragged?.Invoke(this, _dragStartPosition + (e.GetPosition(_parentCanvas) - _dragStartPoint));
        e.Handled = true;
    }

    private void SetVisualState(string name, bool value) {
        if (value) {
            GroupBorder.Classes.Add(name);
        } else {
            GroupBorder.Classes.Remove(name);
        }
    }

    private void OnNamePointerPressed(object? sender, PointerPressedEventArgs e) {
        if (e.ClickCount != 2 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) {
            return;
        }

        _isRenaming = true;
        _isDragging = false;
        e.Pointer.Capture(null);
        GroupNameEditor.Text = Group.Name;
        GroupNameText.IsVisible = false;
        GroupNameEditor.IsVisible = true;
        e.Handled = true;

        _renameTopLevel = TopLevel.GetTopLevel(this);
        _renameTopLevel?.AddHandler(
            PointerPressedEvent,
            OnRenameTopLevelPointerPressed,
            RoutingStrategies.Tunnel
        );

        Dispatcher.UIThread.Post(() => {
            GroupNameEditor.Focus();
            GroupNameEditor.SelectAll();
        });
    }

    private void OnNameEditorKeyDown(object? sender, KeyEventArgs e) {
        if (e.Key == Key.Enter) {
            FinishRenaming(true);
            e.Handled = true;
        } else if (e.Key == Key.Escape) {
            FinishRenaming(false);
            e.Handled = true;
        }
    }

    private void OnNameEditorLostFocus(object? sender, RoutedEventArgs e) {
        FinishRenaming(true);
    }

    private void OnRenameTopLevelPointerPressed(object? sender, PointerPressedEventArgs e) {
        var editorBounds = new Rect(GroupNameEditor.Bounds.Size);

        if (editorBounds.Contains(e.GetPosition(GroupNameEditor))) {
            return;
        }

        FinishRenaming(true);
    }

    private void FinishRenaming(bool save) {
        if (!_isRenaming) {
            return;
        }

        _isRenaming = false;
        StopWatchingForOutsideClick();

        if (save && !string.IsNullOrWhiteSpace(GroupNameEditor.Text)) {
            OnRenameRequested?.Invoke(GroupNameEditor.Text);
        }

        GroupNameText.Text = Group.Name;
        GroupNameEditor.IsVisible = false;
        GroupNameText.IsVisible = true;
    }

    private void StopWatchingForOutsideClick() {
        _renameTopLevel?.RemoveHandler(PointerPressedEvent, OnRenameTopLevelPointerPressed);
        _renameTopLevel = null;
    }
}
