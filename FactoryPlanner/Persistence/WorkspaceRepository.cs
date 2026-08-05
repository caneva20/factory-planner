using System.Text;
using System.Text.Json;
using FactoryPlanner.Models;
using FactoryPlanner.Services;

namespace FactoryPlanner.Persistence;

internal enum WorkspaceCloneMode {
    Copy,
    Retarget
}

public sealed class WorkspaceRepository {
    public const string ManifestFileName = "factory.json";
    public const string PlansDirectoryName = "plans";
    public const string TrashDirectoryName = "trash";

    private readonly GameCatalog _gameCatalog;

    public string RootPath { get; }

    public WorkspaceRepository(string workspacePath, GameCatalog gameCatalog) {
        if (string.IsNullOrWhiteSpace(workspacePath)) {
            throw new ArgumentException("A workspace path is required.", nameof(workspacePath));
        }

        RootPath = Path.GetFullPath(workspacePath);
        _gameCatalog = gameCatalog;
    }

    public WorkspaceLoadResult Load() {
        var manifest = LoadManifest();

        var activePlans = manifest.Workspace.ReferencedPlanIds
            .Select(planId => LoadPlan(planId, manifest.Workspace.Game))
            .ToArray();

        foreach (var loadedPlan in activePlans.OfType<LoadedPlanResult>()) {
            manifest.Workspace.AddPlan(loadedPlan.Plan);
        }

        return new WorkspaceLoadResult {
            Workspace = manifest.Workspace,
            SelectedPlanId = manifest.SelectedPlanId,
            PlanViewports = manifest.PlanViewports,
            ActivePlans = activePlans,
            TrashedPlans = LoadTrash(manifest.Workspace.Game)
        };
    }

    public WorkspaceManifestState LoadManifest() {
        var manifestJson = File.ReadAllText(Path.Combine(RootPath, ManifestFileName));
        var manifest = WorkspaceManifestSerializer.Deserialize(manifestJson);

        if (!_gameCatalog.Supports(manifest.Workspace.Game)) {
            throw new NotSupportedException(
                $"Game {FormatGame(manifest.Workspace.Game)} is not supported."
            );
        }

        return manifest;
    }

    public void Create(FactoryWorkspace workspace) {
        ValidateCreateLocation();

        SaveManifest(workspace, null, []);
    }

    public void ValidateCreateLocation() {
        if (Directory.Exists(RootPath) && Directory.EnumerateFileSystemEntries(RootPath).Any()) {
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
        var plan = PlanDocumentSerializer.Deserialize(File.ReadAllText(path));

        if (!_gameCatalog.Supports(plan.Game)) {
            throw new NotSupportedException(
                $"Game {FormatGame(plan.Game)} is not supported."
            );
        }

        return plan;
    }

    public WorkspaceLoadResult LoadWorkspace(string path) {
        return new WorkspaceRepository(path, _gameCatalog).Load();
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
        Guid? selectedPlanId,
        IReadOnlyList<PlanViewportState> planViewports
    ) {
        var json = WorkspaceManifestSerializer.Serialize(workspace, selectedPlanId, planViewports);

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

    internal void CloneWorkspace(
        string destinationPath,
        GameReference targetGame,
        WorkspaceCloneMode mode
    ) {
        var sourceManifest = LoadManifest();
        ValidateClone(sourceManifest.Workspace.Game, targetGame, mode);

        var destinationRepository = new WorkspaceRepository(destinationPath, _gameCatalog);
        destinationRepository.ValidateCreateLocation();

        if (PathsEqual(RootPath, destinationRepository.RootPath)) {
            throw new InvalidOperationException("Choose a destination outside the active factory.");
        }

        var stagingPath = CreateStagingPath(destinationRepository.RootPath);

        try {
            var stagingRepository = new WorkspaceRepository(stagingPath, _gameCatalog);
            var clonedWorkspace = new FactoryWorkspace(
                Guid.NewGuid(),
                sourceManifest.Workspace.Name,
                targetGame,
                sourceManifest.Workspace.ReferencedPlanIds
            );

            stagingRepository.SaveManifest(
                clonedWorkspace,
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

            if (!_gameCatalog.Supports(plan.Game)) {
                throw new NotSupportedException(
                    $"Game {FormatGame(plan.Game)} is not supported."
                );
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

    private void ValidateClone(
        GameReference sourceGame,
        GameReference targetGame,
        WorkspaceCloneMode mode
    ) {
        if (!_gameCatalog.Supports(targetGame)) {
            throw new NotSupportedException($"Game {FormatGame(targetGame)} is not supported.");
        }

        if (targetGame.GameId != sourceGame.GameId) {
            throw new InvalidOperationException("A factory can only be retargeted within the same game.");
        }

        if (mode == WorkspaceCloneMode.Copy && targetGame != sourceGame) {
            throw new InvalidOperationException("A factory copy must keep the source game context.");
        }

        if (mode == WorkspaceCloneMode.Retarget && targetGame == sourceGame) {
            throw new InvalidOperationException("Choose a different version or variant.");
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

    private static string FormatGame(GameReference game) {
        return $"{game.GameId}/{game.VersionId}/{game.VariantId}";
    }

    private static void WriteSafely(string destinationPath, string contents) {
        var directoryPath = Path.GetDirectoryName(destinationPath)
                            ?? throw new InvalidOperationException("The destination has no parent directory.");

        Directory.CreateDirectory(directoryPath);

        var temporaryPath = Path.Combine(
            directoryPath,
            $".{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.tmp"
        );

        try {
            File.WriteAllText(temporaryPath, contents, new UTF8Encoding(false));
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
