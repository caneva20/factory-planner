using System.Text.Json;
using FactoryPlanner.Models;

namespace FactoryPlanner.Tests.Serialization;

public sealed class WorkspaceSerializationTests {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");

    [Fact]
    public void WorkspaceJsonContainsPlanReferencesWithoutPlanContent() {
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var first = new Plan(Guid.NewGuid(), "First", FactoryGame);
        var second = new Plan(Guid.NewGuid(), "Second", FactoryGame);
        workspace.AddPlan(first);
        workspace.AddPlan(second);

        var json = JsonSerializer.Serialize(workspace);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var planIds = root
            .GetProperty("PlanIds")
            .EnumerateArray()
            .Select(element => element.GetGuid())
            .ToArray();

        Assert.Equal([first.Id, second.Id], planIds);
        Assert.False(root.TryGetProperty("Plans", out _));
        Assert.False(json.Contains(first.Name, StringComparison.Ordinal));
        Assert.False(json.Contains(second.Name, StringComparison.Ordinal));
    }

    [Fact]
    public void SeparateDocumentsRestoreOneWorkspaceAggregate() {
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var first = new Plan(Guid.NewGuid(), "First", FactoryGame);

        var second = new Plan(
            Guid.NewGuid(),
            "Second",
            new GameReference("sample-game", "2.0", "experimental")
        );

        workspace.AddPlan(first);
        workspace.AddPlan(second);

        var workspaceJson = JsonSerializer.Serialize(workspace);
        var firstPlanJson = JsonSerializer.Serialize(first);
        var secondPlanJson = JsonSerializer.Serialize(second);

        var restored = JsonSerializer.Deserialize<FactoryWorkspace>(workspaceJson);
        Assert.NotNull(restored);
        Assert.Empty(restored.Plans);

        var restoredSecond = JsonSerializer.Deserialize<Plan>(secondPlanJson);
        var restoredFirst = JsonSerializer.Deserialize<Plan>(firstPlanJson);
        Assert.NotNull(restoredSecond);
        Assert.NotNull(restoredFirst);
        restored.AddPlan(restoredSecond);
        restored.AddPlan(restoredFirst);

        Assert.Equal(workspace.Id, restored.Id);
        Assert.Equal(workspace.Name, restored.Name);
        Assert.Equal(workspace.Game, restored.Game);
        Assert.Equal([first.Id, second.Id], restored.Plans.Select(plan => plan.Id));
    }

    [Fact]
    public void MissingPlanReferencesSurviveAnotherWorkspaceRoundTrip() {
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", FactoryGame);
        var available = new Plan(Guid.NewGuid(), "Available", FactoryGame);
        var missing = new Plan(Guid.NewGuid(), "Missing", FactoryGame);
        workspace.AddPlan(available);
        workspace.AddPlan(missing);

        var originalJson = JsonSerializer.Serialize(workspace);
        var restored = JsonSerializer.Deserialize<FactoryWorkspace>(originalJson);
        Assert.NotNull(restored);

        restored.AddPlan(available);
        var savedAgainJson = JsonSerializer.Serialize(restored);

        Assert.Equal(GetPlanIds(originalJson), GetPlanIds(savedAgainJson));
        Assert.Equal([available], restored.Plans);
    }

    [Fact]
    public void WorkspaceJsonRejectsDuplicatePlanReferences() {
        var planId = Guid.NewGuid();

        var json = JsonSerializer.Serialize(new {
            Id = Guid.NewGuid(),
            Name = "Factory",
            Game = FactoryGame,
            PlanIds = new[] { planId, planId }
        });

        Assert.Throws<ArgumentException>(() => JsonSerializer.Deserialize<FactoryWorkspace>(json));
    }

    private static Guid[] GetPlanIds(string json) {
        using var document = JsonDocument.Parse(json);

        return document.RootElement
            .GetProperty("PlanIds")
            .EnumerateArray()
            .Select(element => element.GetGuid())
            .ToArray();
    }
}
