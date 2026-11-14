using System.Text.Json.Serialization;

namespace FactoryPlanner.Models;

public sealed class Plan {
    public Guid Id { get; }
    public string Name { get; private set; }
    public GameReference Game { get; }
    public PlanSettings Settings { get; set; } = new();
    public PlanIcon Icon { get; private set; } = PlanIcon.Default;

    [JsonIgnore]
    public List<Node> Nodes { get; } = [];

    [JsonIgnore]
    public List<NodeConnection> Connections { get; } = [];

    [JsonIgnore]
    public List<NodeGroup> Groups { get; } = [];

    [JsonConstructor]
    public Plan(Guid id, string name, GameReference game) {
        if (id == Guid.Empty) {
            throw new ArgumentException("A plan identity is required.", nameof(id));
        }

        Id = id;
        Name = NormalizeName(name);
        Game = game;
    }

    public void Rename(string name) {
        Name = NormalizeName(name);
    }

    public void ChangeIcon(PlanIcon icon) {
        if (icon is GameEntityPlanIcon entity
            && (string.IsNullOrWhiteSpace(entity.GameId)
                || string.IsNullOrWhiteSpace(entity.EntityId)
                || !Enum.IsDefined(entity.EntityKind))) {
            throw new ArgumentException("A plan icon must identify a game entity.", nameof(icon));
        }

        Icon = icon;
    }

    private static string NormalizeName(string name) {
        var normalizedName = name.Trim();

        return normalizedName.Length > 0
            ? normalizedName
            : throw new ArgumentException("A plan name is required.", nameof(name));
    }
}
