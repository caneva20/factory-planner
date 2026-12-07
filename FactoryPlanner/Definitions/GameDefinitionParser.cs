using FactoryPlanner.Serialization;

namespace FactoryPlanner.Definitions;

public static class GameDefinitionParser {
    public static GameDefinitionDocument Parse(string json) {
        var document = JsonSerialization.Deserialize<GameDefinitionDocument>(json);

        Validate(document);

        return document;
    }

    private static void Validate(GameDefinitionDocument document) {
        const string subject = "Game definition";

        DefinitionRules.RequireSchemaVersion(
            document.SchemaVersion,
            GameDefinitionDocument.CurrentSchemaVersion,
            subject
        );
        DefinitionRules.RequireFeatures(document.RequiredFeatures, subject);
        DefinitionRules.RequireRevision(document.Revision, "Revision");
        DefinitionRules.RequireSlug(document.Game.Id, "Game id");
        DefinitionRules.RequireVersionId(document.Game.Version, "Game version");
        DefinitionRules.RequireSlug(document.Game.Variant, "Game variant");

        ValidateItems(document.Items);
        ValidateMachines(document.Machines);
        ValidateRecipes(
            document.Recipes,
            document.Items.Select(item => item.Id).ToHashSet(),
            document.Machines.Select(machine => machine.Id).ToHashSet(),
            document.RequiredFeatures.Contains(DefinitionRules.OutputChanceFeature)
        );
    }

    private static void ValidateItems(IReadOnlyList<DefinitionItemDocument> items) {
        DefinitionRules.RequireUnique(items.Select(item => item.Id), "item");

        foreach (var item in items) {
            DefinitionRules.RequireSlug(item.Id, "Item id");
            DefinitionRules.RequireText(item.Name, $"Item '{item.Id}' name");
            RequireIconText(item.Icon, $"Item '{item.Id}' icon");
        }
    }

    private static void ValidateMachines(IReadOnlyList<DefinitionMachineDocument> machines) {
        DefinitionRules.RequireUnique(machines.Select(machine => machine.Id), "machine");

        foreach (var machine in machines) {
            DefinitionRules.RequireSlug(machine.Id, "Machine id");
            DefinitionRules.RequireText(machine.Name, $"Machine '{machine.Id}' name");
            DefinitionRules.RequirePositive(machine.Speed, $"Machine '{machine.Id}' speed");
            RequireIconText(machine.Icon, $"Machine '{machine.Id}' icon");
        }
    }

    private static void ValidateRecipes(
        IReadOnlyList<DefinitionRecipeDocument> recipes,
        HashSet<string> itemIds,
        HashSet<string> machineIds,
        bool usesChanceFeature
    ) {
        DefinitionRules.RequireUnique(recipes.Select(recipe => recipe.Id), "recipe");

        foreach (var recipe in recipes) {
            var what = $"Recipe '{recipe.Id}'";

            DefinitionRules.RequireSlug(recipe.Id, "Recipe id");
            DefinitionRules.RequireText(recipe.Name, $"{what} name");
            DefinitionRules.RequirePositive(recipe.Duration, $"{what} duration");
            RequireIconText(recipe.Icon, $"{what} icon");

            if (recipe.MachineIds.Count == 0) {
                throw new InvalidDataException($"{what} must list at least one machine.");
            }

            DefinitionRules.RequireUnique(recipe.MachineIds, $"{what} machine");

            foreach (var machineId in recipe.MachineIds) {
                if (!machineIds.Contains(machineId)) {
                    throw new InvalidDataException($"{what} references unknown machine '{machineId}'.");
                }
            }

            if (recipe.Outputs.Count == 0) {
                throw new InvalidDataException($"{what} must produce at least one output.");
            }

            ValidateStacks(recipe.Inputs, itemIds, $"{what} input", allowChance: false, usesChanceFeature);
            ValidateStacks(recipe.Outputs, itemIds, $"{what} output", allowChance: true, usesChanceFeature);
        }
    }

    private static void ValidateStacks(
        IReadOnlyList<DefinitionStackDocument> stacks,
        HashSet<string> itemIds,
        string what,
        bool allowChance,
        bool usesChanceFeature
    ) {
        foreach (var stack in stacks) {
            if (!itemIds.Contains(stack.ItemId)) {
                throw new InvalidDataException($"{what} references unknown item '{stack.ItemId}'.");
            }

            DefinitionRules.RequirePositive(stack.Amount, $"{what} amount for '{stack.ItemId}'");
            DefinitionRules.RequireChance(stack.Chance, $"{what} chance for '{stack.ItemId}'");

            if (stack.Chance == 1) {
                continue;
            }

            if (!allowChance) {
                throw new InvalidDataException($"{what} '{stack.ItemId}' cannot have a chance.");
            }

            if (!usesChanceFeature) {
                throw new InvalidDataException(
                    $"{what} '{stack.ItemId}' has a chance but the definition does not require '{DefinitionRules.OutputChanceFeature}'."
                );
            }
        }
    }

    private static void RequireIconText(string? icon, string what) {
        if (icon is not null) {
            DefinitionRules.RequireText(icon, what);
        }
    }
}
