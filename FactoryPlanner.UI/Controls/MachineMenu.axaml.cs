using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.Definitions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class MachineMenu : UserControl {
    public event Action<RecipeChoice>? MachineChosen;
    public event Action? ApplyToAllRequested;

    /// <param name="choices">The recipe on each machine that can run it.</param>
    public MachineMenu(IReadOnlyList<RecipeChoice> choices, string currentMachineId, string applyToAllLabel) {
        InitializeComponent();
        MachineList.ItemsSource = choices;
        MachineList.SelectedItem = choices.FirstOrDefault(choice => choice.MachineId == currentMachineId);
        ApplyToAllButton.Content = applyToAllLabel;
        MachineList.SelectionChanged += (_, e) => {
            if (e.AddedItems.Count == 1 && e.AddedItems[0] is RecipeChoice choice) MachineChosen?.Invoke(choice);
        };
    }

    public bool CanApplyToAll {
        get => ApplyToAllButton.IsVisible;
        set => ApplyToAllButton.IsVisible = value;
    }

    private void OnApplyToAll(object? sender, RoutedEventArgs e) => ApplyToAllRequested?.Invoke();
}
