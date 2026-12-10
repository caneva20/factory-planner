using System.Collections.Frozen;
using FactoryGraph.Contracts;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using GraphMode = FactoryGraph.Contracts.PlanningMode;
using PlanMode = FactoryPlanner.Models.PlanningMode;

namespace FactoryPlanner.Calculation;

public sealed class PlanCalculationSnapshotFactory {
    private readonly GameDefinitionDocument _definition;
    private readonly FrozenDictionary<string, DefinitionRecipeDocument> _recipes;
    private readonly FrozenDictionary<string, DefinitionMachineDocument> _machines;
    private readonly FrozenSet<string> _items;
    private readonly FrozenSet<string> _powerItems;
    private readonly MachineSetupResolver _setups;

    public PlanCalculationSnapshotFactory(GameDefinitionDocument definition) {
        _definition = definition;
        _recipes = definition.Recipes.ToFrozenDictionary(recipe => recipe.Id);
        _machines = definition.Machines.ToFrozenDictionary(machine => machine.Id);
        _items = definition.Items.Select(item => item.Id).ToFrozenSet();
        _powerItems = definition.Items.Where(item => item.Kind == ItemKind.Power).Select(item => item.Id).ToFrozenSet();
        _setups = new MachineSetupResolver(definition);
    }

    public PlanCalculationSnapshot Capture(Plan plan) {
        var diagnostics = new List<SolveDiagnostic>();
        var elements = new Dictionary<GraphElementReference, PlanElementReference>();
        var groups = new List<MachineGroup>();
        var variants = new Dictionary<string, Recipe>();
        var connections = new List<ItemConnection>();
        var supplies = new List<Supply>();
        var products = new List<ProductOutlet>();
        var targets = new List<Target>();
        var surplus = new List<SurplusOutlet>();
        var overflow = new List<SurplusOutlet>();
        var ports = new Dictionary<IPort, Endpoint>(ReferenceEqualityComparer.Instance);
        var ids = new HashSet<Guid>();
        var nodes = plan.Nodes.ToHashSet(ReferenceEqualityComparer.Instance);

        void Error(string code, string message, GraphElementReference? element = null) {
            diagnostics.Add(new SolveDiagnostic(code, DiagnosticSeverity.Error, message, element == null ? [] : [element]));
        }

        void Register(Guid id, GraphElementReference element) {
            if (id == Guid.Empty || !ids.Add(id)) {
                Error(PlanDiagnosticCodes.InvalidIdentity, "Element IDs must be nonempty and unique.", element);
            }
        }

        void AddPorts(Node node, IEnumerable<IPort> nodePorts, IReadOnlyList<string> items, bool output,
            GraphElementReference reference) {
            var index = 0;
            foreach (var port in nodePorts) {
                if (port is not NodePort modelPort || index >= items.Count) {
                    Error(PlanDiagnosticCodes.InvalidConnection, "Port does not match its node.", reference);
                    continue;
                }
                Register(modelPort.Id, reference);
                if (!ports.TryAdd(port, new Endpoint(node.Id, modelPort.Id, items[index], output))) {
                    Error(PlanDiagnosticCodes.InvalidIdentity, "Port belongs to multiple nodes.", reference);
                }
                index++;
            }
        }

        try {
            plan.Settings.Validate();
        } catch (InvalidDataException) {
            Error(PlanDiagnosticCodes.InvalidSettings, "Planning mode and objective conflict.");
        }

        foreach (var node in plan.Nodes) {
            var kind = node switch {
                SupplyNode => GraphElementKind.Supply,
                TargetNode => GraphElementKind.Target,
                _ => GraphElementKind.MachineGroup
            };
            var reference = new GraphElementReference(kind, node.Id);
            Register(node.Id, reference);
            elements[reference] = new PlanElementReference(node.Id);
            if (node is RecipeNode recipeNode) {
                if (!_recipes.TryGetValue(recipeNode.RecipeId, out var recipe)
                    || !_machines.TryGetValue(recipeNode.MachineId, out var machine)
                    || !recipe.MachineIds.Contains(machine.Id)
                    || recipeNode.InputPorts.Count != machine.InputItemIdsFor(recipe).Count
                    || recipeNode.OutputPorts.Count != recipe.Outputs.Count
                    || recipeNode.MachineCount <= 0) {
                    Error(PlanDiagnosticCodes.InvalidRecipe, "Choose a valid recipe and machine.", reference);
                    continue;
                }
                if (!_setups.TryResolve(machine, recipe, recipeNode.Clock, recipeNode.Modules, out var problem, out var setup)) {
                    Error(PlanDiagnosticCodes.InvalidMachineSetup, problem, reference);
                    continue;
                }
                var activity = setup.ActivityRate;
                var capacity = plan.Settings.Mode == PlanMode.CapacityDriven
                    ? (double)recipeNode.MachineCount * activity : (double?)null;
                if (!double.IsFinite(activity) || activity <= 0 || capacity is { } value && !double.IsFinite(value)) {
                    Error(PlanDiagnosticCodes.InvalidRecipe, "Recipe activity must be finite and positive.", reference);
                    continue;
                }
                var recipeId = setup.OutputMultiplier == 1 && machine.Power is null
                    ? recipe.Id : AddVariant(variants, node.Id, recipe, machine, setup);
                groups.Add(new MachineGroup(node.Id, recipeId, activity, ActivityCapacity: capacity));
                AddPorts(node, node.InputPorts, machine.InputItemIdsFor(recipe), false, reference);
                AddPorts(node, node.OutputPorts, recipe.Outputs.Select(stack => stack.ItemId).ToArray(), true, reference);
            } else {
                var itemId = node switch { SupplyNode supply => supply.ItemId, TargetNode target => target.ItemId, _ => "" };
                var rate = node switch { SupplyNode supply => supply.MaximumRate, TargetNode target => target.Rate, _ => null };
                var validPorts = node is SupplyNode && node.InputPorts.Count == 0 && node.OutputPorts.Count == 1
                    || node is TargetNode && node.InputPorts.Count == 1 && node.OutputPorts.Count == 0;
                if (!_items.Contains(itemId) || !validPorts || rate is { } boundaryRate && (!double.IsFinite(boundaryRate) || boundaryRate < 0)) {
                    Error(PlanDiagnosticCodes.InvalidBoundary, "Choose a valid item and nonnegative rate.", reference);
                    continue;
                }
                AddPorts(node, node.InputPorts, [itemId], false, reference);
                AddPorts(node, node.OutputPorts, [itemId], true, reference);
            }
        }

        var accepted = new List<NodeConnection>();
        var supplyDestinations = new Dictionary<SupplyNode, List<Guid>>();
        var supplyConnections = new Dictionary<SupplyNode, List<Guid>>();
        var targetOutlets = new Dictionary<TargetNode, List<Guid>>();
        var connected = new HashSet<Guid>();
        foreach (var connection in plan.Connections) {
            var reference = new GraphElementReference(GraphElementKind.Connection, connection.Id);
            Register(connection.Id, reference);
            elements[reference] = new PlanElementReference(connection.OutputNode.Id, ConnectionId: connection.Id);
            if (!nodes.Contains(connection.OutputNode) || !nodes.Contains(connection.InputNode)
                || !ports.TryGetValue(connection.OutputPort, out var output)
                || !ports.TryGetValue(connection.InputPort, out var input)
                || output.NodeId != connection.OutputNode.Id || input.NodeId != connection.InputNode.Id
                || !output.IsOutput || input.IsOutput || output.ItemId != input.ItemId
                || !BoundaryConnections.CanAdd(connection.OutputNode, connection.InputNode)) {
                Error(PlanDiagnosticCodes.InvalidConnection, "Connection requires matching items and supported nodes.", reference);
                continue;
            }
            accepted.Add(connection);
            connected.Add(output.PortId);
            connected.Add(input.PortId);
            switch (connection.OutputNode, connection.InputNode) {
                case (SupplyNode supply, RecipeNode):
                    if (!supplyDestinations.TryGetValue(supply, out var destinations)) {
                        destinations = supplyDestinations[supply] = [];
                        supplyConnections[supply] = [];
                    }
                    if (!destinations.Contains(input.NodeId)) {
                        destinations.Add(input.NodeId);
                    }
                    supplyConnections[supply].Add(connection.Id);
                    break;
                case (RecipeNode, TargetNode target):
                    products.Add(new ProductOutlet(connection.Id, output.NodeId, output.ItemId));
                    if (!targetOutlets.TryGetValue(target, out var outlets)) {
                        outlets = targetOutlets[target] = [];
                    }
                    outlets.Add(connection.Id);
                    elements[new GraphElementReference(GraphElementKind.ProductOutlet, connection.Id)] =
                        new PlanElementReference(target.Id, input.PortId, connection.Id);
                    break;
                case (RecipeNode, RecipeNode):
                    connections.Add(new ItemConnection(connection.Id, output.NodeId, input.NodeId, input.ItemId));
                    break;
            }
        }

        foreach (var (supply, destinations) in supplyDestinations) {
            supplies.Add(new Supply(supply.Id, destinations, supply.ItemId, supply.MaximumRate));
            var shared = supplyConnections[supply].Count > 1;
            elements[new GraphElementReference(GraphElementKind.Supply, supply.Id)] = new PlanElementReference(
                supply.Id, supply.OutputPorts.Cast<NodePort>().Single().Id, shared ? null : supplyConnections[supply][0]);
        }
        foreach (var (target, outlets) in targetOutlets) {
            targets.Add(new Target(target.Id, outlets, target.Rate));
        }

        foreach (var node in plan.Nodes) {
            if (node is SupplyNode or TargetNode) {
                if (!accepted.Any(connection => connection.InputNode == node || connection.OutputNode == node)) {
                    var kind = node is SupplyNode ? GraphElementKind.Supply : GraphElementKind.Target;
                    var reference = new GraphElementReference(kind, node.Id);
                    if (node is SupplyNode) {
                        diagnostics.Add(new SolveDiagnostic(PlanDiagnosticCodes.DisconnectedBoundary,
                            DiagnosticSeverity.Warning, "Connect supply to a recipe.", [reference]));
                    } else {
                        Error(PlanDiagnosticCodes.DisconnectedBoundary, "Connect target to a recipe.", reference);
                    }
                }
                continue;
            }
            // FactoryGraph balances duplicate stacks by item, so their flows cannot identify one port.
            foreach (var itemPorts in ports.Values.Where(port => port.NodeId == node.Id)
                         .GroupBy(port => (port.IsOutput, port.ItemId))) {
                var endpoint = itemPorts.First();
                var element = new PlanElementReference(node.Id, itemPorts.Count() == 1 ? endpoint.PortId : null);
                if (endpoint.IsOutput) {
                    var outlet = new SurplusOutlet(endpoint.PortId, endpoint.NodeId, endpoint.ItemId);
                    (itemPorts.All(port => connected.Contains(port.PortId)) ? overflow : surplus).Add(outlet);
                    elements[new GraphElementReference(GraphElementKind.SurplusOutlet, outlet.Id)] = element;
                } else if (!itemPorts.Any(port => connected.Contains(port.PortId))) {
                    var reference = new GraphElementReference(GraphElementKind.Supply, endpoint.PortId);
                    elements[reference] = element;
                    supplies.Add(new Supply(endpoint.PortId, [endpoint.NodeId], endpoint.ItemId, IsFallback: true));
                    if (!_powerItems.Contains(endpoint.ItemId)) {
                        diagnostics.Add(new SolveDiagnostic(PlanDiagnosticCodes.MissingSupply, DiagnosticSeverity.Warning,
                            "No supply connected. Using unlimited supply.", [reference]));
                    }
                }
            }
        }

        var lineMap = new PlanLineMap(plan.Nodes, plan.Connections);
        var planDiagnostics = new List<SolveDiagnostic>();
        var lineDiagnostics = Enumerable.Range(0, lineMap.Count).Select(_ => new List<SolveDiagnostic>()).ToArray();
        foreach (var diagnostic in diagnostics) {
            if (diagnostic.Code != PlanDiagnosticCodes.InvalidIdentity
                && diagnostic.Elements.Count > 0
                && elements.TryGetValue(diagnostic.Elements[0], out var element)
                && lineMap.LineOf(element.NodeId) is { } line) {
                lineDiagnostics[line].Add(diagnostic);
            } else {
                planDiagnostics.Add(diagnostic);
            }
        }

        var planBlocked = HasError(planDiagnostics);
        var productGroups = products.ToDictionary(product => product.Id, product => product.SourceMachineGroupId);
        var lineGroups = groups.ToLookup(group => lineMap.LineOf(group.Id));
        var lineConnections = connections.ToLookup(connection => lineMap.LineOf(connection.SourceMachineGroupId));
        var lineSupplies = supplies.ToLookup(supply => lineMap.LineOf(supply.DestinationMachineGroupIds[0]));
        var lineProducts = products.ToLookup(product => lineMap.LineOf(product.SourceMachineGroupId));
        var lineTargets = targets.ToLookup(target => lineMap.LineOf(productGroups[target.ProductOutletIds[0]]));
        var lineSurplus = surplus.ToLookup(outlet => lineMap.LineOf(outlet.SourceMachineGroupId));
        var lineOverflow = overflow.ToLookup(outlet => lineMap.LineOf(outlet.SourceMachineGroupId));
        var lineNodes = plan.Nodes.ToLookup(node => lineMap.LineOf(node.Id), node => node.Id);

        var lines = new List<PlanCalculationLine>();
        for (var line = 0; line < lineMap.Count; line++) {
            var groupsInLine = lineGroups[line].ToArray();
            if (groupsInLine.Length == 0 && lineDiagnostics[line].Count == 0) {
                continue;
            }
            SolveRequest? request = null;
            if (!planBlocked && !HasError(lineDiagnostics[line]) && groupsInLine.Length > 0) {
                request = CreateRequest(plan.Settings, groupsInLine, variants, lineConnections[line].ToArray(),
                    lineSupplies[line].ToArray(), lineProducts[line].ToArray(), lineSurplus[line].ToArray(),
                    lineTargets[line].ToArray());
            }
            lines.Add(new PlanCalculationLine(request, lineOverflow[line].ToArray(), lineDiagnostics[line].AsReadOnly(),
                lineNodes[line].ToArray()));
        }
        var portReferences = ports.Values.Select(port => new PlanPortReference(port.PortId, port.NodeId, port.ItemId, port.IsOutput))
            .ToArray();
        return new PlanCalculationSnapshot(lines.AsReadOnly(), elements.ToFrozenDictionary(), planDiagnostics.AsReadOnly(),
            portReferences);
    }

