using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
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

public sealed record RecipeOption(
    string RecipeId, string RecipeName, string? RecipeIcon, IReadOnlyList<RecipeChoice> Choices);

public sealed record MachineFilter(string Label, string? MachineId);

public sealed partial class RecipePickerViewModel : ViewModelBase {
    private readonly IReadOnlyList<RecipeOption> _options;
    private readonly IReadOnlyList<BoundaryChoice> _boundaries;
    private readonly RecipeCatalog _catalog;
    private readonly IReadOnlyDictionary<string, string> _machineDefaults;
    private static readonly MachineFilter AllMachines = new("All machines", null);

    public RecipePickerViewModel(RecipeCatalog catalog, IReadOnlyList<RecipeChoice> choices,
        string title, string context, IReadOnlyList<BoundaryChoice>? boundaries = null,
        IReadOnlyDictionary<string, string>? machineDefaults = null, RecipeChoice? current = null) {
        _catalog = catalog;
        _machineDefaults = machineDefaults ?? new Dictionary<string, string>();
        _options = choices.GroupBy(choice => choice.RecipeId)
            .Select(group => new RecipeOption(group.Key, group.First().RecipeName, group.First().RecipeIcon,
                group.OrderBy(choice => choice.MachineSpeed).ToArray()))
            .ToArray();
        _boundaries = boundaries ?? [];
        Title = title;
        Context = context;
        MachineFilters = [AllMachines, .. choices
            .DistinctBy(choice => choice.MachineId)
            .Select(choice => new MachineFilter(choice.MachineName, choice.MachineId))];
        Filter();
        if (current != null && Matches.FirstOrDefault(option => option.RecipeId == current.RecipeId) is { } currentOption) {
            SelectedOption = currentOption;
            SelectedChoice = currentOption.Choices.FirstOrDefault(choice => choice.MachineId == current.MachineId)
                ?? SelectedChoice;
        }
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
    public partial IReadOnlyList<RecipeOption> Matches { get; private set; } = [];

    [ObservableProperty]
    public partial RecipeOption? SelectedOption { get; set; }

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

    public IReadOnlyList<RecipeChoice> MachineChoices => SelectedOption?.Choices ?? [];
    public bool CanChooseMachine => MachineChoices.Count > 1;
    public bool IsEmpty => Matches.Count == 0;
    public bool HasBoundaries => BoundaryMatches.Count > 0;
    public bool HasRecipeSelection => SelectedChoice != null;
    public bool CanSelect => SelectedChoice != null || SelectedBoundary != null;
    public string SelectLabel => SelectedBoundary is { } boundary
        ? $"Add {boundary.Name.ToLowerInvariant()}" : Title == "Add node" ? "Add recipe" : Title;
    public RecipePreview? Preview {
        get {
            if (SelectedChoice is not { } choice) return null;
            var preview = _catalog.GetPreview(choice);
            var recipe = _catalog.Recipes.Single(recipe => recipe.Id == choice.RecipeId);
            return preview with {
                Inputs = preview.Inputs.Zip(recipe.Inputs, Present).ToArray(),
                Outputs = preview.Outputs.Zip(recipe.Outputs, Present).ToArray()
            };
        }
    }

    private static RecipeIngredient Present(RecipeIngredient ingredient, DefinitionStackDocument stack) =>
        ingredient with { Icon = EditorIconLibrary.ForEntity(IconEntityKind.Item, stack.ItemId, ingredient.Icon) };

    public string PreviewSummary => SelectedChoice is { } choice && Preview is { } preview
        ? $"{preview.DurationSeconds:0.###} s per craft" : string.Empty;

    partial void OnSearchChanged(string value) => Filter();
    partial void OnSelectedMachineChanged(MachineFilter value) => Filter();

    partial void OnSelectedOptionChanged(RecipeOption? value) {
        if (value != null) SelectedBoundary = null;
        OnPropertyChanged(nameof(MachineChoices));
        OnPropertyChanged(nameof(CanChooseMachine));
        SelectedChoice = PreferredChoice(value);
    }

    partial void OnSelectedBoundaryChanged(BoundaryChoice? value) {
        if (value != null) SelectedOption = null;
    }

    private RecipeChoice? PreferredChoice(RecipeOption? option) {
        if (option == null) return null;

        var machineId = SelectedMachine.MachineId ?? _catalog.DefaultMachineId(option.RecipeId, _machineDefaults);

        return option.Choices.FirstOrDefault(choice => choice.MachineId == machineId) ?? option.Choices[0];
    }

    private void Filter() {
        var terms = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        BoundaryMatches = _boundaries.Where(choice => SelectedMachine.MachineId is null && terms.All(term =>
            choice.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase))).ToArray();
        Matches = _options.Where(option =>
            (SelectedMachine.MachineId is null || option.Choices.Any(choice => choice.MachineId == SelectedMachine.MachineId))
            && terms.All(term =>
                option.RecipeName.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                || option.Choices.Any(choice =>
                    choice.MachineName.Contains(term, StringComparison.CurrentCultureIgnoreCase)))).ToArray();
        SelectedOption = Matches.FirstOrDefault();
        SelectedChoice = PreferredChoice(SelectedOption);
        SelectedBoundary = SelectedOption == null ? BoundaryMatches.FirstOrDefault() : null;
    }

    public void MoveSelection(int step) {
        var count = BoundaryMatches.Count + Matches.Count;
        if (count == 0) return;
        var index = SelectedBoundary is { } boundary ? BoundaryMatches.ToList().IndexOf(boundary)
            : SelectedOption is { } recipe ? BoundaryMatches.Count + Matches.ToList().IndexOf(recipe) : -1;
        var next = (index + step + count) % count;
        if (next < BoundaryMatches.Count) SelectedBoundary = BoundaryMatches[next];
        else SelectedOption = Matches[next - BoundaryMatches.Count];
    }
}
