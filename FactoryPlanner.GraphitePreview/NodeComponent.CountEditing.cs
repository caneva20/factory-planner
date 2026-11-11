using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace FactoryPlanner.GraphitePreview;

public sealed partial class NodeComponent {
    public static readonly StyledProperty<string> MachineCountProperty =
        AvaloniaProperty.Register<NodeComponent, string>(nameof(MachineCount), NodeSpecimen.Gears.Count);

    private const string CountErrorMessage = "Enter a number above 0, up to 1,000,000.";
    private TextBox _countEditor = new();
    private Border _countError = new();
    private Border _manualCountIndicator = new();
    private string _countDraft = NodeSpecimen.Gears.Count;
    private bool _countInvalid;
    private bool _countManuallySet;

    public string MachineCount { get => GetValue(MachineCountProperty); private set => SetValue(MachineCountProperty, value); }

    private void ResetCount() {
        MachineCount = Specimen.Count;
        _countDraft = MachineCount;
        _countInvalid = false;
        _countManuallySet = false;
    }

    private Control BuildCountEditor() {
        var editor = new TextBox {
            Name = "MachineCount", Text = _countDraft, MinWidth = 60, MaxWidth = 130,
            VerticalAlignment = VerticalAlignment.Center
        };
        editor.Classes.Add("node-count");
        AutomationProperties.SetName(editor, "Machine count");
        _countEditor = editor;
        _countError = new Border {
            Name = "CountError", Width = 225, Padding = new Thickness(8),
            Background = Brush("FieldBrush"), BorderBrush = Brush("ErrorBrush"), BorderThickness = new Thickness(1),
            Child = Specimens.Text(CountErrorMessage, size: 12)
        };
        editor.PropertyChanged += (_, args) => {
            if (args.Property == TextBox.TextProperty && ReferenceEquals(editor, _countEditor))
                _countDraft = editor.Text ?? "";
        };
        editor.KeyDown += (_, args) => {
            if (args.Key is not (Key.Enter or Key.Escape)) return;
            CommitCount(args.Key == Key.Escape);
            args.Handled = true;
        };
        editor.LostFocus += (_, _) => {
            if (ReferenceEquals(editor, _countEditor)) CommitCount();
        };
        _manualCountIndicator = new Border {
            Name = "ManualCountIndicator", Width = 4, Height = 4, CornerRadius = new CornerRadius(2),
            Background = Brush("AmberBrush"), HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 3, 0), IsHitTestVisible = false
        };
        UpdateCountValidation();
        return new Grid { Children = { editor, _manualCountIndicator } };
    }

    private void CommitCount(bool revert = false) {
        if (revert) {
            _countDraft = MachineCount;
            _countInvalid = false;
        } else if (decimal.TryParse(_countDraft, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                   && value > 0 && value <= 1_000_000) {
            MachineCount = value.ToString("G29", CultureInfo.InvariantCulture);
            _countManuallySet = value != decimal.Parse(Specimen.Count, CultureInfo.InvariantCulture);
            _countDraft = MachineCount;
            _countInvalid = false;
        } else {
            _countInvalid = true;
        }
        _countEditor.Text = _countDraft;
        UpdateCountValidation();
    }

    private void UpdateCountValidation() {
        _countEditor.Classes.Set("invalid", _countInvalid);
        _countError.IsVisible = _countInvalid;
        _manualCountIndicator.IsVisible = _countManuallySet;
        ToolTip.SetTip(_countEditor, _countManuallySet ? "Manually set" : null);
        var instructions = "Enter or blur to commit. Escape to revert.";
        if (_countManuallySet) instructions = "Manually set. " + instructions;
        AutomationProperties.SetHelpText(_countEditor, _countInvalid ? CountErrorMessage : instructions);
    }
}
