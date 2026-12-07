using FactoryGraph.Contracts;
using FactoryPlanner.Calculation;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using PlanMode = FactoryPlanner.Models.PlanningMode;

namespace FactoryPlanner.Tests.Calculation;

public sealed class FactoryGraphCalculationTests {
    [Theory]
    [InlineData(SolveStatus.Optimal, PlanCalculationStatus.Optimal)]
    [InlineData(SolveStatus.Feasible, PlanCalculationStatus.Feasible)]
    [InlineData(SolveStatus.InvalidRequest, PlanCalculationStatus.InvalidPlan)]
    [InlineData(SolveStatus.Infeasible, PlanCalculationStatus.Infeasible)]
    [InlineData(SolveStatus.Unbounded, PlanCalculationStatus.Unbounded)]
    [InlineData(SolveStatus.Failed, PlanCalculationStatus.Failed)]
    public void FacadeMapsTypedStatuses(SolveStatus status, PlanCalculationStatus expected) {
        var (plan, _, _, _) = CreatePlan();
        var service = new PlanCalculationService(CreateDefinition(),
            new FactoryGraphCalculator(_ => new SolveResult(status, null, [], [])));

        var feedback = service.Calculate(service.Capture(plan));

        Assert.Equal(expected, feedback.Status);
        Assert.Empty(feedback.MachineCounts);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1.25)]
    public void FacadeReturnsDecimalCountsWithoutChangingAuthoredCounts(double count) {
        var (plan, recipe, _, target) = CreatePlan();
        recipe.MachineCount = 99.75m;
        target.Rate = count / 2;
        var service = new PlanCalculationService(CreateDefinition());

        var feedback = service.Calculate(service.Capture(plan));

        Assert.Equal(PlanCalculationStatus.Optimal, feedback.Status);
        Assert.Equal((decimal)count, feedback.MachineCounts[recipe.Id]);
        Assert.Equal(99.75m, recipe.MachineCount);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-1)]
    [InlineData(double.MaxValue)]
    public void FacadeRejectsInvalidComputedCounts(double count) {
        var (plan, _, _, _) = CreatePlan();
        var solved = Calculate(plan).Solve;
        var graph = solved.Graph!;
        var result = solved with { Graph = graph with {
            MachineGroups = [graph.MachineGroups[0] with { EffectiveMachineCount = count }]
        } };
        var service = new PlanCalculationService(CreateDefinition(), new FactoryGraphCalculator(_ => result));

        var feedback = service.Calculate(service.Capture(plan));

        Assert.Equal(PlanCalculationStatus.Failed, feedback.Status);
        Assert.Empty(feedback.MachineCounts);
        Assert.Equal(PlanDiagnosticCodes.CalculationFailed, Assert.Single(feedback.Diagnostics).Code);
    }

    [Theory]
    [InlineData(DiagnosticSeverity.Information, PlanDiagnosticSeverity.Information)]
    [InlineData(DiagnosticSeverity.Warning, PlanDiagnosticSeverity.Warning)]
    [InlineData(DiagnosticSeverity.Error, PlanDiagnosticSeverity.Error)]
    public void FacadePreservesDiagnosticsIncludingUnmappedReferences(
        DiagnosticSeverity severity, PlanDiagnosticSeverity expected) {
        var (plan, recipe, _, _) = CreatePlan();
        var mapped = new GraphElementReference(GraphElementKind.MachineGroup, recipe.Id);
        var unknown = new GraphElementReference(GraphElementKind.MachineGroup, Guid.NewGuid());
        var service = new PlanCalculationService(CreateDefinition(), new FactoryGraphCalculator(_ =>
            new SolveResult(SolveStatus.Failed, null, [
                new SolveDiagnostic("mapped", severity, "Mapped message", [mapped, mapped, unknown]),
                new SolveDiagnostic("unmapped", severity, "Plan message", [unknown])
            ], [])));

        var feedback = service.Calculate(service.Capture(plan));

        Assert.Collection(feedback.Diagnostics,
            diagnostic => {
                Assert.Equal("mapped", diagnostic.Code);
                Assert.Equal(expected, diagnostic.Severity);
                Assert.Equal("Mapped message", diagnostic.Message);
                Assert.Equal(recipe.Id, Assert.Single(diagnostic.Elements).NodeId);
            },
            diagnostic => {
                Assert.Equal("unmapped", diagnostic.Code);
                Assert.Equal(expected, diagnostic.Severity);
                Assert.Equal("Plan message", diagnostic.Message);
                Assert.Empty(diagnostic.Elements);
            });
    }

    [Fact]
    public void CapturePassesExpectedOutputAmount() {
        var (plan, _, _, _) = CreatePlan();
        var definition = CreateDefinition();
        definition = definition with {
            Recipes = [definition.Recipes[0] with {
                Outputs = [new DefinitionStackDocument { ItemId = "plate", Amount = 2, Chance = 0.25 }]
            }]
        };

        var snapshot = new PlanCalculationSnapshotFactory(definition).Capture(plan);

        var request = Assert.IsType<SolveRequest>(Assert.Single(snapshot.Lines).Request);
        Assert.Equal(0.5, Assert.Single(Assert.Single(request.Graph.Recipes).Outputs).Amount);
    }

    [Fact]
    public void CaptureUsesPerSecondActivityAndStableIdentities() {
        var (plan, recipe, supply, target) = CreatePlan();

        var snapshot = Capture(plan);
        var request = Assert.IsType<SolveRequest>(Assert.Single(snapshot.Lines).Request);
        var group = Assert.Single(request.Graph.MachineGroups);
        Assert.Equal(recipe.Id, group.Id);
        Assert.Equal(0.5, group.ActivityRatePerMachine);
        Assert.Null(group.AvailableMachineCount);
        Assert.Null(group.ActivityCapacity);
        Assert.Equal(supply.Id, Assert.Single(request.Graph.Supplies).Id);
        Assert.Equal(target.Id, Assert.Single(request.Targets).Id);
        Assert.Equal(plan.Connections[1].Id, Assert.Single(request.Graph.ProductOutlets).Id);
        Assert.Equal(recipe.Id, snapshot.Elements[new GraphElementReference(GraphElementKind.MachineGroup, recipe.Id)].NodeId);
    }

    [Fact]
    public void TargetDrivenComputesFractionalCountsWithoutChangingAuthoredCount() {
        var (plan, recipe, _, _) = CreatePlan();
        recipe.MachineCount = 99;

        var result = Calculate(plan);

        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Equal(5, Assert.Single(result.Solve.Graph!.MachineGroups).EffectiveMachineCount, 6);
        Assert.Equal(99m, recipe.MachineCount);
        Assert.Equal(5, Assert.Single(result.Solve.Graph.Supplies).ProvidedRate, 6);
        Assert.Empty(result.Overflow);
    }

    [Fact]
    public void CapacityDrivenPreservesFractionalCapacity() {
        var (plan, recipe, _, _) = CreatePlan();
        plan.Settings = new PlanSettings {
            Mode = PlanMode.CapacityDriven, Objective = PlanningObjective.MaximizeTargetOutput
        };
        recipe.MachineCount = 1.25m;

        var snapshot = Capture(plan);
        var group = Assert.Single(RequestOf(snapshot).Graph.MachineGroups);
        Assert.Equal(0.625, group.ActivityCapacity);
        Assert.Null(group.AvailableMachineCount);
        var result = new FactoryGraphCalculator().Calculate(snapshot);

        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Equal(0.625, Assert.Single(result.Solve.Graph!.Targets).AchievedRate, 6);
        Assert.Equal(1.25, Assert.Single(result.Solve.Graph.MachineGroups).EffectiveMachineCount, 6);
    }

    [Fact]
    public void SupplyLimitCannotBeBypassedByOverflow() {
        var (plan, _, supply, _) = CreatePlan();
        supply.MaximumRate = 4;

        var result = Calculate(plan);

        Assert.Equal(SolveStatus.Infeasible, result.Solve.Status);
        Assert.Empty(result.Overflow);
    }

    [Fact]
    public void MissingInputBecomesAnUnlimitedFallbackSupplyWithAWarning() {
        var (plan, recipe, supply, _) = CreatePlan();
        plan.Nodes.Remove(supply);
        plan.Connections.RemoveAt(0);

        var snapshot = Capture(plan);
        var line = Assert.Single(snapshot.Lines);
        var implicitSupply = Assert.Single(RequestOf(snapshot).Graph.Supplies);
        Assert.True(implicitSupply.IsFallback);
        Assert.Null(implicitSupply.Capacity);
        var warning = Assert.Single(line.Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.MissingSupply);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("No supply connected. Using unlimited supply.", warning.Message);
        var element = snapshot.Elements[Assert.Single(warning.Elements)];
        Assert.Equal(recipe.Id, element.NodeId);
        Assert.Equal(((InputPort)recipe.InputPorts[0]).Id, element.PortId);
        var result = new FactoryGraphCalculator().Calculate(snapshot);
        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Equal(5, Assert.Single(result.Solve.Graph!.Supplies).ProvidedRate, 6);
    }

    [Fact]
    public void DisconnectedTargetBlocksOnlyItsOwnLine() {
        var (plan, recipe, _, _) = CreatePlan();
        plan.Connections.RemoveAt(1);

        var result = Calculate(plan);

        Assert.Equal(SolveStatus.InvalidRequest, result.Solve.Status);
        var error = Assert.Single(result.Solve.Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.DisconnectedBoundary);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Equal("Connect target to a recipe.", error.Message);
        Assert.Equal(recipe.Id, Assert.Single(result.Solve.Graph!.MachineGroups).Id);
    }

    [Fact]
    public void DisconnectedSupplyIsAWarningThatDoesNotBlockTheLine() {
        var (plan, _, _, _) = CreatePlan();
        plan.Nodes.Add(new SupplyNode("ore", new Position(0, 100)));

        var result = Calculate(plan);

        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        var warning = Assert.Single(result.Solve.Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.DisconnectedBoundary);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("Connect supply to a recipe.", warning.Message);
    }

    [Fact]
    public void BrokenLineDoesNotBlankAnIndependentLine() {
        var (plan, healthy, _, _) = CreatePlan();
        var broken = new RecipeNode("smelter", "missing-recipe", new Position(100, 200)) {
            InputPorts = [new InputPort("Ore")],
            OutputPorts = [new OutputPort("Plate")]
        };
        var brokenTarget = new TargetNode("plate", 1, new Position(200, 200));
        plan.Nodes.AddRange([broken, brokenTarget]);
        plan.Connections.Add(new NodeConnection(broken, 0, brokenTarget, 0));
        var service = new PlanCalculationService(CreateDefinition());

        var feedback = service.Calculate(service.Capture(plan));

        Assert.Equal(PlanCalculationStatus.InvalidPlan, feedback.Status);
        Assert.Equal(5m, feedback.MachineCounts[healthy.Id]);
        Assert.DoesNotContain(broken.Id, feedback.MachineCounts.Keys);
        Assert.Contains(feedback.Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.InvalidRecipe);
    }

    [Fact]
    public void InfeasibleLineDoesNotBlankAnIndependentLine() {
        var (plan, healthy, _, _) = CreatePlan();
        var limited = CreateRecipe();
        var limitedSupply = new SupplyNode("ore", new Position(0, 200)) { MaximumRate = 1 };
        var limitedTarget = new TargetNode("plate", 2.5, new Position(200, 200));
        plan.Nodes.AddRange([limitedSupply, limited, limitedTarget]);
        plan.Connections.Add(new NodeConnection(limitedSupply, 0, limited, 0));
        plan.Connections.Add(new NodeConnection(limited, 0, limitedTarget, 0));
        var service = new PlanCalculationService(CreateDefinition());

        var feedback = service.Calculate(service.Capture(plan));

        Assert.Equal(PlanCalculationStatus.Infeasible, feedback.Status);
        Assert.Equal(5m, feedback.MachineCounts[healthy.Id]);
        Assert.DoesNotContain(limited.Id, feedback.MachineCounts.Keys);
    }

    [Fact]
    public void EachGraphReportsItsOwnStatusAndNodes() {
        var (plan, healthy, healthySupply, healthyTarget) = CreatePlan();
        var limited = CreateRecipe();
        var limitedSupply = new SupplyNode("ore", new Position(0, 200)) { MaximumRate = 1 };
        var limitedTarget = new TargetNode("plate", 2.5, new Position(200, 200));
        plan.Nodes.AddRange([limitedSupply, limited, limitedTarget]);
        plan.Connections.Add(new NodeConnection(limitedSupply, 0, limited, 0));
        plan.Connections.Add(new NodeConnection(limited, 0, limitedTarget, 0));
        var service = new PlanCalculationService(CreateDefinition());

        var feedback = service.Calculate(service.Capture(plan));

        var good = Assert.Single(feedback.Graphs, graph => graph.NodeIds.Contains(healthy.Id));
        var bad = Assert.Single(feedback.Graphs, graph => graph.NodeIds.Contains(limited.Id));
        Assert.Equal(2, feedback.Graphs.Count);
        Assert.Equivalent(new[] { healthySupply.Id, healthy.Id, healthyTarget.Id }, good.NodeIds);
        Assert.Equivalent(new[] { limitedSupply.Id, limited.Id, limitedTarget.Id }, bad.NodeIds);
        Assert.Equal(PlanCalculationStatus.Optimal, good.Status);
        Assert.False(good.HasProblem);
        Assert.Equal(PlanCalculationStatus.Infeasible, bad.Status);
        Assert.True(bad.HasProblem);
    }

    [Fact]
    public void PlanWideErrorBlocksEveryLine() {
        var (plan, _, _, _) = CreatePlan();
        plan.Settings = new PlanSettings { Mode = PlanMode.CapacityDriven, Objective = PlanningObjective.MinimizeSurplus };
        var calls = 0;
        var calculator = new FactoryGraphCalculator(_ => {
            calls++;
            throw new InvalidOperationException();
        });

        var result = calculator.Calculate(Capture(plan));

        Assert.Equal(0, calls);
        Assert.Equal(SolveStatus.InvalidRequest, result.Solve.Status);
        var error = Assert.Single(result.Solve.Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.InvalidSettings);
        Assert.Equal("Planning mode and objective conflict.", error.Message);
    }

    [Fact]
    public void SnapshotDoesNotObserveLaterPlanOrDefinitionEdits() {
        var definition = CreateDefinition();
        var factory = new PlanCalculationSnapshotFactory(definition);
        var (plan, recipe, supply, target) = CreatePlan();
        var snapshot = factory.Capture(plan);

        recipe.MachineCount = 12;
        supply.MaximumRate = 0;
        target.Rate = 100;
        plan.Connections.Clear();
        plan.Nodes.Clear();

        var result = new FactoryGraphCalculator().Calculate(snapshot);
        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Equal(2.5, Assert.Single(result.Solve.Graph!.Targets).AchievedRate, 6);
        Assert.Equal(5, Assert.Single(result.Solve.Graph.Supplies).ProvidedRate, 6);
    }

    [Fact]
    public void IdenticalRecipesRemainSeparateGroupsWithoutImplicitItemTransfers() {
        var (plan, _, _, _) = CreatePlan();
        var second = CreateRecipe();
        var target = new TargetNode("plate", 1, new Position(300, 0));
        plan.Nodes.AddRange([second, target]);
        plan.Connections.Add(new NodeConnection(second, 0, target, 0));

        var snapshot = Capture(plan);

        Assert.Equal(2, snapshot.Lines.Count);
        Assert.Equal(2, snapshot.Lines.SelectMany(line => line.Request!.Graph.MachineGroups).Select(group => group.Id).Distinct().Count());
        Assert.All(snapshot.Lines, line => Assert.Single(line.Request!.Graph.MachineGroups));
    }

    [Theory]
    [InlineData(SolveStatus.Optimal)]
    [InlineData(SolveStatus.Feasible)]
    [InlineData(SolveStatus.InvalidRequest)]
    [InlineData(SolveStatus.Unbounded)]
    [InlineData(SolveStatus.Failed)]
    public void OnlyInfeasibleResultsMayRetry(SolveStatus status) {
        var (plan, _, _, _) = CreatePlan();
        var calls = 0;
        var calculator = new FactoryGraphCalculator(_ => {
            calls++;
            return new SolveResult(status, null, [], []);
        });

        var result = calculator.Calculate(Capture(plan));

        Assert.Equal(1, calls);
        Assert.Equal(status, result.Solve.Status);
    }

    [Fact]
    public void RetryOnlyAddsOverflowOutletsAndSuppressesZeroFlowWarnings() {
        var (plan, _, supply, _) = CreatePlan();
        supply.MaximumRate = 6;
        var snapshot = Capture(plan);
        var requests = new List<SolveRequest>();
        var calculator = new FactoryGraphCalculator(request => {
            requests.Add(request);
            return requests.Count == 1
                ? new SolveResult(SolveStatus.Infeasible, null, [], [])
                : new FactoryGraphCalculator().Calculate(snapshot with { Lines = [new PlanCalculationLine(request, [], [], [])] }).Solve;
        });

        var result = calculator.Calculate(snapshot);

        Assert.Equal(2, requests.Count);
        Assert.Same(requests[0].Graph.MachineGroups, requests[1].Graph.MachineGroups);
        Assert.Same(requests[0].Graph.Supplies, requests[1].Graph.Supplies);
        Assert.Same(requests[0].Targets, requests[1].Targets);
        Assert.Same(requests[0].Options, requests[1].Options);
        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Empty(result.Overflow);
        Assert.DoesNotContain(result.Solve.Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.Overflow);
    }

    [Fact]
    public void ConnectedCoproductOverflowRetriesAndWarnsOnActualFlow() {
        var definition = CreateDefinition(coproduct: true);
        definition = definition with {
            Recipes = [.. definition.Recipes, new DefinitionRecipeDocument {
                Id = "recycle", Name = "Recycle", MachineIds = ["smelter"], Duration = 1,
                Inputs = [new DefinitionStackDocument { ItemId = "slag", Amount = 1 }, new DefinitionStackDocument { ItemId = "ore", Amount = 1 }],
                Outputs = [new DefinitionStackDocument { ItemId = "plate", Amount = 1 }]
            }]
        };
        var (plan, recipe, _, _) = CreatePlan(coproduct: true);
        var consumer = new RecipeNode("smelter", "recycle", new Position(200, 100)) {
            InputPorts = [new InputPort("Slag"), new InputPort("Ore")],
            OutputPorts = [new OutputPort("Plate")]
        };
        var limitedSupply = new SupplyNode("ore", new Position(100, 100)) { MaximumRate = 1 };
        var byproductTarget = new TargetNode("plate", 1, new Position(300, 100));
        plan.Nodes.AddRange([consumer, limitedSupply, byproductTarget]);
        plan.Connections.Add(new NodeConnection(recipe, 1, consumer, 0));
        plan.Connections.Add(new NodeConnection(limitedSupply, 0, consumer, 1));
        plan.Connections.Add(new NodeConnection(consumer, 0, byproductTarget, 0));
        var snapshot = new PlanCalculationSnapshotFactory(definition).Capture(plan);

        var result = new FactoryGraphCalculator().Calculate(snapshot);

        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        var overflow = Assert.Single(result.Overflow);
        Assert.Equal("slag", overflow.ItemId);
        Assert.Equal(1.5, overflow.FlowRate, 6);
        var warning = Assert.Single(result.Solve.Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.Overflow);
        Assert.Equal("Output exceeds demand.", warning.Message);
        Assert.Equal(((OutputPort)recipe.OutputPorts[1]).Id,
            result.Elements[Assert.Single(warning.Elements)].PortId);
        Assert.Equal(5, result.Solve.Graph!.MachineGroups.Single(group => group.Id == recipe.Id).EffectiveMachineCount, 6);
    }

    [Fact]
    public void UnconnectedCoproductIsOrdinarySurplusWithoutOverflowWarning() {
        var (plan, _, _, _) = CreatePlan(coproduct: true);
        var snapshot = new PlanCalculationSnapshotFactory(CreateDefinition(coproduct: true)).Capture(plan);

        var result = new FactoryGraphCalculator().Calculate(snapshot);

        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Equal(2.5, Assert.Single(result.Solve.Graph!.SurplusOutlets).FlowRate, 6);
        Assert.Empty(result.Overflow);
    }

    [Fact]
    public void DuplicateItemStacksUseAggregateBalancesWithoutFalsePortAttribution() {
        var definition = CreateDefinition();
        definition = definition with {
            Recipes = [definition.Recipes[0] with {
                Inputs = [.. definition.Recipes[0].Inputs, new DefinitionStackDocument { ItemId = "ore", Amount = 2 }],
                Outputs = [.. definition.Recipes[0].Outputs, new DefinitionStackDocument { ItemId = "plate", Amount = 1 }]
            }]
        };
        var plan = new Plan(Guid.NewGuid(), "Duplicates", new GameReference("sample-game", "1", "standard"));
        var recipe = new RecipeNode("smelter", "plate", new Position(100, 0)) {
            InputPorts = [new InputPort("Ore"), new InputPort("Ore")],
            OutputPorts = [new OutputPort("Plate"), new OutputPort("Plate")]
        };
        var supply = new SupplyNode("ore", new Position(0, 0));
        var target = new TargetNode("plate", 2.5, new Position(200, 0));
        plan.Nodes.AddRange([recipe, supply, target]);
        plan.Connections.Add(new NodeConnection(supply, 0, recipe, 0));
        plan.Connections.Add(new NodeConnection(recipe, 0, target, 0));

        var snapshot = new PlanCalculationSnapshotFactory(definition).Capture(plan);
        var surplus = Assert.Single(RequestOf(snapshot).Graph.SurplusOutlets);
        Assert.Null(snapshot.Elements[new GraphElementReference(GraphElementKind.SurplusOutlet, surplus.Id)].PortId);
        Assert.Empty(Assert.Single(snapshot.Lines).OverflowOutlets);
        Assert.DoesNotContain(Assert.Single(snapshot.Lines).Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.MissingSupply);
        var result = new FactoryGraphCalculator().Calculate(snapshot);
        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Equal(5, Assert.Single(result.Solve.Graph!.Supplies).ProvidedRate, 6);
        Assert.Equal(2.5, Assert.Single(result.Solve.Graph.MachineGroups).EffectiveMachineCount, 6);
    }

    [Fact]
    public void NoInputRecipeIsAValidSourceWithoutExternalSupply() {
        var definition = CreateDefinition();
        definition = definition with { Recipes = [definition.Recipes[0] with { Inputs = [] }] };
        var plan = new Plan(Guid.NewGuid(), "Source", new GameReference("sample-game", "1", "standard"));
        var source = new RecipeNode("smelter", "plate", new Position(0, 0)) { OutputPorts = [new OutputPort("Plate")] };
        var target = new TargetNode("plate", 2.5, new Position(100, 0));
        plan.Nodes.AddRange([source, target]);
        plan.Connections.Add(new NodeConnection(source, 0, target, 0));

        var result = new FactoryGraphCalculator().Calculate(new PlanCalculationSnapshotFactory(definition).Capture(plan));

        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Empty(result.Solve.Graph!.Supplies);
        Assert.DoesNotContain(result.Solve.Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.MissingSupply);
    }

    [Fact]
    public void PortDefinitionPositionOverridesCachedPresentationItem() {
        var (plan, recipe, _, _) = CreatePlan();
        ((InputPort)recipe.InputPorts[0]).ItemId = "wrong";
        ((OutputPort)recipe.OutputPorts[0]).ItemId = "wrong";

        var result = Calculate(plan);

        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Equal("ore", Assert.Single(result.Solve.Graph!.Supplies).ItemId);
        Assert.Equal("plate", Assert.Single(result.Solve.Graph.ProductOutlets).ItemId);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidBoundaryRatesReturnTypedDiagnostics(double rate) {
        var (plan, _, supply, _) = CreatePlan();
        supply.MaximumRate = rate;

        var result = Calculate(plan);

        Assert.Equal(SolveStatus.InvalidRequest, result.Solve.Status);
        Assert.Contains(result.Solve.Diagnostics, diagnostic => diagnostic.Code == PlanDiagnosticCodes.InvalidBoundary);
    }

    [Fact]
    public void SupplySharedByTwoRecipesBecomesOneSupplyWithOneLimit() {
        var (plan, first, supply, target) = CreatePlan();
        var second = CreateRecipe();
        supply.MaximumRate = 6;
        plan.Nodes.Add(second);
        plan.Connections.Add(new NodeConnection(supply, 0, second, 0));
        plan.Connections.Add(new NodeConnection(second, 0, target, 0));

        var snapshot = Capture(plan);
        var request = RequestOf(snapshot);
        var graphSupply = Assert.Single(request.Graph.Supplies);
        Assert.Equal([first.Id, second.Id], graphSupply.DestinationMachineGroupIds);
        Assert.Equal(6, graphSupply.Capacity);

        var result = new FactoryGraphCalculator().Calculate(snapshot);
        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Equal(5, Assert.Single(result.Solve.Graph!.Supplies).ProvidedRate, 6);
    }

    [Fact]
    public void TargetFedByTwoRecipesBecomesOneTargetWithBothOutlets() {
        var (plan, _, _, target) = CreatePlan();
        var second = CreateRecipe();
        plan.Nodes.Add(second);
        plan.Connections.Add(new NodeConnection(second, 0, target, 0));

        var snapshot = Capture(plan);
        var graphTarget = Assert.Single(RequestOf(snapshot).Targets);
        Assert.Equal(plan.Connections.Where(connection => connection.InputNode == target).Select(connection => connection.Id),
            graphTarget.ProductOutletIds);

        var result = new FactoryGraphCalculator().Calculate(snapshot);
        Assert.Equal(SolveStatus.Optimal, result.Solve.Status);
        Assert.Equal(2.5, Assert.Single(result.Solve.Graph!.Targets).AchievedRate, 6);
    }

    private static SolveRequest RequestOf(PlanCalculationSnapshot snapshot) => Assert.Single(snapshot.Lines).Request!;

    private static PlanCalculationSnapshot Capture(Plan plan) =>
        new PlanCalculationSnapshotFactory(CreateDefinition()).Capture(plan);

    private static PlanCalculationResult Calculate(Plan plan) => new FactoryGraphCalculator().Calculate(Capture(plan));

    private static RecipeNode CreateRecipe(bool coproduct = false) => new("smelter", "plate", new Position(100, 0)) {
        InputPorts = [new InputPort("Ore")],
        OutputPorts = coproduct ? [new OutputPort("Plate"), new OutputPort("Slag")] : [new OutputPort("Plate")]
    };

    private static (Plan Plan, RecipeNode Recipe, SupplyNode Supply, TargetNode Target) CreatePlan(bool coproduct = false) {
        var plan = new Plan(Guid.NewGuid(), "Production", new GameReference("sample-game", "1", "standard"));
        var recipe = CreateRecipe(coproduct);
        var supply = new SupplyNode("ore", new Position(0, 0));
        var target = new TargetNode("plate", 2.5, new Position(200, 0));
        plan.Nodes.AddRange([supply, recipe, target]);
        plan.Connections.Add(new NodeConnection(supply, 0, recipe, 0));
        plan.Connections.Add(new NodeConnection(recipe, 0, target, 0));
        return (plan, recipe, supply, target);
    }

    private static GameDefinitionDocument CreateDefinition(bool coproduct = false) => new() {
        SchemaVersion = GameDefinitionDocument.CurrentSchemaVersion,
        Revision = 1,
        Game = new DefinitionGameDocument { Id = "sample-game", Version = "1", Variant = "standard" },
        RateUnit = RateUnit.Minute,
        Items = [
            new DefinitionItemDocument { Id = "ore", Name = "Ore" },
            new DefinitionItemDocument { Id = "plate", Name = "Plate" },
            new DefinitionItemDocument { Id = "slag", Name = "Slag" }
        ],
        Machines = [new DefinitionMachineDocument { Id = "smelter", Name = "Smelter", Speed = 1 }],
        Recipes = [new DefinitionRecipeDocument {
            Id = "plate", Name = "Plate", MachineIds = ["smelter"], Duration = 2,
            Inputs = [new DefinitionStackDocument { ItemId = "ore", Amount = 2 }],
            Outputs = coproduct
                ? [new DefinitionStackDocument { ItemId = "plate", Amount = 1 }, new DefinitionStackDocument { ItemId = "slag", Amount = 1 }]
                : [new DefinitionStackDocument { ItemId = "plate", Amount = 1 }]
        }]
    };
}
