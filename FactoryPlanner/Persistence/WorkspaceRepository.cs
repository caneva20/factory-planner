using System.Text;
using System.Text.Json;
using FactoryPlanner.Definitions;
using FactoryPlanner.Diagnostics;
using FactoryPlanner.Models;

namespace FactoryPlanner.Persistence;

internal enum WorkspaceCloneMode {
    Copy,
    Retarget
}

public sealed class WorkspaceRepository {
    public const string ManifestFileName = "factory.json";
    public const string PlansDirectoryName = "plans";
    public const string TrashDirectoryName = "trash";
    public const string DefinitionFileName = "definition.json";
    public const string IconsDirectoryName = "icons";

    public string RootPath { get; }

    public WorkspaceRepository(string workspacePath) {
        if (string.IsNullOrWhiteSpace(workspacePath)) {
            throw new ArgumentException("A workspace path is required.", nameof(workspacePath));
        }

        RootPath = Path.GetFullPath(workspacePath);
    }

    public WorkspaceLoadResult Load() {
        using var total = LoadPerf.Begin("repository.Load total");
        var (manifest, document) = LoadManifestWithDocument();

        WorkspaceLoadResult result;
        PlanLoadResult[] activePlans;

        using (LoadPerf.Begin("active plans", $"{manifest.Workspace.ReferencedPlanIds.Count} referenced")) {
            activePlans = manifest.Workspace.ReferencedPlanIds
                .Select(planId => LoadPlan(planId, manifest.Workspace.Game))
                .ToArray();

            foreach (var loadedPlan in activePlans.OfType<LoadedPlanResult>()) {
                manifest.Workspace.AddPlan(loadedPlan.Plan);
            }
        }

        using (LoadPerf.Begin("trashed plans")) {
            result = new WorkspaceLoadResult {
                Workspace = manifest.Workspace,
                Definition = manifest.Definition,
                Document = document,
                SelectedPlanId = manifest.SelectedPlanId,
                PlanViewports = manifest.PlanViewports,
                ActivePlans = activePlans,
                TrashedPlans = LoadTrash(manifest.Workspace.Game)
            };
        }

        return result;
    }

    public WorkspaceManifestState LoadManifest() => LoadManifestWithDocument().Manifest;

    private (WorkspaceManifestState Manifest, GameDefinitionDocument Document) LoadManifestWithDocument() {
        using var phase = LoadPerf.Begin("LoadManifest (incl. definition)");
        string manifestJson;
        WorkspaceManifestState manifest;

        using (LoadPerf.Begin("factory.json read+parse")) {
            manifestJson = File.ReadAllText(Path.Combine(RootPath, ManifestFileName));
            manifest = WorkspaceManifestSerializer.Deserialize(manifestJson);
        }

        var game = manifest.Workspace.Game;
        var document = LoadDefinition();
        var definitionGame = document.Game;

        if (definitionGame.Id != game.GameId || definitionGame.Version != game.VersionId || definitionGame.Variant != game.VariantId) {
            throw new InvalidDataException("The embedded definition does not match the factory game.");
        }

        return (manifest, document);
    }

    public GameDefinitionDocument LoadDefinition() {
        var path = Path.Combine(RootPath, DefinitionFileName);
        using var phase = LoadPerf.Begin("definition.json read+parse");

        return File.Exists(path)
            ? GameDefinitionParser.Parse(File.ReadAllText(path))
            : throw new InvalidDataException("The factory definition is missing.");
    }

    /// <returns>The embedded icon the definition names by <paramref name="location"/>, or null when it was not embedded or cannot be read.</returns>
    public DefinitionIcon? LoadIcon(string location) {
        foreach (var format in Enum.GetValues<IconFormat>()) {
            var path = Path.Combine(RootPath, IconsDirectoryName, EmbeddedIcons.FileName(location, format));

            try {
                if (File.Exists(path)) {
                    return new DefinitionIcon(format, File.ReadAllBytes(path));
                }
            } catch (IOException) {
                return null;
            }
        }

        return null;
    }

