using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

/// <summary>Edits the clock and modules of one node. Every change is raised as it happens.</summary>
public partial class MachineSetupEditor : UserControl {
    private readonly MachineSetupOptions _options;
    private readonly Dictionary<string, int> _modules;
    private readonly AppButton _applyToAllButton;
    private decimal _clock;

    /// <summary>Raised with the clock as a multiplier and the module counts, omitting modules at zero.</summary>
    public event Action<decimal, IReadOnlyDictionary<string, int>>? SetupChanged;
    public event Action? ApplyToAllRequested;

    public MachineSetupEditor(MachineSetupOptions options, decimal clock, IReadOnlyDictionary<string, int> modules, string applyToAllLabel) {
        InitializeComponent();
        _options = options;
        _clock = clock;
        _modules = options.Modules.Where(module => modules.GetValueOrDefault(module.Id) > 0)
            .ToDictionary(module => module.Id, module => modules[module.Id]);

        if (options.Clock is { } range) Sections.Children.Add(BuildClock(range));
        if (options.Slots > 0 && options.Modules.Count > 0) Sections.Children.Add(BuildModules());
        _applyToAllButton = new AppButton {
            Variant = AppButtonVariant.Secondary, Content = applyToAllLabel,
            HorizontalAlignment = HorizontalAlignment.Stretch, IsVisible = false
        };
        _applyToAllButton.Click += (_, _) => ApplyToAllRequested?.Invoke();
        Sections.Children.Add(_applyToAllButton);
    }

    public bool CanApplyToAll {
        get => _applyToAllButton.IsVisible;
        set => _applyToAllButton.IsVisible = value;
    }

    private void NotifyChanged() => SetupChanged?.Invoke(_clock, new Dictionary<string, int>(_modules));

    private Control BuildClock(DefinitionClockDocument range) {
        var (minimum, maximum) = (range.Min * 100, range.Max * 100);
        var marks = new SortedSet<double> { minimum, 100, maximum };
        if (range.UnlockItem is { } unlock) {
            for (var mark = 100 + unlock.Step * 100; mark <= maximum; mark += unlock.Step * 100) marks.Add(mark);
        }
        var slider = new ValueSlider {
            Label = "Clock speed", Unit = "%", Minimum = minimum, Maximum = maximum, Value = (double)_clock * 100, DefaultValue = 100,
            Marks = marks.ToArray(), SnapToMarks = false, ShowReset = false
        };

        var reset = new AppButton { Variant = AppButtonVariant.Ghost, Size = AppButtonSize.Compact, Content = "↺" };
        AutomationProperties.SetName(reset, "Reset clock to 100%");
        ToolTip.SetTip(reset, "Reset clock to 100%");
        reset.Click += (_, _) => slider.Value = slider.DefaultValue;

        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        Grid.SetColumn(reset, 1);
        actions.Children.Add(reset);

        AppText? itemCount = null;
        if (_options.ClockItem is { } item) {
            itemCount = new AppText { Role = AppTextRole.Body, VerticalAlignment = VerticalAlignment.Center };
            var items = new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Left,
                Children = { ItemIcon(item.Id, item.Icon), itemCount }
            };
            actions.Children.Add(items);
        }

        void UpdateActions() {
            reset.IsEnabled = _clock != 1;
            if (itemCount is null) return;
            var needed = _options.ClockItemsFor(_clock);
            itemCount.Text = $"×{needed}";
            var description = $"{_options.ClockItem!.Name} per machine: {needed}";
            AutomationProperties.SetName(itemCount, description);
            ToolTip.SetTip(itemCount, description);
        }
        UpdateActions();

        slider.PropertyChanged += (_, change) => {
            if (change.Property != ValueSlider.ValueProperty) return;
            var clock = decimal.Round((decimal)slider.Value, 2) / 100;
            if (clock == _clock) return;
            _clock = clock;
            UpdateActions();
            NotifyChanged();
        };
        return new StackPanel { Spacing = 4, Children = { slider, actions } };
    }

    private Control BuildModules() {
        var slots = new AppText { Role = AppTextRole.Caption, Tone = AppTextTone.Muted, VerticalAlignment = VerticalAlignment.Center };
        var heading = new Grid {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8,
            Children = { new AppText { Role = AppTextRole.Heading, Text = "Modules" }, slots }
        };
        Grid.SetColumn(slots, 1);
        var section = new StackPanel { Spacing = 12, Children = { heading } };

        var inputs = new List<(NumericUpDown Input, string ModuleId)>();
        int Used() => _modules.Values.Sum();
        void UpdateSlots() {
            slots.Text = $"{Used()} / {_options.Slots}";
            var description = $"{Used()} of {_options.Slots} module slots used";
            AutomationProperties.SetName(slots, description);
            ToolTip.SetTip(slots, description);
            foreach (var (input, moduleId) in inputs) input.Maximum = _options.Slots - Used() + _modules.GetValueOrDefault(moduleId);
        }

        foreach (var module in _options.Modules) {
            var input = new NumericUpDown {
                Minimum = 0, Maximum = _options.Slots, Value = _modules.GetValueOrDefault(module.Id), Increment = 1,
                FormatString = "0", Width = 96, VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(input, module.Name);
            inputs.Add((input, module.Id));

            var label = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { new AppText { Role = AppTextRole.Body, Text = module.Name } } };
            var effects = string.Join(" · ", MachineEffectText.Describe(module.Effects).Select(effect => effect.Description));
            if (effects.Length > 0) label.Children.Add(new AppText { Role = AppTextRole.Caption, Tone = AppTextTone.Muted, Text = effects });

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
            Grid.SetColumn(label, 1);
            Grid.SetColumn(input, 2);
            row.Children.Add(ItemIcon(module.Id, module.Icon));
            row.Children.Add(label);
            row.Children.Add(input);
            section.Children.Add(row);

            input.ValueChanged += (_, _) => {
                var count = (int)(input.Value ?? 0);
                if (count > 0) _modules[module.Id] = count;
                else _modules.Remove(module.Id);
                UpdateSlots();
                NotifyChanged();
            };
        }
        UpdateSlots();
        return section;
    }

    private static RecipeItemIcon ItemIcon(string id, string? iconId) {
        var icon = new RecipeItemIcon { EntityKind = IconEntityKind.Item, EntityId = id, IconId = iconId, Width = 24, Height = 24, VerticalAlignment = VerticalAlignment.Center };
        icon.Bind(ForegroundProperty, new DynamicResourceExtension("GraphiteTextBrush"));
        return icon;
    }
}
