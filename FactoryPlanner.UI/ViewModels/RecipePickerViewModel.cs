using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Definitions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

public sealed partial class RecipePickerViewModel : ViewModelBase {
    private readonly IReadOnlyList<RecipeChoice> _choices;
    private readonly RecipeCatalog _catalog;

    public RecipePickerViewModel(RecipeCatalog catalog, IReadOnlyList<RecipeChoice> choices,
        string title, string context, bool previewEnabled) {
        _catalog = catalog;
        _choices = choices;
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
    public partial RecipeChoice? SelectedChoice { get; set; }

    [ObservableProperty]
    public partial bool PreviewEnabled { get; set; }

    public string Summary => $"{Matches.Count} {(Matches.Count == 1 ? "recipe" : "recipes")}";
    public bool IsEmpty => Matches.Count == 0;
    public bool CanSelect => SelectedChoice != null;
    public RecipePreview? Preview => SelectedChoice is { } choice ? _catalog.GetPreview(choice) : null;

    partial void OnSearchChanged(string value) => Filter();

    private void Filter() {
        var terms = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Matches = _choices.Where(choice => terms.All(term =>
            choice.RecipeName.Contains(term, StringComparison.CurrentCultureIgnoreCase)
            || choice.MachineName.Contains(term, StringComparison.CurrentCultureIgnoreCase))).ToArray();
        SelectedChoice = Matches.FirstOrDefault();
    }

    public void MoveSelection(int step) {
        if (Matches.Count == 0) return;
        var index = SelectedChoice == null ? -1 : Matches.ToList().IndexOf(SelectedChoice);
        SelectedChoice = Matches[(index + step + Matches.Count) % Matches.Count];
    }
}
