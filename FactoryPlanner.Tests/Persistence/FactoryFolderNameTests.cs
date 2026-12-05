using FactoryPlanner.Persistence;

namespace FactoryPlanner.Tests.Persistence;

public sealed class FactoryFolderNameTests {
    [Theory]
    [InlineData("Main Base", "Main Base")]
    [InlineData("  Main Base  ", "Main Base")]
    [InlineData("Iron: Phase 1/2", "Iron- Phase 1-2")]
    [InlineData("What?*", "What--")]
    [InlineData("Line\tbreak", "Line-break")]
    [InlineData("Ending dots...", "Ending dots")]
    [InlineData("CON", "CON_")]
    [InlineData("nul.backup", "nul_.backup")]
    [InlineData("Console", "Console")]
    [InlineData("...", "")]
    [InlineData("   ", "")]
    public void ReplacesAndTrimsCharactersThatFolderNamesReject(string factoryName, string expected) {
        Assert.Equal(expected, FactoryFolderName.From(factoryName));
    }
}
