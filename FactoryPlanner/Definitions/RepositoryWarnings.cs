namespace FactoryPlanner.Definitions;

public static class RepositoryWarnings {
    /// <summary>Describes repositories that declare the same id and games that more than one repository offers.</summary>
    public static IReadOnlyList<string> Find(GameListing listing) {
        var warnings = new List<string>();

        var sharedIds = listing.Repositories
            .Where(repository => repository.Id is not null)
            .GroupBy(repository => repository.Id!)
            .Where(group => group.Count() > 1);

        foreach (var group in sharedIds) {
            warnings.Add($"Repositories {JoinNames(group.Select(repository => repository.Name))} share the id '{group.Key}'.");
        }

        var sharedGames = listing.Offerings
            .GroupBy(offering => offering.Game)
            .Where(group => group.Count() > 1);

        foreach (var group in sharedGames) {
            var metadata = group.First().Metadata;

            warnings.Add(
                $"{metadata.GameName} {metadata.VersionName} {metadata.VariantName} is offered by "
                + $"{JoinNames(group.Select(offering => offering.RepositoryName))}."
            );
        }

        return warnings;
    }

    private static string JoinNames(IEnumerable<string?> names) {
        return string.Join(", ", names.Select(name => $"'{name}'"));
    }
}