    public void Create(FactoryWorkspace workspace, DownloadedDefinition definition) {
        ValidateCreateLocation();
        ValidateDefinition(workspace.Game, definition);

        WriteDefinition(definition);
        SaveManifest(workspace, definition.Source, null, []);
    }

    public bool IsCreateLocationAvailable =>
        !Directory.Exists(RootPath) || !Directory.EnumerateFileSystemEntries(RootPath).Any();

    public void ValidateCreateLocation() {
        if (!IsCreateLocationAvailable) {
            throw new InvalidOperationException("A factory can only be created in a new or empty folder.");
        }
    }

    public PlanLoadResult LoadPlan(Guid planId, GameReference factoryGame) {
        return LoadPlanFile(GetPlanPath(PlansDirectoryName, planId), planId, factoryGame);
    }

    public PlanLoadResult LoadTrashedPlan(Guid planId, GameReference factoryGame) {
        return LoadPlanFile(GetPlanPath(TrashDirectoryName, planId), planId, factoryGame);
    }

    public Plan LoadPlanDocument(string path) {
        return PlanDocumentSerializer.Deserialize(File.ReadAllText(path));
    }

    public WorkspaceLoadResult LoadWorkspace(string path) {
        return new WorkspaceRepository(path).Load();
    }

    public IReadOnlyList<PlanLoadResult> LoadTrash(GameReference factoryGame) {
        var trashPath = Path.Combine(RootPath, TrashDirectoryName);

        if (!Directory.Exists(trashPath)) {
            return [];
        }

        return Directory
            .EnumerateFiles(trashPath, "*.json", SearchOption.TopDirectoryOnly)
            .Select(path => (Path: path, FileName: Path.GetFileNameWithoutExtension(path)))
            .Where(file => Guid.TryParse(file.FileName, out _))
            .OrderBy(file => file.FileName, StringComparer.Ordinal)
            .Select(file => {
                var planId = Guid.Parse(file.FileName);

                return LoadPlanFile(file.Path, planId, factoryGame);
            })
            .ToArray();
    }

    public void SaveManifest(
        FactoryWorkspace workspace,
        DefinitionSource definition,
        Guid? selectedPlanId,
        IReadOnlyList<PlanViewportState> planViewports
    ) {
        var json = WorkspaceManifestSerializer.Serialize(workspace, definition, selectedPlanId, planViewports);

        Directory.CreateDirectory(RootPath);
        Directory.CreateDirectory(Path.Combine(RootPath, PlansDirectoryName));
        Directory.CreateDirectory(Path.Combine(RootPath, TrashDirectoryName));

        WriteSafely(Path.Combine(RootPath, ManifestFileName), json);
    }

    public void SavePlan(Plan plan) {
        var json = PlanDocumentSerializer.Serialize(plan);
        WriteSafely(GetPlanPath(PlansDirectoryName, plan.Id), json);
    }

    public void SaveTrashedPlan(Plan plan) {
        var json = PlanDocumentSerializer.Serialize(plan);
        WriteSafely(GetPlanPath(TrashDirectoryName, plan.Id), json);
    }

    public void SavePlanDocument(Plan plan, string path) {
        var json = PlanDocumentSerializer.Serialize(plan);
        WriteSafely(Path.GetFullPath(path), json);
    }

    public void DeletePlan(Guid planId) {
        File.Delete(GetPlanPath(PlansDirectoryName, planId));
    }

    internal void CopyWorkspace(string destinationPath) {
        var source = LoadManifest();

        CloneWorkspace(
            destinationPath,
            source,
            WorkspaceCloneMode.Copy,
            source.Workspace.Game,
            source.Definition,
            destination => CopyDefinition(destination)
        );
    }

