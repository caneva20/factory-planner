using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.GraphitePreview;

public sealed class MachineSetupWindow : PreviewWindow {
    private static readonly Geometry ShardGlyph = Geometry.Parse(
        "F0 M12,1 L20,7 L18,18 L12,23 L6,18 L4,7 Z M12,5 L8,9 L9,16 L12,19 Z");
    private static readonly Geometry LoopGlyph = Geometry.Parse(
        "F0 M9,2 L15,2 L21,8 L21,16 L15,22 L9,22 L3,16 L3,8 Z M10,6 L7,9 L7,15 L10,18 L14,18 L17,15 L17,9 L14,6 Z");
    private static readonly Geometry SpeedGlyph = Geometry.Parse(
        "F0 M3,3 L21,3 L21,21 L3,21 Z M6,6 L6,18 L18,18 L18,6 Z M13,7 L8,13 L11,13 L11,17 L16,11 L13,11 Z");
    private static readonly Geometry ProductivityGlyph = Geometry.Parse(
        "F0 M3,3 L21,3 L21,21 L3,21 Z M6,6 L6,18 L18,18 L18,6 Z M11,8 L13,8 L13,11 L16,11 L16,13 L13,13 L13,16 L11,16 L11,13 L8,13 L8,11 L11,11 Z");

    private static readonly MachineSetupSpecimen Satisfactory = new() {
        Machine = "Constructor", Category = "Constructor",
        Clock = true, Slots = 1,
        Modules = [new("Somersloop", LoopGlyph, Speed: 0, Output: 100)]
    };

    private static readonly MachineSetupSpecimen Factorio = new() {
        Machine = "Assembling machine 2", Category = "Assembling machine",
        Clock = false, Slots = 2,
        Modules = [
            new("Speed module 1", SpeedGlyph, Speed: 20, Output: 0),
            new("Productivity module 1", ProductivityGlyph, Speed: -5, Output: 4)
        ]
    };

    public MachineSetupWindow() : base("Machine setup", "Open machine setup from the node’s effects summary.", Build()) {
        Width = 960;
        Height = 760;
    }

    private static Control Build() {
        var game = Specimens.Choice("Satisfactory", "Factorio");
        game.MinWidth = 180;
        game.HorizontalAlignment = HorizontalAlignment.Left;
        AutomationProperties.SetName(game, "Game");

        var stage = Specimens.Surface("Canvas", "Rule");
        stage.BorderThickness = new Thickness(1);
        stage.Padding = new Thickness(4, 12);
        void Show() => stage.Child = Specimen(game.SelectedIndex == 0 ? Satisfactory : Factorio);
        game.SelectionChanged += (_, _) => Show();
        Show();

        return Specimens.Stack(
            new StackPanel { Spacing = 6, Children = { Specimens.Text("Game", "muted", 12), game } },
            stage);
    }

    private static Control Specimen(MachineSetupSpecimen setup) =>
        new NodeComponent(isRecipeStudy: true, createSetupButton: foreground => SetupButton(setup, foreground)) {
            Specimen = NodeSpecimen.Gears with { Machine = setup.Machine, Count = "1" }
        };