    private static bool HasError(IEnumerable<SolveDiagnostic> diagnostics) =>
        diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <summary>Registers a copy of the recipe for one node, with every output scaled by the setup's multiplier
    /// and the machine's power as an extra input of the energy one craft uses.</summary>
    private static string AddVariant(Dictionary<string, Recipe> variants, Guid nodeId, DefinitionRecipeDocument recipe,
        DefinitionMachineDocument machine, MachineSetup setup) {
        var id = $"{recipe.Id}@{nodeId:N}";
        var inputs = recipe.Inputs.Select(stack => new RecipeItem(stack.ItemId, stack.Amount))
            .Concat(machine.Power is { } power ? [new RecipeItem(power.ItemId, setup.PowerRate / setup.ActivityRate)] : []);
        variants[id] = new Recipe(id, recipe.Name, Array.AsReadOnly(inputs.ToArray()),
            Array.AsReadOnly(recipe.Outputs.Select(stack => new RecipeItem(stack.ItemId, stack.Amount * stack.Chance * setup.OutputMultiplier)).ToArray()));

        return id;
    }

    private SolveRequest CreateRequest(PlanSettings settings, IReadOnlyList<MachineGroup> groups,
        IReadOnlyDictionary<string, Recipe> variants,
        IReadOnlyList<ItemConnection> connections, IReadOnlyList<Supply> supplies, IReadOnlyList<ProductOutlet> products,
        IReadOnlyList<SurplusOutlet> surplus, IReadOnlyList<Target> targets) {
        var graph = new FactoryGraphDefinition(
            Array.AsReadOnly(_definition.Items.Select(item => new Item(item.Id, item.Name)).ToArray()),
            Array.AsReadOnly(_definition.Recipes.Select(recipe => new Recipe(recipe.Id, recipe.Name,
                Array.AsReadOnly(recipe.Inputs.Select(stack => new RecipeItem(stack.ItemId, stack.Amount)).ToArray()),
                Array.AsReadOnly(recipe.Outputs.Select(stack => new RecipeItem(stack.ItemId, stack.Amount * stack.Chance)).ToArray())))
                .Concat(groups.Select(group => variants.GetValueOrDefault(group.RecipeId)).OfType<Recipe>()).ToArray()),
            groups, connections, supplies, products, surplus);
        var objective = settings.Objective switch {
            PlanningObjective.MinimizeExternalSupply => SolveObjective.MeetTargetsMinimizeExternalSupply,
            PlanningObjective.MinimizeSurplus => SolveObjective.MeetTargetsMinimizeSurplus,
            _ => SolveObjective.MaximizeTargetOutput
        };
        return new SolveRequest(graph, targets,
            settings.Mode == PlanMode.TargetDriven ? GraphMode.TargetDriven : GraphMode.CapacityDriven,
            objective, new SolverOptions(new NumericPolicy()));
    }

    private sealed record Endpoint(Guid NodeId, Guid PortId, string ItemId, bool IsOutput);
}
