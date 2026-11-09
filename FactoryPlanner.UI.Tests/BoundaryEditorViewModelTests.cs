using FactoryPlanner.Definitions;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class BoundaryEditorViewModelTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequiresAnItem(bool isSupply) {
        var model = new BoundaryEditorViewModel(Catalog(), isSupply) { RateText = "1" };
        Assert.Null(model.Validate());
        Assert.Equal("Choose an item.", model.Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1e999")]
    [InlineData("not a rate")]
    public void RejectsInvalidTargetRates(string text) {
        var model = new BoundaryEditorViewModel(Catalog(), false, "ore") { RateText = text };
        Assert.Null(model.Validate());
        Assert.Equal("Enter a non-negative rate.", model.Error);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1e999")]
    public void RejectsInvalidSupplyCaps(string text) {
        var model = new BoundaryEditorViewModel(Catalog(), true, "ore") { RateText = text };
        Assert.Null(model.Validate());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void EmptySupplyRateMeansUnlimited(string text) {
        var model = new BoundaryEditorViewModel(Catalog(), true, "ore", 10) { RateText = text };
        var result = Assert.IsType<BoundaryEdit>(model.Validate());
        Assert.Equal("ore", result.ItemId);
        Assert.Null(result.RatePerSecond);
    }

    [Theory]
    [InlineData(RateUnit.Second, false, 1)]
    [InlineData(RateUnit.Minute, false, 60)]
    [InlineData(RateUnit.Hour, false, 3600)]
    [InlineData(RateUnit.Second, true, 1)]
    [InlineData(RateUnit.Minute, true, 60)]
    [InlineData(RateUnit.Hour, true, 3600)]
    public void RatesRoundTripInDefinitionUnits(RateUnit unit, bool isSupply, double multiplier) {
        var model = new BoundaryEditorViewModel(Catalog(unit), isSupply, "ore", 1.25);
        Assert.True(model.CanChooseItem);
        Assert.Equal(1.25 * multiplier, double.Parse(model.RateText));
        Assert.Equal(1.25, model.Validate()!.RatePerSecond);
        model.RateText = "0";
        Assert.Equal(0d, model.Validate()!.RatePerSecond);
    }

    [Fact]
    public void CorrectingTheRateClearsTheError() {
        var model = new BoundaryEditorViewModel(Catalog(), false, "ore") { RateText = "-1" };
        Assert.Null(model.Validate());
        model.RateText = "1";
        Assert.NotNull(model.Validate());
        Assert.Null(model.Error);
    }

    [Fact]
    public void UnlimitedAndExactRatesStayInSyncWithoutClampingExactEntry() {
        var model = new BoundaryEditorViewModel(Catalog(), true, "ore");
        Assert.True(model.IsUnlimited);
        Assert.Equal("∞", model.RateText);
        Assert.Null(model.Validate()!.RatePerSecond);
        model.RateText = "1500";
        Assert.False(model.IsUnlimited);
        Assert.Equal(600, model.SliderValue);
        Assert.Equal(1500, model.Validate()!.RatePerSecond);
        model.IsUnlimited = true;
        Assert.Equal("∞", model.RateText);
        model.IsUnlimited = false;
        Assert.Equal("1500", model.RateText);
        model.IsUnlimited = true;
        model.SliderValue = 117;
        Assert.False(model.IsUnlimited);
        Assert.Equal("120", model.RateText);
        model.SetRate(240);
        Assert.Equal(240, model.Validate()!.RatePerSecond);
    }

    [Fact]
    public void SearchPreservesSelectionAndNamesPreference() {
        var model = new BoundaryEditorViewModel(Catalog(), false, showItemNames: false);
        model.SelectedItem = model.Items.Single(item => item.Id == "ore");
        model.SearchText = "missing";
        Assert.True(model.HasNoResults);
        Assert.NotNull(model.SelectedItem);
        model.SearchText = "oR";
        Assert.Single(model.FilteredItems);
        Assert.False(model.ShowItemNames);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExistingItemsArePreselectedButCanBeChangedUnlessExplicitlyLocked(bool supply) {
        var model = new BoundaryEditorViewModel(Catalog(), supply, "ore", 1.25);
        Assert.True(model.CanChooseItem);
        Assert.Equal("ore", model.SelectedItem!.Id);
        Assert.Equal(2, model.FilteredItems.Count);
        model.SelectedItem = model.Items.Single(item => item.Id == "plate");
        var edit = Assert.IsType<BoundaryEdit>(model.Validate());
        Assert.Equal("plate", edit.ItemId);
        Assert.Equal(1.25, edit.RatePerSecond);

        var locked = new BoundaryEditorViewModel(Catalog(), supply, "ore", lockItem: true);
        Assert.False(locked.CanChooseItem);
        Assert.Equal("ore", Assert.Single(locked.FilteredItems).Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SliderRoundsToIntegersButManualRatesStayExact(bool supply) {
        var model = new BoundaryEditorViewModel(Catalog(), supply, "ore");
        model.SliderValue = 10.2;
        Assert.Equal(10, model.Validate()!.RatePerSecond);
        model.SliderValue = 10.8;
        Assert.Equal(11, model.Validate()!.RatePerSecond);
        model.SliderValue = 117.25;
        Assert.Equal(120, model.Validate()!.RatePerSecond);
        model.RateText = "117.25";
        Assert.Equal(117.25, model.SliderValue);
        Assert.Equal(117.25, model.Validate()!.RatePerSecond);
        model.RateText = "1500.75";
        Assert.Equal(600, model.SliderValue);
        Assert.Equal(1500.75, model.Validate()!.RatePerSecond);
    }

    [Theory]
    [InlineData(true, "External supply")]
    [InlineData(false, "Production goal")]
    public void BoundaryChoicesUseDescriptiveNames(bool supply, string name) {
        Assert.Equal(name, new BoundaryChoice(supply).Name);
    }

    private static RecipeCatalog Catalog(RateUnit unit = RateUnit.Second) => new(new GameDefinitionDocument {
        SchemaVersion = 1,
        Revision = 1,
        Game = new DefinitionGameDocument { Id = "game", Version = "1", Variant = "standard" },
        RateUnit = unit,
        Items = [new DefinitionItemDocument { Id = "ore", Name = "Ore" },
            new DefinitionItemDocument { Id = "plate", Name = "Plate" }],
        Machines = [],
        Recipes = []
    });
}
