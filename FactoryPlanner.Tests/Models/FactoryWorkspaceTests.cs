using FactoryPlanner.Models;

namespace FactoryPlanner.Tests.Models;

public sealed class FactoryWorkspaceTests {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");

    [Fact]
    public void MultipleFactoriesCanUseTheSameGame() {
        var first = new FactoryWorkspace(Guid.NewGuid(), "First", FactoryGame);
        var second = new FactoryWorkspace(Guid.NewGuid(), "Second", FactoryGame);

        Assert.Equal(first.Game, second.Game);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void FactoryContainsMultipleIndependentlyIdentifiedPlans() {
        var factory = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var first = new Plan(Guid.NewGuid(), "First", FactoryGame);
        var second = new Plan(Guid.NewGuid(), "Second", FactoryGame);

        factory.AddPlan(first);
        factory.AddPlan(second);

        Assert.Equal([first, second], factory.Plans);
    }

    [Fact]
    public void FactoryAcceptsVersionAndVariantMismatches() {
        var factory = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);

        var plan = new Plan(
            Guid.NewGuid(),
            "Imported",
            new GameReference("sample-game", "2.0", "experimental")
        );

        factory.AddPlan(plan);

        Assert.NotEqual(factory.Game, plan.Game);
        Assert.Contains(plan, factory.Plans);
    }

    [Fact]
    public void FactoryRejectsPlansFromAnotherGame() {
        var factory = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);

        var plan = new Plan(
            Guid.NewGuid(),
            "Other game",
            new GameReference("other-game", "1.0", "standard")
        );

        Assert.Throws<ArgumentException>(() => factory.AddPlan(plan));
        Assert.Empty(factory.Plans);
    }

    [Fact]
    public void FactoryRejectsDuplicatePlanIdentities() {
        var factory = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var planId = Guid.NewGuid();

        factory.AddPlan(new Plan(planId, "First", FactoryGame));

        Assert.Throws<InvalidOperationException>(() => factory.AddPlan(new Plan(planId, "Duplicate", FactoryGame))
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void FactoryRequiresAName(string name) {
        Assert.Throws<ArgumentException>(() => new FactoryWorkspace(Guid.NewGuid(), name, FactoryGame)
        );
    }

    [Fact]
    public void PlanRequiresAnIdentity() {
        Assert.Throws<ArgumentException>(() => new Plan(Guid.Empty, "Plan", FactoryGame));
    }
}
