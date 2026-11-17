using CommunityToolkit.Mvvm.ComponentModel;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.IconPacks;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

public sealed record PlanIconChoice(PlanIcon Icon, string Name, string Category, string? IconId) {
    public string? PresentationIconId => Icon is GameEntityPlanIcon entity
        ? EditorIconLibrary.ForEntity(entity.EntityKind switch {
            PlanIconEntityKind.Item => IconEntityKind.Item,
            PlanIconEntityKind.Machine => IconEntityKind.Machine,
            PlanIconEntityKind.Recipe => IconEntityKind.Recipe,
            _ => throw new ArgumentOutOfRangeException(nameof(Icon))
        }, entity.EntityId, IconId) : IconId;
    public bool HasIcon => PresentationIconId is not null;
}

public sealed record PlanIconKindFilter(string Label, string? Category);

public sealed partial class PlanIconPickerViewModel : ViewModelBase {
    public IReadOnlyList<PlanIconChoice> Choices { get; }

    public IReadOnlyList<PlanIconKindFilter> KindFilters { get; } = [
        new("All", null),
        new("Items", nameof(PlanIconEntityKind.Item)),
        new("Recipes", nameof(PlanIconEntityKind.Recipe)),
        new("Machines", nameof(PlanIconEntityKind.Machine))
    ];

    public PlanIconPickerViewModel(RecipeCatalog catalog, string gameId, PlanIcon current) {
        Choices = new[] { new PlanIconChoice(PlanIcon.Default, "Default plan icon", "Default", null) }
            .Concat(catalog.Items.Select(item => Choice(PlanIconEntityKind.Item, item.Id, item.Name, item.Icon)))
            .Concat(catalog.Recipes.Select(recipe => Choice(PlanIconEntityKind.Recipe, recipe.Id, recipe.Name, recipe.Icon)))
            .Concat(catalog.Machines.Select(machine => Choice(PlanIconEntityKind.Machine, machine.Id, machine.Name, machine.Icon)))
            .ToArray();
        SelectedChoice = Choices.FirstOrDefault(choice => choice.Icon == current);
        SelectedKind = KindFilters[0];

        PlanIconChoice Choice(PlanIconEntityKind kind, string id, string name, string? iconId) =>
            new(new GameEntityPlanIcon { GameId = gameId, EntityKind = kind, EntityId = id }, name, kind.ToString(), iconId);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredChoices))]
    [NotifyPropertyChangedFor(nameof(HasNoResults))]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilteredChoices))]
    [NotifyPropertyChangedFor(nameof(HasNoResults))]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    public partial PlanIconKindFilter SelectedKind { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    public partial PlanIconChoice? SelectedChoice { get; set; }


    public bool CanConfirm => SelectedChoice is not null;

    public IReadOnlyList<PlanIconChoice> FilteredChoices => Choices.Where(choice =>
        (choice.Icon == PlanIcon.Default || SelectedKind.Category is null || choice.Category == SelectedKind.Category)
        && (choice.Name.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase)
            || choice.Category.Contains(SearchText, StringComparison.CurrentCultureIgnoreCase))).ToArray();
    public bool HasNoResults => FilteredChoices.Count == 0;
    public bool HasResults => !HasNoResults;

    public static string? ResolveIcon(RecipeCatalog catalog, string gameId, PlanIcon icon) {
        if (icon is not GameEntityPlanIcon entity || entity.GameId != gameId) return null;
        return entity.EntityKind switch {
            PlanIconEntityKind.Item => catalog.Items.FirstOrDefault(item => item.Id == entity.EntityId)?.Icon,
            PlanIconEntityKind.Recipe => catalog.Recipes.FirstOrDefault(recipe => recipe.Id == entity.EntityId)?.Icon,
            PlanIconEntityKind.Machine => catalog.Machines.FirstOrDefault(machine => machine.Id == entity.EntityId)?.Icon,
            _ => null
        };
    }

    public static string? ResolvePresentationIcon(RecipeCatalog catalog, string gameId, PlanIcon icon) {
        if (icon is not GameEntityPlanIcon entity || entity.GameId != gameId) return null;
        var exists = entity.EntityKind switch {
            PlanIconEntityKind.Item => catalog.Items.Any(item => item.Id == entity.EntityId),
            PlanIconEntityKind.Machine => catalog.Machines.Any(machine => machine.Id == entity.EntityId),
            PlanIconEntityKind.Recipe => catalog.Recipes.Any(recipe => recipe.Id == entity.EntityId),
            _ => false
        };
        return exists ? new PlanIconChoice(icon, "", "", ResolveIcon(catalog, gameId, icon)).PresentationIconId : null;
    }
}