    private static AppButton SetupButton(MachineSetupSpecimen setup, IBrush foreground) {
        AppText Caption(string value) => new() {
            Text = value, Role = AppTextRole.Caption, Foreground = foreground,
            VerticalAlignment = VerticalAlignment.Center
        };
        AppIcon Icon(AppIconName icon) => new() {
            Icon = icon, Foreground = foreground, Width = 13, Height = 13,
            VerticalAlignment = VerticalAlignment.Center
        };

        var button = new AppButton {
            Variant = AppButtonVariant.Ghost,
            Size = AppButtonSize.Compact
        };

        var state = new MachineSetupState(setup);
        if (setup.Clock) state.Clock = 150;
        foreach (var module in setup.Modules) state.Counts[module.Name] = 1;

        button.Flyout = new Flyout {
            Content = SetupEditor(setup, state),
            Placement = PlacementMode.RightEdgeAlignedTop
        };
        void UpdateSummary() {
            var effects = state.GetEffects().ToArray();
            var description = string.Join(" · ", effects.Select(effect => effect.Description));
            AutomationProperties.SetName(button, effects.Length == 0 ? "Machine setup" : $"Machine setup: {description}");
            ToolTip.SetTip(button, effects.Length == 0 ? "Machine setup" : $"Machine setup\n{description}\n{state.Summary}");
            if (effects.Length == 0) {
                button.Content = Icon(AppIconName.FactorySettings);
                return;
            }
            var strip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            foreach (var effect in effects) {
                var item = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
                item.Children.Add(Icon(effect.Icon));
                item.Children.Add(Caption(effect.Value));
                strip.Children.Add(item);
            }
            button.Content = strip;
        }
        state.Changed += UpdateSummary;
        UpdateSummary();
        return button;
    }

    private static Control SetupEditor(MachineSetupSpecimen setup, MachineSetupState state) {
        var editor = new StackPanel { Spacing = 16, Width = 352, Margin = new Thickness(12) };
        if (setup.Clock) editor.Children.Add(ClockSection(state));
        editor.Children.Add(ModulesSection(setup, state));

        var all = Specimens.Button($"Apply to all {setup.Category} nodes", "secondary");
        all.HorizontalAlignment = HorizontalAlignment.Stretch;
        editor.Children.Add(all);
        return editor;
    }

    private static Control ClockSection(MachineSetupState state) {
        var clock = new ValueSlider {
            Label = "Clock speed", Unit = "%", Minimum = 1, Maximum = 250, Value = state.Clock, DefaultValue = 100,
            Marks = [50, 100, 150, 200, 250], SnapToMarks = false, ShowReset = false
        };
        clock.PropertyChanged += (_, change) => {
            if (change.Property == ValueSlider.ValueProperty) state.Clock = clock.Value;
        };

        var count = Specimens.Text(string.Empty);
        count.VerticalAlignment = VerticalAlignment.Center;
        var shards = new StackPanel {
            Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Left,
            Children = { ItemIcon(ShardGlyph), count }
        };
        var reset = new AppButton {
            Name = "ResetClock", Variant = AppButtonVariant.Ghost, Size = AppButtonSize.Compact, Content = "↺"
        };
        AutomationProperties.SetName(reset, "Reset clock to 100%");
        ToolTip.SetTip(reset, "Reset clock to 100%");
        reset.Click += (_, _) => clock.Value = clock.DefaultValue;

        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { shards, reset } };
        Grid.SetColumn(reset, 1);
        void UpdateClockActions() {
            count.Text = $"×{state.Shards}";
            var description = $"Power Shards per machine: {state.Shards}";
            AutomationProperties.SetName(shards, description);
            ToolTip.SetTip(shards, description);
            reset.IsEnabled = state.Clock != clock.DefaultValue;
        }
        state.Changed += UpdateClockActions;
        UpdateClockActions();
        return new StackPanel { Spacing = 4, Children = { clock, actions } };
    }

    private static Control ModulesSection(MachineSetupSpecimen setup, MachineSetupState state) {
        var slots = Specimens.Text(string.Empty, "muted");
        slots.HorizontalAlignment = HorizontalAlignment.Right;
        slots.VerticalAlignment = VerticalAlignment.Center;
        var heading = new Grid {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8,
            Children = { Specimens.Text("Modules", "heading"), slots }
        };
        Grid.SetColumn(slots, 1);
        var section = Specimens.Stack(heading);

        var inputs = new List<(NumericUpDown Input, MachineModuleSpecimen Module)>();
        foreach (var module in setup.Modules) {
            var count = state.Counts[module.Name];
            var input = new NumericUpDown {
                Minimum = 0, Maximum = setup.Slots - state.Used + count, Value = count, Increment = 1,
                FormatString = "0", Width = 96, VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(input, module.Name);
            input.ValueChanged += (_, _) => {
                state.Counts[module.Name] = (int)(input.Value ?? 0);
                foreach (var (quantity, item) in inputs)
                    quantity.Maximum = setup.Slots - state.Used + state.Counts[item.Name];
                state.Notify();
            };
            inputs.Add((input, module));

            var label = new StackPanel {
                Spacing = 4, VerticalAlignment = VerticalAlignment.Center,
                Children = { Specimens.Text(module.Name), Specimens.Text(module.Effect, "muted") }
            };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
            row.Children.Add(ItemIcon(module.Glyph));
            Grid.SetColumn(label, 1);
            Grid.SetColumn(input, 2);
            row.Children.Add(label);
            row.Children.Add(input);
            section.Children.Add(row);
        }

        void UpdateSlots() {
            slots.Text = $"{state.Used} / {setup.Slots}";
            var description = $"{state.Used} of {setup.Slots} module slots used";
            AutomationProperties.SetName(slots, description);
            ToolTip.SetTip(slots, description);
        }
        state.Changed += UpdateSlots;
        UpdateSlots();
        return section;
    }

    private static PathIcon ItemIcon(Geometry glyph) => new() {
        Data = glyph, Width = 24, Height = 24, VerticalAlignment = VerticalAlignment.Center
    };
}

