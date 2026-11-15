namespace FactoryPlanner.Definitions;

/// <summary>Machines that can stand in for each other. Two machines share a category when a chain of recipes lists them together.</summary>
public sealed record MachineCategory(string Id, string Name, IReadOnlyList<DefinitionMachineDocument> Machines) {
    /// <param name="machines">In definition order. The result orders each category by speed, then definition order.</param>
    public static IReadOnlyList<MachineCategory> Derive(
        IReadOnlyList<DefinitionMachineDocument> machines,
        IEnumerable<DefinitionRecipeDocument> recipes
    ) {
        var parent = machines.ToDictionary(machine => machine.Id, machine => machine.Id);

        string Find(string id) {
            while (parent[id] != id) {
                parent[id] = parent[parent[id]];
                id = parent[id];
            }

            return id;
        }

        foreach (var recipe in recipes) {
            foreach (var machineId in recipe.MachineIds.Skip(1)) {
                parent[Find(machineId)] = Find(recipe.MachineIds[0]);
            }
        }

        return machines
            .GroupBy(machine => Find(machine.Id))
            .Select(group => {
                var ordered = group.OrderBy(machine => machine.Speed).ToArray();

                return new MachineCategory(ordered.Select(machine => machine.Id).Order(StringComparer.Ordinal).First(), NameOf(ordered), ordered);
            })
            .ToArray();
    }

    /// <summary>Names the category by the words its machines share: a common ending ("furnace"), a common start ("Assembling machine"), or the first machine's name.</summary>
    private static string NameOf(IReadOnlyList<DefinitionMachineDocument> machines) {
        var words = machines.Select(machine => machine.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToArray();
        if (words.Length == 1) return machines[0].Name;

        var shared = SharedWords(words.Select(parts => parts.Reverse().ToArray()).ToArray()).Reverse().ToArray();
        if (shared.Length == 0) shared = SharedWords(words);
        if (shared.Length == 0) return machines[0].Name;

        var name = string.Join(' ', shared);

        return char.ToUpperInvariant(name[0]) + name[1..];
    }

    private static string[] SharedWords(string[][] words) =>
        words[0].TakeWhile((word, index) =>
            words.All(parts => index < parts.Length && string.Equals(parts[index], word, StringComparison.OrdinalIgnoreCase))).ToArray();
}