    internal void RetargetWorkspace(string destinationPath, DownloadedDefinition target) {
        var source = LoadManifest();

        ValidateDefinition(target.Game, target);
        ValidateRetarget(source.Workspace.Game, target.Game);

        CloneWorkspace(
            destinationPath,
            source,
            WorkspaceCloneMode.Retarget,
            target.Game,
            target.Source,
            destination => destination.WriteDefinition(target)
        );
    }

    private void CloneWorkspace(
        string destinationPath,
        WorkspaceManifestState sourceManifest,
        WorkspaceCloneMode mode,
        GameReference targetGame,
        DefinitionSource targetSource,
        Action<WorkspaceRepository> writeDefinition
    ) {
        var destinationRepository = new WorkspaceRepository(destinationPath);
        destinationRepository.ValidateCreateLocation();

        if (PathsEqual(RootPath, destinationRepository.RootPath)) {
            throw new InvalidOperationException("Choose a destination outside the active factory.");
        }

        var stagingPath = CreateStagingPath(destinationRepository.RootPath);

        try {
            var stagingRepository = new WorkspaceRepository(stagingPath);
            var clonedWorkspace = new FactoryWorkspace(
                Guid.NewGuid(),
                sourceManifest.Workspace.Name,
                targetGame,
                sourceManifest.Workspace.ReferencedPlanIds
            );

            writeDefinition(stagingRepository);
            stagingRepository.SaveManifest(
                clonedWorkspace,
                targetSource,
                sourceManifest.SelectedPlanId,
                sourceManifest.PlanViewports
            );

            if (mode == WorkspaceCloneMode.Copy) {
                CopyActivePlanFiles(stagingRepository, sourceManifest.Workspace.ReferencedPlanIds);
                CopyTrashFiles(stagingRepository);
            } else {
                RetargetActivePlans(stagingRepository, sourceManifest.Workspace, targetGame);
            }

            stagingRepository.Load();
            PublishStaging(stagingPath, destinationRepository);
        } finally {
            TryDeleteDirectory(stagingPath);
        }
    }

    public void MovePlanToTrash(Guid planId) {
        MovePlanFile(PlansDirectoryName, TrashDirectoryName, planId);
    }

    public void RestorePlanFromTrash(Guid planId) {
        MovePlanFile(TrashDirectoryName, PlansDirectoryName, planId);
    }

    private PlanLoadResult LoadPlanFile(string path, Guid expectedPlanId, GameReference factoryGame) {
        try {
            var plan = PlanDocumentSerializer.Deserialize(File.ReadAllText(path));

            if (plan.Id != expectedPlanId) {
                throw new InvalidDataException(
                    $"Plan file identity '{plan.Id}' does not match reference '{expectedPlanId}'."
                );
            }

            if (plan.Game.GameId != factoryGame.GameId) {
                throw new InvalidDataException("A plan must target the same game as its factory.");
            }

            return new LoadedPlanResult(plan);
        } catch (Exception exception) when (IsPlanLoadFailure(exception)) {
            return new UnavailablePlanResult(expectedPlanId, GetPlanLoadFailureReason(exception));
        }
    }

    private string GetPlanPath(string directoryName, Guid planId) {
        return Path.Combine(RootPath, directoryName, $"{planId:D}.json");
    }

    private void MovePlanFile(string sourceDirectoryName, string destinationDirectoryName, Guid planId) {
        var sourcePath = GetPlanPath(sourceDirectoryName, planId);
        var destinationPath = GetPlanPath(destinationDirectoryName, planId);

        Directory.CreateDirectory(Path.Combine(RootPath, destinationDirectoryName));
        File.Move(sourcePath, destinationPath);
    }

    private void CopyActivePlanFiles(
        WorkspaceRepository destination,
        IReadOnlyList<Guid> planIds
    ) {
        foreach (var planId in planIds) {
            var sourcePath = GetPlanPath(PlansDirectoryName, planId);

            if (File.Exists(sourcePath)) {
                File.Copy(sourcePath, destination.GetPlanPath(PlansDirectoryName, planId));
            }
        }
    }

