using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Definitions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

public sealed record BoundaryChoice(bool IsSupply) {
    public string Name => IsSupply ? "External supply" : "Production goal";
    public string IconPath => IsSupply
        ? "M3,5 H13 V9 H21 V15 H13 V19 H3 Z"
        : "M3,9 H11 V5 H21 V19 H11 V15 H3 Z";
}

public sealed record MachineFilter(string Label, string? MachineId);

public sealed partial class RecipePickerViewModel : ViewModelBase {
    private readonly IReadOnlyList<RecipeChoice> _choices;
    private readonly IReadOnlyList<BoundaryChoice> _boundaries;
    private readonly RecipeCatalog _catalog;
    private static readonly MachineFilter AllMachines = new("All machines", null);

    public RecipePickerViewModel(RecipeCatalog catalog, IReadOnlyList<RecipeChoice> choices,
        string title, string context, IReadOnlyList<BoundaryChoice>? boundaries = null) {
        _catalog = catalog;
        _choices = choices;
        _boundaries = boundaries ?? [];
        Title = title;
        Context = context;
        MachineFilters = [AllMachines, .. choices
            .DistinctBy(choice => choice.MachineId)
            .Select(choice => new MachineFilter(choice.MachineName, choice.MachineId))];
        Filter();
    }

    public string Title { get; }
    public string Context { get; }
    public bool HasContext => Context.Length > 0;
    public IReadOnlyList<MachineFilter> MachineFilters { get; }
    public bool HasMachineFilters => MachineFilters.Count > 2;

    [ObservableProperty]
    public partial MachineFilter SelectedMachine { get; set; } = AllMachines;

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<RecipeChoice> Matches { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    [NotifyPropertyChangedFor(nameof(PreviewSummary))]
    [NotifyPropertyChangedFor(nameof(CanSelect))]
    [NotifyPropertyChangedFor(nameof(HasRecipeSelection))]
    [NotifyPropertyChangedFor(nameof(SelectLabel))]
    public partial RecipeChoice? SelectedChoice { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBoundaries))]
    public partial IReadOnlyList<BoundaryChoice> BoundaryMatches { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelect))]
    [NotifyPropertyChangedFor(nameof(SelectLabel))]
    public partial BoundaryChoice? SelectedBoundary { get; set; }

    public bool IsEmpty => Matches.Count == 0;
    public bool HasBoundaries => BoundaryMatches.Count > 0;
    public bool HasRecipeSelection => SelectedChoice != null;
    public bool CanSelect => SelectedChoice != null || SelectedBoundary != null;
    public string SelectLabel => SelectedBoundary is { } boundary
        ? $"Add {boundary.Name.ToLowerInvariant()}" : Title == "Add node" ? "Add recipe" : Title;
    public RecipePreview? Preview => SelectedChoice is { } choice ? _catalog.GetPreview(choice) : null;

    public string PreviewSummary => SelectedChoice is { } choice && Preview is { } preview
        ? $"{choice.MachineName} · {preview.DurationSeconds:0.###} s per craft" : string.Empty;

    partial void OnSearchChanged(string value) => Filter();
    partial void OnSelectedMachineChanged(MachineFilter value) => Filter();

    partial void OnSelectedChoiceChanged(RecipeChoice? value) {
        if (value != null) SelectedBoundary = null;
    }

    partial void OnSelectedBoundaryChanged(BoundaryChoice? value) {
        if (value != null) SelectedChoice = null;
    }

    private void Filter() {
        var terms = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        BoundaryMatches = _boundaries.Where(choice => SelectedMachine.MachineId is null && terms.All(term =>
            choice.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase))).ToArray();
        Matches = _choices.Where(choice =>
            (SelectedMachine.MachineId is null || choice.MachineId == SelectedMachine.MachineId)
            && terms.All(term =>
                choice.RecipeName.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || choice.MachineName.Contains(term, StringComparison.CurrentCultureIgnoreCase))).ToArray();
        SelectedChoice = Matches.FirstOrDefault();
        SelectedBoundary = SelectedChoice == null ? BoundaryMatches.FirstOrDefault() : null;
    }

    public void MoveSelection(int step) {
        var count = BoundaryMatches.Count + Matches.Count;
        if (count == 0) return;
        var index = SelectedBoundary is { } boundary ? BoundaryMatches.ToList().IndexOf(boundary)
            : SelectedChoice is { } recipe ? BoundaryMatches.Count + Matches.ToList().IndexOf(recipe) : -1;
        var next = (index + step + count) % count;
        if (next < BoundaryMatches.Count) SelectedBoundary = BoundaryMatches[next];
        else SelectedChoice = Matches[next - BoundaryMatches.Count];
    }
}
