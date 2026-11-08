using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Serialization;

namespace FactoryPlanner.Persistence;

public static class WorkspaceManifestSerializer {
    public static string Serialize(
        FactoryWorkspace workspace,
        DefinitionSource definition,
        Guid? selectedPlanId,
        IReadOnlyList<PlanViewportState> planViewports
    ) {
        return JsonSerialization.Serialize(ToDocument(workspace, definition, selectedPlanId, planViewports));
    }

    public static WorkspaceManifestState Deserialize(string json) {
        return FromDocument(JsonSerialization.Deserialize<WorkspaceManifestDocument>(json));
    }

    public static WorkspaceManifestDocument ToDocument(
        FactoryWorkspace workspace,
        DefinitionSource definition,
        Guid? selectedPlanId,
        IReadOnlyList<PlanViewportState> planViewports
    ) {
        var document = new WorkspaceManifestDocument {
            SchemaVersion = WorkspaceManifestDocument.CurrentSchemaVersion,
            Id = workspace.Id,
            Name = workspace.Name,
            Game = new GameReferenceDocument {
                GameId = workspace.Game.GameId,
                VersionId = workspace.Game.VersionId,
                VariantId = workspace.Game.VariantId
            },
            Definition = new DefinitionSourceDocument {
                RepositoryId = definition.RepositoryId,
                RepositoryUrl = definition.RepositoryUrl,
                Revision = definition.Revision,
                Sha256 = definition.Sha256,
                GameName = definition.Metadata.GameName,
                VersionName = definition.Metadata.VersionName,
                VariantName = definition.Metadata.VariantName
            },
            PlanIds = workspace.ReferencedPlanIds.ToArray(),
            SelectedPlanId = selectedPlanId,
            PlanViewports = planViewports.Select(viewport => new PlanViewportDocument {
                PlanId = viewport.PlanId,
                PanX = viewport.PanX,
                PanY = viewport.PanY,
                Zoom = viewport.Zoom
            }).ToArray()
        };

        Validate(document);

        return document;
    }

    public static WorkspaceManifestState FromDocument(WorkspaceManifestDocument document) {
        Validate(document);

        var game = new GameReference(
            RequireText(document.Game.GameId, "A game identity is required."),
            RequireText(document.Game.VersionId, "A game version identity is required."),
            RequireText(document.Game.VariantId, "A game variant identity is required.")
        );

        var source = document.Definition;

        return new WorkspaceManifestState {
            Definition = new DefinitionSource {
                RepositoryId = source.RepositoryId,
                RepositoryUrl = source.RepositoryUrl,
                Revision = source.Revision,
                Sha256 = source.Sha256,
                Metadata = new SupportedGameMetadata(
                    game,
                    source.GameName,
                    source.VersionName,
                    source.VariantName
                )
            },
            Workspace = new FactoryWorkspace(
                document.Id,
                RequireText(document.Name, "A factory name is required."),
                game,
                document.PlanIds
            ),
            SelectedPlanId = document.SelectedPlanId,
            PlanViewports = document.PlanViewports.Select(viewport => new PlanViewportState {
                PlanId = viewport.PlanId,
                PanX = viewport.PanX,
                PanY = viewport.PanY,
                Zoom = viewport.Zoom
            }).ToArray()
        };
    }

    private static void Validate(WorkspaceManifestDocument document) {
        if (document.SchemaVersion != WorkspaceManifestDocument.CurrentSchemaVersion) {
            throw new NotSupportedException(
                $"Workspace schema version '{document.SchemaVersion}' is not supported."
            );
        }

        if (document.Id == Guid.Empty) {
            throw new InvalidDataException("A factory identity is required.");
        }

        RequireText(document.Name, "A factory name is required.");
        RequireText(document.Game.GameId, "A game identity is required.");
        RequireText(document.Game.VersionId, "A game version identity is required.");
        RequireText(document.Game.VariantId, "A game variant identity is required.");

        var source = document.Definition;

        RequireText(source.RepositoryId, "A definition repository identity is required.");
        RequireText(source.RepositoryUrl, "A definition repository location is required.");
        RequireText(source.Sha256, "A definition hash is required.");
        RequireText(source.GameName, "A game name is required.");
        RequireText(source.VersionName, "A game version name is required.");
        RequireText(source.VariantName, "A game variant name is required.");

        if (source.Revision < 1) {
            throw new InvalidDataException("A definition revision must be positive.");
        }

        if (document.PlanIds.Any(planId => planId == Guid.Empty)) {
            throw new InvalidDataException("A referenced plan identity cannot be empty.");
        }

        var planIds = document.PlanIds.ToHashSet();

        if (planIds.Count != document.PlanIds.Count) {
            throw new InvalidDataException("Referenced plan identities must be unique.");
        }

        if (document.SelectedPlanId is { } selectedPlanId && !planIds.Contains(selectedPlanId)) {
            throw new InvalidDataException("The selected plan must be referenced by the workspace.");
        }

        var viewportPlanIds = new HashSet<Guid>();

        foreach (var viewport in document.PlanViewports) {
            if (!planIds.Contains(viewport.PlanId)) {
                throw new InvalidDataException(
                    $"Viewport state references unknown plan '{viewport.PlanId}'."
                );
            }

            if (!viewportPlanIds.Add(viewport.PlanId)) {
                throw new InvalidDataException(
                    $"Plan '{viewport.PlanId}' has duplicate viewport state."
                );
            }

            if (
                !double.IsFinite(viewport.PanX)
                || !double.IsFinite(viewport.PanY)
                || !double.IsFinite(viewport.Zoom)
                || viewport.Zoom <= 0
            ) {
                throw new InvalidDataException(
                    $"Plan '{viewport.PlanId}' has invalid viewport state."
                );
            }
        }
    }

    private static string RequireText(string value, string message) {
        return value.AsSpan().Trim().Length > 0
            ? value
            : throw new InvalidDataException(message);
    }
}