    private void CopyTrashFiles(WorkspaceRepository destination) {
        var sourceTrashPath = Path.Combine(RootPath, TrashDirectoryName);

        if (!Directory.Exists(sourceTrashPath)) {
            return;
        }

        var destinationTrashPath = Path.Combine(destination.RootPath, TrashDirectoryName);

        foreach (var sourcePath in Directory.EnumerateFiles(sourceTrashPath, "*", SearchOption.TopDirectoryOnly)) {
            File.Copy(sourcePath, Path.Combine(destinationTrashPath, Path.GetFileName(sourcePath)));
        }
    }

    private void RetargetActivePlans(
        WorkspaceRepository destination,
        FactoryWorkspace sourceWorkspace,
        GameReference targetGame
    ) {
        foreach (var planId in sourceWorkspace.ReferencedPlanIds) {
            var result = LoadPlan(planId, sourceWorkspace.Game);

            if (result is UnavailablePlanResult unavailable) {
                throw new InvalidDataException(
                    $"Plan '{planId}' is unavailable and cannot be retargeted: {unavailable.Reason}"
                );
            }

            var sourcePlan = ((LoadedPlanResult)result).Plan;
            var document = PlanDocumentSerializer.ToDocument(sourcePlan) with {
                Game = new GameReferenceDocument {
                    GameId = targetGame.GameId,
                    VersionId = targetGame.VersionId,
                    VariantId = targetGame.VariantId
                }
            };

            destination.SavePlan(PlanDocumentSerializer.FromDocument(document));
        }
    }

    private static void ValidateRetarget(GameReference sourceGame, GameReference targetGame) {
        if (targetGame.GameId != sourceGame.GameId) {
            throw new InvalidOperationException("A factory can only be retargeted within the same game.");
        }

        if (targetGame == sourceGame) {
            throw new InvalidOperationException("Choose a different version or variant.");
        }
    }

    private static void ValidateDefinition(GameReference game, DownloadedDefinition definition) {
        if (definition.Game != game) {
            throw new InvalidOperationException("The definition does not match the factory game.");
        }
    }

    private void WriteDefinition(DownloadedDefinition definition) {
        var iconsPath = Path.Combine(RootPath, IconsDirectoryName);

        WriteSafely(Path.Combine(RootPath, DefinitionFileName), definition.Bundle.Content);

        foreach (var (location, icon) in definition.Bundle.Icons) {
            WriteSafely(Path.Combine(iconsPath, EmbeddedIcons.FileName(location, icon.Format)), icon.Content);
        }
    }

    /// <summary>Swaps in a newer definition and its icons, restoring the old icons if the swap fails.</summary>
    internal void ReplaceDefinition(DownloadedDefinition definition) {
        ValidateDefinition(LoadManifest().Workspace.Game, definition);

        var stagingPath = Path.Combine(RootPath, $".definition.{Guid.NewGuid():N}.staging");
        var iconsPath = Path.Combine(RootPath, IconsDirectoryName);
        var retiredIconsPath = Path.Combine(stagingPath, "retired-icons");
        var stagedIconsPath = Path.Combine(stagingPath, IconsDirectoryName);
        var iconsRetired = false;

        try {
            var staging = new WorkspaceRepository(stagingPath);
            staging.WriteDefinition(definition);
            Directory.CreateDirectory(stagedIconsPath);

            if (Directory.Exists(iconsPath)) {
                Directory.Move(iconsPath, retiredIconsPath);
                iconsRetired = true;
            }

            Directory.Move(stagedIconsPath, iconsPath);
            File.Move(Path.Combine(stagingPath, DefinitionFileName), Path.Combine(RootPath, DefinitionFileName), true);
        } catch {
            if (iconsRetired && !Directory.Exists(iconsPath)) {
                Directory.Move(retiredIconsPath, iconsPath);
            } else if (iconsRetired) {
                TryDeleteDirectory(iconsPath);
                Directory.Move(retiredIconsPath, iconsPath);
            }

            throw;
        } finally {
            TryDeleteDirectory(stagingPath);
        }
    }

