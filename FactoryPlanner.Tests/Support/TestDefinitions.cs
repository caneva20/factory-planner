using System.Security.Cryptography;
using System.Text;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Sessions;

namespace FactoryPlanner.Tests.Support;

public static class TestDefinitions {
    public static readonly GameReference Standard = new("sample-game", "1.0", "standard");
    public static readonly GameReference Experimental = new("sample-game", "1.0", "experimental");
    public static readonly GameReference NextVersion = new("sample-game", "2.0", "standard");

    public static IGameDefinitionSource Source { get; } = new InMemoryGameDefinitionSource(
        new[] { Standard, Experimental, NextVersion }.Select(game => For(game)).ToArray()
    );

    public static IReadOnlyList<SupportedGameMetadata> Games { get; } =
        new[] { Standard, Experimental, NextVersion }.Select(game => For(game).Source.Metadata).ToArray();

    public static IReadOnlyList<GameOffering> Offerings { get; } =
        new[] { Standard, Experimental, NextVersion }.Select(game => InMemoryGameDefinitionSource.OfferingOf(For(game))).ToArray();

    public static DownloadedDefinition For(
        GameReference game,
        string gameName = "Sample Game",
        int revision = 1,
        IReadOnlyDictionary<string, DefinitionIcon>? icons = null
    ) {
        var json = $$"""
            {"schemaVersion":1,"revision":{{revision}},"game":{"id":"{{game.GameId}}","version":"{{game.VersionId}}","variant":"{{game.VariantId}}"},
            "rateUnit":"minute","items":[{"id":"ore","name":"Ore"},{"id":"plate","name":"Plate"}],"machines":[{"id":"smelter","name":"Smelter"}],
            "recipes":[{"id":"smelt","name":"Smelt","machineIds":["smelter"],"duration":2,"inputs":[],"outputs":[{"itemId":"ore","amount":1}]},
            {"id":"press","name":"Press","machineIds":["smelter"],"duration":2,"inputs":[{"itemId":"ore","amount":1}],"outputs":[{"itemId":"plate","amount":1}]}]}
            """;

        return FromJson(game, json, gameName, revision, icons);
    }

    public static DownloadedDefinition FromJson(
        GameReference game,
        string json,
        string gameName = "Sample Game",
        int revision = 1,
        IReadOnlyDictionary<string, DefinitionIcon>? icons = null
    ) {
        var content = Encoding.UTF8.GetBytes(json);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        var metadata = new SupportedGameMetadata(
            game,
            gameName,
            game.VersionId,
            char.ToUpperInvariant(game.VariantId[0]) + game.VariantId[1..]
        );

        return new DownloadedDefinition(
            new DefinitionSource {
                RepositoryId = "test-repository",
                RepositoryUrl = "file:///test/index.json",
                Revision = revision,
                Sha256 = sha256,
                Metadata = metadata
            },
            new DefinitionBundle {
                Definition = GameDefinitionParser.Parse(json),
                Content = content,
                Sha256 = sha256,
                Icons = icons ?? new Dictionary<string, DefinitionIcon>()
            }
        );
    }
}

public static class WorkspaceRepositoryTestExtensions {
    /// <summary>Writes the manifest and, when the folder has none, the sample definition it points to.</summary>
    public static void SaveTestManifest(
        this WorkspaceRepository repository,
        FactoryWorkspace workspace,
        Guid? selectedPlanId,
        IReadOnlyList<PlanViewportState> planViewports,
        DownloadedDefinition? definition = null
    ) {
        definition ??= TestDefinitions.For(workspace.Game);
        var path = Path.Combine(repository.RootPath, WorkspaceRepository.DefinitionFileName);

        if (!File.Exists(path)) {
            Directory.CreateDirectory(repository.RootPath);
            File.WriteAllBytes(path, definition.Bundle.Content);
        }

        repository.SaveManifest(workspace, definition.Source, selectedPlanId, planViewports);
    }
}

public static class WorkspaceApplicationTestExtensions {
    /// <summary>Runs the in-memory download to completion so tests can stay synchronous.</summary>
    public static WorkspaceSession CreateFactory(
        this WorkspaceApplication application,
        string path,
        string name,
        GameReference game
    ) {
        var offering = application.ListGamesAsync().GetAwaiter().GetResult().Offerings.First(candidate => candidate.Game == game);

        return application.CreateFactoryAsync(path, name, offering).GetAwaiter().GetResult();
    }
}

public sealed class InMemoryGameDefinitionSource(IReadOnlyList<DownloadedDefinition> definitions) : IGameDefinitionSource {
    public Task<GameListing> ListGamesAsync(CancellationToken cancellationToken = default) {
        var repositories = definitions
            .GroupBy(definition => definition.Source.RepositoryUrl)
            .Select(group => new RepositoryListing {
                Location = group.Key,
                Id = group.First().Source.RepositoryId,
                Name = group.First().Source.RepositoryId,
                Offerings = group.Select(definition => OfferingOf(definition)).ToArray()
            })
            .ToArray();

        return Task.FromResult(new GameListing(repositories));
    }

    public Task<DownloadedDefinition> DownloadAsync(
        string repositoryLocation,
        GameReference game,
        CancellationToken cancellationToken = default
    ) {
        return definitions.FirstOrDefault(definition => definition.Game == game && definition.Source.RepositoryUrl == repositoryLocation) is { } found
            ? Task.FromResult(found)
            : throw new NotSupportedException($"Game {game.ToDisplayString()} is not available in the repository.");
    }

    public static GameOffering OfferingOf(DownloadedDefinition definition) {
        return new GameOffering(
            definition.Source.Metadata,
            definition.Source.RepositoryId,
            definition.Source.RepositoryId,
            definition.Source.RepositoryUrl
        );
    }
}
