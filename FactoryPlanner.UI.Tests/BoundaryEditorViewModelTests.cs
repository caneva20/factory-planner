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
        Assert.False(model.CanChooseItem);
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

    private static RecipeCatalog Catalog(RateUnit unit = RateUnit.Second) => new(new GameDefinitionDocument {
        SchemaVersion = 1,
        Revision = 1,
        Game = new DefinitionGameDocument { Id = "game", Version = "1", Variant = "standard" },
        RateUnit = unit,
        Items = [new DefinitionItemDocument { Id = "ore", Name = "Ore" }],
        Machines = [],
        Recipes = []
    });
}
