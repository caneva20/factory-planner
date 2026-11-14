using System.Collections.Generic;

namespace FactoryPlanner.UI.Services;

/// <param name="Caution">Shown after <paramref name="Value"/> in the warning color.</param>
public sealed record ConfirmationFact(string Label, string Value, string Caution = "", bool IsMuted = false) {
    public string CautionText => Value.Length > 0 && Caution.Length > 0 ? $" · {Caution}" : Caution;
}

public enum InformationKind {
    Information,
    Error,
    Warning,
    Brand
}

public sealed record ConfirmationDetail {
    public static ConfirmationDetail Reason(string reason) => new() { Facts = [new ConfirmationFact("Reason", reason)] };

    public string Note { get; init; } = "";
    public double LabelWidth { get; init; } = 88;
    public bool IsCaution { get; init; }
    public IReadOnlyList<ConfirmationFact> Facts { get; init; } = [];
}
