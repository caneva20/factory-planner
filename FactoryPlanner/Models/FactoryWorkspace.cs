using System.Text.Json.Serialization;

namespace FactoryPlanner.Models;

public sealed class FactoryWorkspace {
    private readonly List<Guid> _referencedPlanIds;
    private readonly List<Plan> _plans = [];

    public Guid Id { get; }
    public string Name { get; private set; }
    public GameReference Game { get; }

    [JsonIgnore]
    public IReadOnlyList<Plan> Plans => _plans;

    [JsonInclude]
    [JsonPropertyName("PlanIds")]
    internal IReadOnlyList<Guid> ReferencedPlanIds => _referencedPlanIds;

    public FactoryWorkspace(Guid id, string name, GameReference game)
        : this(id, name, game, []) {
    }

    [JsonConstructor]
    internal FactoryWorkspace(
        Guid id,
        string name,
        GameReference game,
        IReadOnlyList<Guid> referencedPlanIds
    ) {
        if (id == Guid.Empty) {
            throw new ArgumentException("A factory identity is required.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(referencedPlanIds);

        if (referencedPlanIds.Any(planId => planId == Guid.Empty)) {
            throw new ArgumentException("A referenced plan identity cannot be empty.", nameof(referencedPlanIds));
        }

        if (referencedPlanIds.Distinct().Count() != referencedPlanIds.Count) {
            throw new ArgumentException("Referenced plan identities must be unique.", nameof(referencedPlanIds));
        }

        Id = id;
        Name = NormalizeName(name);
        Game = game;
        _referencedPlanIds = [.. referencedPlanIds];
    }

    public void Rename(string name) {
        Name = NormalizeName(name);
    }

    public void AddPlan(Plan plan) {
        if (plan.Game.GameId != Game.GameId) {
            throw new ArgumentException("A plan must target the same game as its factory.", nameof(plan));
        }

        if (_plans.Any(existingPlan => existingPlan.Id == plan.Id)) {
            throw new InvalidOperationException($"A plan with identity '{plan.Id}' already exists.");
        }

        if (!_referencedPlanIds.Contains(plan.Id)) {
            _referencedPlanIds.Add(plan.Id);
        }

        var referenceIndex = _referencedPlanIds.IndexOf(plan.Id);

        var insertionIndex = _plans.FindIndex(existingPlan => _referencedPlanIds.IndexOf(existingPlan.Id) > referenceIndex);

        if (insertionIndex < 0) {
            _plans.Add(plan);
        } else {
            _plans.Insert(insertionIndex, plan);
        }
    }

    internal int RemovePlanReference(Guid planId) {
        var referenceIndex = _referencedPlanIds.IndexOf(planId);

        if (referenceIndex < 0) {
            throw new InvalidOperationException($"Plan '{planId}' is not referenced by this factory.");
        }

        _referencedPlanIds.RemoveAt(referenceIndex);
        _plans.RemoveAll(plan => plan.Id == planId);

        return referenceIndex;
    }

    internal void RestorePlanReference(Guid planId, int index, Plan? plan = null) {
        if (planId == Guid.Empty) {
            throw new ArgumentException("A referenced plan identity cannot be empty.", nameof(planId));
        }

        if (index < 0 || index > _referencedPlanIds.Count) {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        if (_referencedPlanIds.Contains(planId)) {
            throw new InvalidOperationException($"Plan '{planId}' is already referenced by this factory.");
        }

        _referencedPlanIds.Insert(index, planId);

        if (plan != null) {
            AddPlan(plan);
        }
    }

    private static string NormalizeName(string name) {
        var normalizedName = name.Trim();

        return normalizedName.Length > 0
            ? normalizedName
            : throw new ArgumentException("A factory name is required.", nameof(name));
    }
}
