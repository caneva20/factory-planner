using System.Text;
using System.Text.Json;
using FactoryPlanner.Models;
using FactoryPlanner.Services;

namespace FactoryPlanner.Persistence;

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
