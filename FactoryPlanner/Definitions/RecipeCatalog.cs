using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;

namespace FactoryPlanner.Definitions;

public sealed record RecipeChoice(
    string MachineId,
    string MachineName,
    string? MachineIcon,
    double MachineSpeed,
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
    private readonly MachineSetupResolver _setups;

    private readonly Dictionary<string, MachineCategory> _categories;

    public IReadOnlyList<RecipeChoice> Choices { get; }
    public IReadOnlyList<MachineCategory> MachineCategories { get; }
    public IReadOnlyList<DefinitionItemDocument> Items { get; }
    public IReadOnlyCollection<DefinitionRecipeDocument> Recipes => _recipes.Values;
    public IReadOnlyCollection<DefinitionMachineDocument> Machines => _machines.Values;
    public RateUnit RateUnit { get; }

    public RecipePreview GetPreview(RecipeChoice choice) {
        var recipe = _recipes[choice.RecipeId];
        RecipeIngredient Ingredient(DefinitionStackDocument stack) {
            var item = _items[stack.ItemId];
            return new RecipeIngredient(item.Name, item.Icon, stack.Amount, stack.Chance);
        }

        return new RecipePreview(recipe.Duration / choice.MachineSpeed, recipe.Inputs.Select(Ingredient).ToArray(),
            recipe.Outputs.Select(Ingredient).ToArray());
    }

    public RecipeCatalog(GameDefinitionDocument definition) {
        Items = definition.Items.ToArray();
        RateUnit = definition.RateUnit;
        _items = definition.Items.ToDictionary(item => item.Id);
        _machines = definition.Machines.ToDictionary(machine => machine.Id);
        _setups = new MachineSetupResolver(definition);
        _recipes = definition.Recipes.ToDictionary(recipe => recipe.Id);
        MachineCategories = MachineCategory.Derive(definition.Machines, definition.Recipes);
        _categories = MachineCategories.SelectMany(group => group.Machines.Select(machine => (machine.Id, group)))
            .ToDictionary(entry => entry.Id, entry => entry.group);

        Choices = definition.Recipes
            .SelectMany(recipe => recipe.MachineIds.Select(machineId => {
                var machine = _machines[machineId];

                return new RecipeChoice(
                    machine.Id,
                    machine.Name,
                    machine.Icon,
                    machine.SpeedFor(recipe),
                    recipe.Id,
                    recipe.Name,
                    recipe.Icon,
                    machine.InputItemIdsFor(recipe),
                    recipe.Outputs.Select(stack => stack.ItemId).ToArray()
                );
            }))
            .ToArray();
    }

    public MachineCategory CategoryOf(string machineId) => _categories[machineId];

    public bool CanChangeMachine(RecipeNode node) =>
        _categories.ContainsKey(node.MachineId) && _recipes.TryGetValue(node.RecipeId, out var recipe) && recipe.MachineIds.Count > 1;

    /// <summary>Whether a node of the recipe running on <paramref name="currentMachineId"/> can switch to <paramref name="machineId"/>
    /// without leaving its category or the machines the recipe lists.</summary>
    public bool CanSwitchMachine(string recipeId, string currentMachineId, string machineId) =>
        _categories.TryGetValue(currentMachineId, out var current) && _categories.TryGetValue(machineId, out var target)
        && current.Id == target.Id && _recipes.TryGetValue(recipeId, out var recipe) && recipe.MachineIds.Contains(machineId);

    /// <summary>The machine a new node of the recipe starts with: the category's default when the recipe lists it,
    /// else the listed machine closest to it in speed. Without a default, the slowest listed machine.</summary>
    /// <param name="machineDefaults">Default machine id by category id.</param>
    public string DefaultMachineId(string recipeId, IReadOnlyDictionary<string, string> machineDefaults) {
        var recipe = _recipes[recipeId];
        var listed = recipe.MachineIds.Select(id => _machines[id]).OrderBy(machine => machine.SpeedFor(recipe)).ToArray();
        if (!machineDefaults.TryGetValue(_categories[listed[0].Id].Id, out var defaultId)
            || !_machines.TryGetValue(defaultId, out var preferred)) {
            return listed[0].Id;
        }

        return (listed.FirstOrDefault(machine => machine.Id == preferred.Id)
            ?? listed.MinBy(machine => Math.Abs(machine.SpeedFor(recipe) - preferred.SpeedFor(recipe)))!).Id;
    }

    public RecipeNode CreateNode(RecipeChoice choice, Position position) {
        var node = new RecipeNode(choice.MachineId, choice.RecipeId, position);
        ChangeRecipe(node, choice);

        return node;
    }

    /// <returns>The ports that no longer exist. Ports for an item the new recipe still uses keep their identity.</returns>
    public IReadOnlyList<IPort> ChangeRecipe(RecipeNode node, RecipeChoice choice) {
        var recipe = _recipes[choice.RecipeId];
        var removed = new List<IPort>();

        node.MachineId = choice.MachineId;
        node.RecipeId = choice.RecipeId;
        (node.Clock, node.Modules) = _setups.Conform(_machines[choice.MachineId], recipe, node.Clock, node.Modules);
        Reconcile(node.InputPorts, _machines[choice.MachineId].InputItemIdsFor(recipe), () => new InputPort(""), removed);
        Reconcile(node.OutputPorts, recipe.Outputs.Select(stack => stack.ItemId).ToArray(), () => new OutputPort(""), removed);
        Resolve(node);

        return removed;
    }

    /// <summary>Moves the node to another machine for its recipe, keeping the clock and modules the new machine accepts.</summary>
    /// <returns>The input ports that no longer exist because the new machine has a different power item.</returns>
    public IReadOnlyList<IPort> ChangeMachine(RecipeNode node, string machineId) {
        var removed = new List<IPort>();

        node.MachineId = machineId;
        if (ConformSetup(node, node.Clock, node.Modules) is { } setup) (node.Clock, node.Modules) = setup;
        if (_recipes.TryGetValue(node.RecipeId, out var recipe) && _machines.TryGetValue(machineId, out var machine)) {
            Reconcile(node.InputPorts, machine.InputItemIdsFor(recipe), () => new InputPort(""), removed);
        }
        Resolve(node);

        return removed;
    }

    /// <returns>What the node's machine lets the player set, or <c>null</c> when it has nothing to set or cannot run the recipe.</returns>
    public MachineSetupOptions? SetupOptions(RecipeNode node) =>
        _machines.TryGetValue(node.MachineId, out var machine) && _recipes.TryGetValue(node.RecipeId, out var recipe)
        && _categories.TryGetValue(node.MachineId, out var category) && recipe.MachineIds.Contains(machine.Id)
            ? _setups.Options(machine, recipe, category.Name)
            : null;

    /// <returns>The clock and modules cut down to what the node's machine accepts, or <c>null</c> when it cannot run the recipe.</returns>
    public (decimal Clock, Dictionary<string, int> Modules)? ConformSetup(RecipeNode node, decimal clock, IReadOnlyDictionary<string, int> modules) =>
        _machines.TryGetValue(node.MachineId, out var machine) && _recipes.TryGetValue(node.RecipeId, out var recipe)
        && recipe.MachineIds.Contains(machine.Id)
            ? _setups.Conform(machine, recipe, clock, modules)
            : null;

    public bool SameCategory(RecipeNode first, RecipeNode second) =>
        _categories.TryGetValue(first.MachineId, out var category) && _categories.TryGetValue(second.MachineId, out var other) && category.Id == other.Id;

    public void Resolve(Plan plan) {
        foreach (var node in plan.Nodes) {
            Resolve(node);
        }
    }

    public void Resolve(Node node) {
        if (node is RecipeNode recipeNode) {
            ResolveRecipe(recipeNode);
            return;
        }

        var itemId = node switch {
            SupplyNode supply => supply.ItemId,
            TargetNode target => target.ItemId,
            _ => throw new NotSupportedException($"Unsupported node type '{node.GetType().Name}'.")
        };
        node.Label = itemId;
        node.IconId = null;
        node.Error = null;
        if (!_items.TryGetValue(itemId, out var item)) {
            node.Error = $"Unknown item '{itemId}'.";
            return;
        }

        node.Label = item.Name;
        node.IconId = item.Icon;
        foreach (var port in node.InputPorts.Cast<NodePort>().Concat(node.OutputPorts.Cast<NodePort>())) {
            port.ItemId = item.Id;
            port.Name = item.Name;
            port.IconId = item.Icon;
            port.PowerUnit = PowerUnitOf(item);
        }
    }

    private static string? PowerUnitOf(DefinitionItemDocument item) => item.Kind == ItemKind.Power ? item.Unit : null;

    private void ResolveRecipe(RecipeNode node) {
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

        var inputItemIds = machine.InputItemIdsFor(recipe);

        if (node.InputPorts.Count != inputItemIds.Count || node.OutputPorts.Count != recipe.Outputs.Count) {
            node.Error = $"{recipe.Name} no longer matches this node's ports.";
            return;
        }

        ResolvePorts(node.InputPorts.Cast<NodePort>(), inputItemIds);
        ResolvePorts(node.OutputPorts.Cast<NodePort>(), recipe.Outputs.Select(stack => stack.ItemId).ToArray());
    }

    private static void Reconcile<TPort>(
        List<TPort> ports,
        IReadOnlyList<string> itemIds,
        Func<TPort> create,
        List<IPort> removed
    ) where TPort : class, IPort {
        var unused = ports.ToList();
        var result = new List<TPort>();

        foreach (var wanted in itemIds) {
            var match = unused.FirstOrDefault(port => port is NodePort { ItemId: { } itemId } && itemId == wanted);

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

    private void ResolvePorts(IEnumerable<NodePort> ports, IReadOnlyList<string> itemIds) {
        foreach (var (port, itemId) in ports.Zip(itemIds)) {
            var item = _items[itemId];

            port.ItemId = item.Id;
            port.Name = item.Name;
            port.IconId = item.Icon;
            port.PowerUnit = PowerUnitOf(item);
        }
    }
}

public sealed record RecipeIngredient(string Name, string? Icon, double Amount, double Chance = 1);

public sealed record RecipePreview(
    double DurationSeconds,
    IReadOnlyList<RecipeIngredient> Inputs,
    IReadOnlyList<RecipeIngredient> Outputs
);
