using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;

namespace FactoryPlanner.Definitions;

public sealed record RecipeChoice(
    string MachineId,
    string MachineName,
    string? MachineIcon,
    string RecipeId,
    string RecipeName,
    string? RecipeIcon,
    IReadOnlyList<string> InputItemIds,
    IReadOnlyList<string> OutputItemIds
);

public sealed class RecipeCatalog {
    private readonly Dictionary<string, DefinitionItemDocument> _items;
    private readonly Dictionary<string, DefinitionMachineDocument> _machines;
    private readonly Dictionary<string, DefinitionRecipeDocument> _recipes;

    public IReadOnlyList<RecipeChoice> Choices { get; }

    public RecipePreview GetPreview(RecipeChoice choice) {
        var recipe = _recipes[choice.RecipeId];
        RecipeIngredient Ingredient(DefinitionStackDocument stack) {
            var item = _items[stack.ItemId];
            return new RecipeIngredient(item.Name, item.Icon, stack.Amount);
        }

        return new RecipePreview(recipe.Duration, recipe.Inputs.Select(Ingredient).ToArray(),
            recipe.Outputs.Select(Ingredient).ToArray());
    }

    public RecipeCatalog(GameDefinitionDocument definition) {
        _items = definition.Items.ToDictionary(item => item.Id);
        _machines = definition.Machines.ToDictionary(machine => machine.Id);
        _recipes = definition.Recipes.ToDictionary(recipe => recipe.Id);

        Choices = definition.Recipes
            .SelectMany(recipe => recipe.MachineIds.Select(machineId => {
                var machine = _machines[machineId];

                return new RecipeChoice(
                    machine.Id,
                    machine.Name,
                    machine.Icon,
                    recipe.Id,
                    recipe.Name,
                    recipe.Icon,
                    recipe.Inputs.Select(stack => stack.ItemId).ToArray(),
                    recipe.Outputs.Select(stack => stack.ItemId).ToArray()
                );
            }))
            .ToArray();
    }

    public Node CreateNode(RecipeChoice choice, Position position) {
        var node = new Node(choice.MachineId, choice.RecipeId, position);
        ChangeRecipe(node, choice);

        return node;
    }

    /// <returns>The ports that no longer exist. Ports for an item the new recipe still uses keep their identity.</returns>
    public IReadOnlyList<IPort> ChangeRecipe(Node node, RecipeChoice choice) {
        var recipe = _recipes[choice.RecipeId];
        var removed = new List<IPort>();

        node.MachineId = choice.MachineId;
        node.RecipeId = choice.RecipeId;
        Reconcile(node.InputPorts, recipe.Inputs, () => new InputPort(""), removed);
        Reconcile(node.OutputPorts, recipe.Outputs, () => new OutputPort(""), removed);
        Resolve(node);

        return removed;
    }

    public void Resolve(Plan plan) {
        foreach (var node in plan.Nodes) {
            Resolve(node);
        }
    }

    public void Resolve(Node node) {
        node.Label = node.RecipeId;
        node.IconId = null;
        node.Machine = null;
        node.Error = null;

        if (!_machines.TryGetValue(node.MachineId, out var machine)) {
            node.Error = $"Unknown machine '{node.MachineId}'.";
            return;
        }

        node.Machine = new NodeMachine(machine.Id, machine.Name) { IconId = machine.Icon };

        if (!_recipes.TryGetValue(node.RecipeId, out var recipe)) {
            node.Error = $"Unknown recipe '{node.RecipeId}'.";
            return;
        }

        node.Label = recipe.Name;
        node.IconId = recipe.Icon;

        if (!recipe.MachineIds.Contains(machine.Id)) {
            node.Error = $"{machine.Name} cannot run {recipe.Name}.";
            return;
        }

        if (node.InputPorts.Count != recipe.Inputs.Count || node.OutputPorts.Count != recipe.Outputs.Count) {
            node.Error = $"{recipe.Name} no longer matches this node's ports.";
            return;
        }

        ResolvePorts(node.InputPorts.Cast<NodePort>(), recipe.Inputs);
        ResolvePorts(node.OutputPorts.Cast<NodePort>(), recipe.Outputs);
    }

    private static void Reconcile<TPort>(
        List<TPort> ports,
        IReadOnlyList<DefinitionStackDocument> stacks,
        Func<TPort> create,
        List<IPort> removed
    ) where TPort : class, IPort {
        var unused = ports.ToList();
        var result = new List<TPort>();

        foreach (var stack in stacks) {
            var match = unused.FirstOrDefault(port => port is NodePort { ItemId: { } itemId } && itemId == stack.ItemId);

            if (match == null) {
                result.Add(create());
                continue;
            }

            unused.Remove(match);
            result.Add(match);
        }

        removed.AddRange(unused);
        ports.Clear();
        ports.AddRange(result);
    }

    private void ResolvePorts(IEnumerable<NodePort> ports, IReadOnlyList<DefinitionStackDocument> stacks) {
        foreach (var (port, stack) in ports.Zip(stacks)) {
            var item = _items[stack.ItemId];

            port.ItemId = item.Id;
            port.Name = item.Name;
            port.IconId = item.Icon;
        }
    }
}

public sealed record RecipeIngredient(string Name, string? Icon, double Amount);

public sealed record RecipePreview(
    double DurationSeconds,
    IReadOnlyList<RecipeIngredient> Inputs,
    IReadOnlyList<RecipeIngredient> Outputs
);
