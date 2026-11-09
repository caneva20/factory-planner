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

public sealed partial class RecipePickerViewModel : ViewModelBase {
    private readonly IReadOnlyList<RecipeChoice> _choices;
    private readonly IReadOnlyList<BoundaryChoice> _boundaries;
    private readonly RecipeCatalog _catalog;

    public RecipePickerViewModel(RecipeCatalog catalog, IReadOnlyList<RecipeChoice> choices,
        string title, string context, bool previewEnabled, IReadOnlyList<BoundaryChoice>? boundaries = null) {
        _catalog = catalog;
        _choices = choices;
        _boundaries = boundaries ?? [];
        Title = title;
        Context = context;
        PreviewEnabled = previewEnabled;
        Filter();
    }

    public string Title { get; }
    public string Context { get; }
    public bool HasContext => Context.Length > 0;

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<RecipeChoice> Matches { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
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

    [ObservableProperty]
    public partial bool PreviewEnabled { get; set; }

    public string Summary => $"{Matches.Count} {(Matches.Count == 1 ? "recipe" : "recipes")}";
    public bool IsEmpty => Matches.Count == 0;
    public bool HasBoundaries => BoundaryMatches.Count > 0;
    public bool HasRecipeSelection => SelectedChoice != null;
    public bool CanSelect => SelectedChoice != null || SelectedBoundary != null;
    public string SelectLabel => SelectedBoundary is { } boundary
        ? $"Add {boundary.Name.ToLowerInvariant()}" : Title == "Add node" ? "Add recipe" : Title;
    public RecipePreview? Preview => SelectedChoice is { } choice ? _catalog.GetPreview(choice) : null;

    partial void OnSearchChanged(string value) => Filter();

    partial void OnSelectedChoiceChanged(RecipeChoice? value) {
        if (value != null) SelectedBoundary = null;
    }

    partial void OnSelectedBoundaryChanged(BoundaryChoice? value) {
        if (value != null) SelectedChoice = null;
    }

    private void Filter() {
        var terms = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        BoundaryMatches = _boundaries.Where(choice => terms.All(term =>
            choice.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase))).ToArray();
        Matches = _choices.Where(choice => terms.All(term =>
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
