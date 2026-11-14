using System.Text.Json.Serialization;

namespace FactoryPlanner.Models;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(DefaultPlanIcon), "default")]
[JsonDerivedType(typeof(GameEntityPlanIcon), "gameEntity")]
public abstract record PlanIcon {
    public static PlanIcon Default { get; } = new DefaultPlanIcon();
}

public sealed record DefaultPlanIcon : PlanIcon;

public enum PlanIconEntityKind {
    Item,
    Recipe,
    Machine
}

public sealed record GameEntityPlanIcon : PlanIcon {
    public required string GameId { get; init; }
    public required PlanIconEntityKind EntityKind { get; init; }
    public required string EntityId { get; init; }
}