    private void CopyDefinition(WorkspaceRepository destination) {
        File.Copy(
            Path.Combine(RootPath, DefinitionFileName),
            Path.Combine(Directory.CreateDirectory(destination.RootPath).FullName, DefinitionFileName)
        );

        var sourceIconsPath = Path.Combine(RootPath, IconsDirectoryName);

        if (!Directory.Exists(sourceIconsPath)) {
            return;
        }

        var destinationIconsPath = Directory.CreateDirectory(Path.Combine(destination.RootPath, IconsDirectoryName)).FullName;

        foreach (var sourcePath in Directory.EnumerateFiles(sourceIconsPath, "*", SearchOption.TopDirectoryOnly)) {
            File.Copy(sourcePath, Path.Combine(destinationIconsPath, Path.GetFileName(sourcePath)));
        }
    }

    private static string CreateStagingPath(string destinationPath) {
        var parentPath = Path.GetDirectoryName(destinationPath)
                         ?? throw new InvalidOperationException("The destination has no parent directory.");
        var destinationName = Path.GetFileName(destinationPath);
        Directory.CreateDirectory(parentPath);

        return Path.Combine(parentPath, $".{destinationName}.{Guid.NewGuid():N}.staging");
    }

    private static void PublishStaging(
        string stagingPath,
        WorkspaceRepository destination
    ) {
        destination.ValidateCreateLocation();
        var destinationExisted = Directory.Exists(destination.RootPath);

        if (destinationExisted) {
            Directory.Delete(destination.RootPath);
        }

        try {
            Directory.Move(stagingPath, destination.RootPath);
        } catch (Exception exception) {
            if (destinationExisted && !Directory.Exists(destination.RootPath)) {
                try {
                    Directory.CreateDirectory(destination.RootPath);
                } catch (Exception restoreException) when (restoreException is IOException or UnauthorizedAccessException) {
                    throw new AggregateException(
                        "Unable to restore the empty destination after publishing failed.",
                        exception,
                        restoreException
                    );
                }
            }

            throw;
        }
    }

    private static void TryDeleteDirectory(string path) {
        try {
            if (Directory.Exists(path)) {
                Directory.Delete(path, true);
            }
        } catch (IOException) {
        } catch (UnauthorizedAccessException) {
        }
    }

    private static bool PathsEqual(string left, string right) {
        return (OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .Equals(left, right);
    }

    private static bool IsPlanLoadFailure(Exception exception) {
        return exception is IOException
            or UnauthorizedAccessException
            or JsonException
            or InvalidDataException
            or NotSupportedException
            or ArgumentException;
    }

    private static string GetPlanLoadFailureReason(Exception exception) {
        return exception is FileNotFoundException or DirectoryNotFoundException
            ? "The plan file is missing."
            : exception.Message;
    }

    private static void WriteSafely(string destinationPath, string contents) {
        WriteSafely(destinationPath, new UTF8Encoding(false).GetBytes(contents));
    }

    private static void WriteSafely(string destinationPath, byte[] contents) {
        var directoryPath = Path.GetDirectoryName(destinationPath)
                            ?? throw new InvalidOperationException("The destination has no parent directory.");

        Directory.CreateDirectory(directoryPath);

        var temporaryPath = Path.Combine(
            directoryPath,
            $".{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.tmp"
        );

        try {
            File.WriteAllBytes(temporaryPath, contents);
            File.Move(temporaryPath, destinationPath, true);
        } finally {
            try {
                File.Delete(temporaryPath);
            } catch (IOException) {
            } catch (UnauthorizedAccessException) {
            }
        }
    }
}
