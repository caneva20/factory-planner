using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class PlanIconPickerViewModelTests {
    [Fact]
    public void ChoicesIncludeEachRecipeOnceAndMachinesWithoutRecipes() {
        var catalog = Catalog();
        var picker = new PlanIconPickerViewModel(catalog, "game", PlanIcon.Default);

        Assert.Equal(2, catalog.Choices.Count);
        Assert.Equal(7, picker.Choices.Count);
        Assert.Single(picker.Choices, choice => choice.Icon is GameEntityPlanIcon { EntityKind: PlanIconEntityKind.Recipe });
        Assert.Equal(3, picker.Choices.Count(choice => choice.Icon is GameEntityPlanIcon { EntityKind: PlanIconEntityKind.Machine }));
        Assert.Contains(picker.Choices, choice => choice.Icon is GameEntityPlanIcon { EntityId: "unused" });
        Assert.Equal(PlanIcon.Default, picker.SelectedChoice!.Icon);

        picker.SearchText = "SMELTING";
        Assert.Equal("Smelting", Assert.Single(picker.FilteredChoices).Name);
        picker.SearchText = "machine";
        Assert.Equal(3, picker.FilteredChoices.Count);
        picker.SearchText = "not-in-catalog";
        Assert.True(picker.HasNoResults);
    }

    [Fact]
    public void KindFilterNarrowsChoicesAndKeepsDefault() {
        var picker = new PlanIconPickerViewModel(Catalog(), "game", PlanIcon.Default);

        picker.SelectedKind = picker.KindFilters.Single(filter => filter.Label == "Machines");
        Assert.Equal(4, picker.FilteredChoices.Count);
        Assert.Contains(picker.FilteredChoices, choice => choice.Icon == PlanIcon.Default);
        Assert.DoesNotContain(picker.FilteredChoices, choice => choice.Category == "Recipe");

        picker.SearchText = "not-in-catalog";
        Assert.True(picker.HasNoResults);
        Assert.False(picker.HasResults);
    }

    [Theory]
    [InlineData(PlanIconEntityKind.Item, "ore", "ore-icon")]
    [InlineData(PlanIconEntityKind.Recipe, "smelt", "recipe-icon")]
    [InlineData(PlanIconEntityKind.Machine, "unused", "unused-icon")]
    public void ResolvesEachEntityKind(PlanIconEntityKind kind, string id, string expected) {
        Assert.Equal(expected, PlanIconPickerViewModel.ResolveIcon(Catalog(), "game", Icon(kind, id)));
    }

    [Theory]
    [InlineData(PlanIconEntityKind.Item)]
    [InlineData(PlanIconEntityKind.Recipe)]
    [InlineData(PlanIconEntityKind.Machine)]
    public void MissingEntitiesKeepTheirReferenceAndUseFallback(PlanIconEntityKind kind) {
        var icon = Icon(kind, "missing");
        var picker = new PlanIconPickerViewModel(Catalog(), "game", icon);

        Assert.Null(picker.SelectedChoice);
        Assert.Null(PlanIconPickerViewModel.ResolveIcon(Catalog(), "game", icon));
        Assert.Equal("missing", icon.EntityId);
    }

    [Fact]
    public void ForeignGameAndMissingIconMetadataUseFallback() {
        var foreign = Icon(PlanIconEntityKind.Item, "ore") with { GameId = "other-game" };
        Assert.Null(new PlanIconPickerViewModel(Catalog(), "game", foreign).SelectedChoice);
        Assert.Null(PlanIconPickerViewModel.ResolveIcon(Catalog(), "game", foreign));
        Assert.Null(PlanIconPickerViewModel.ResolveIcon(Catalog(), "game", PlanIcon.Default));
        Assert.Null(PlanIconPickerViewModel.ResolveIcon(Catalog(), "game", Icon(PlanIconEntityKind.Item, "no-icon")));
    }

    private static GameEntityPlanIcon Icon(PlanIconEntityKind kind, string id) => new() {
        GameId = "game", EntityKind = kind, EntityId = id
    };

    private static RecipeCatalog Catalog() => new(new GameDefinitionDocument {
        SchemaVersion = 1,
        Revision = 1,
        Game = new DefinitionGameDocument { Id = "game", Version = "1", Variant = "standard" },
        RateUnit = RateUnit.Second,
        Items = [new() { Id = "ore", Name = "Ore", Icon = "ore-icon" }, new() { Id = "no-icon", Name = "No icon" }],
        Machines = [
            new() { Id = "smelter", Name = "Smelter" },
            new() { Id = "foundry", Name = "Foundry" },
            new() { Id = "unused", Name = "Unused", Icon = "unused-icon" }
        ],
        Recipes = [new() {
            Id = "smelt", Name = "Smelting", Icon = "recipe-icon", MachineIds = ["smelter", "foundry"],
            Duration = 1, Inputs = [], Outputs = [new() { ItemId = "ore", Amount = 1 }]
        }]
    });
}