internal sealed record MachineModuleSpecimen(string Name, Geometry Glyph, int Speed, int Output) {
    public string Effect => string.Join(" · ", MachineSetupState.ModuleEffects(Speed, Output).Select(effect => effect.Description));
}

internal sealed record PreviewMachineEffect(AppIconName Icon, string Value, string Label) {
    public string Description => $"{Value} {Label}";
}

internal sealed record MachineSetupSpecimen {
    public required string Machine { get; init; }
    public required string Category { get; init; }
    public bool Clock { get; init; }
    public int Slots { get; init; }
    public IReadOnlyList<MachineModuleSpecimen> Modules { get; init; } = [];
}

/// <summary>The edited setup of the previewed node. Preview state only.</summary>
internal sealed class MachineSetupState(MachineSetupSpecimen setup) {
    private double _clock = 100;

    public Dictionary<string, int> Counts { get; } = [];
    public int Used => Counts.Values.Sum();

    public double Clock {
        get => _clock;
        set {
            _clock = value;
            Notify();
        }
    }

    public event Action? Changed;

    public void Notify() => Changed?.Invoke();

    public IEnumerable<PreviewMachineEffect> GetEffects() {
        if (setup.Clock && Clock != 100) yield return new(AppIconName.FactorySettings, $"{Clock:0.##}%", "clock");
        var speed = setup.Modules.Sum(module => module.Speed * Counts.GetValueOrDefault(module.Name));
        var output = setup.Modules.Sum(module => module.Output * Counts.GetValueOrDefault(module.Name));
        foreach (var effect in ModuleEffects(speed, output)) yield return effect;
    }

    public static IEnumerable<PreviewMachineEffect> ModuleEffects(int speed, int output) {
        if (speed != 0) yield return new(AppIconName.Play, $"{speed:+0;−0}%", "speed");
        if (output != 0) {
            var value = output >= 100 ? $"{1 + output / 100m:0.##}×" : $"{output:+0;−0}%";
            yield return new(AppIconName.Output, value, "output");
        }
    }

    public string Summary {
        get {
            var parts = new List<string>();
            if (setup.Clock) {
                parts.Add($"{_clock:0.###}%");
                var shards = Shards;
                if (shards > 0) parts.Add(shards == 1 ? "1 shard" : $"{shards} shards");
            }
            if (Used > 0) parts.Add(Used == 1 ? "1 module" : $"{Used} modules");
            return parts.Count == 0 ? "Default setup" : string.Join(" · ", parts);
        }
    }

    /// <summary>Satisfactory unlocks 50% of clock per power shard above 100%.</summary>
    public int Shards => _clock <= 100 ? 0 : (int)Math.Ceiling((_clock - 100) / 50);
}
