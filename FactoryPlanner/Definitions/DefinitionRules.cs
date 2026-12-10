using System.Text.RegularExpressions;

namespace FactoryPlanner.Definitions;

internal static partial class DefinitionRules {
    public const string OutputChanceFeature = "outputChance";
    public const string FamilySpeedsFeature = "machineFamilySpeeds";
    public const string ClockFeature = "machineClock";
    public const string ModulesFeature = "machineModules";
    public const string PowerFeature = "power";

    /// <summary>Optional features this app understands.</summary>
    private static readonly HashSet<string> SupportedFeatures = [OutputChanceFeature, FamilySpeedsFeature, ClockFeature, ModulesFeature, PowerFeature];

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    [GeneratedRegex("^[a-z0-9]+([.-][a-z0-9]+)*$")]
    private static partial Regex VersionIdPattern();

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256Pattern();

    public static void RequireSchemaVersion(int actual, int supported, string subject) {
        if (actual != supported) {
            throw new NotSupportedException(
                $"{subject} schema version '{actual}' is not supported."
            );
        }
    }

    public static void RequireFeatures(IReadOnlyList<string> features, string subject) {
        var unsupported = features.Where(feature => !SupportedFeatures.Contains(feature)).ToArray();

        if (unsupported.Length > 0) {
            throw new NotSupportedException(
                $"{subject} requires unsupported features: {string.Join(", ", unsupported)}."
            );
        }
    }

    public static void RequireSlug(string value, string what) {
        if (!SlugPattern().IsMatch(value)) {
            throw new InvalidDataException($"{what} '{value}' is not a valid identifier.");
        }
    }

    public static void RequireVersionId(string value, string what) {
        if (!VersionIdPattern().IsMatch(value)) {
            throw new InvalidDataException($"{what} '{value}' is not a valid version identifier.");
        }
    }

    public static void RequireSha256(string value, string what) {
        if (!Sha256Pattern().IsMatch(value)) {
            throw new InvalidDataException($"{what} '{value}' is not a lowercase SHA-256 hash.");
        }
    }

    public static void RequireText(string value, string what) {
        if (value.AsSpan().Trim().Length == 0) {
            throw new InvalidDataException($"{what} is required.");
        }
    }

    public static void RequirePositive(double value, string what) {
        if (!double.IsFinite(value) || value <= 0) {
            throw new InvalidDataException($"{what} must be a positive number.");
        }
    }

    public static void RequireFinite(double value, string what) {
        if (!double.IsFinite(value)) {
            throw new InvalidDataException($"{what} must be a finite number.");
        }
    }

    public static void RequireNonNegative(double value, string what) {
        if (!double.IsFinite(value) || value < 0) {
            throw new InvalidDataException($"{what} must be zero or a positive number.");
        }
    }

    public static void RequireChance(double value, string what) {
        if (!double.IsFinite(value) || value <= 0 || value > 1) {
            throw new InvalidDataException($"{what} must be greater than 0 and at most 1.");
        }
    }

    public static void RequireRevision(int revision, string what) {
        if (revision < 1) {
            throw new InvalidDataException($"{what} must be at least 1.");
        }
    }

    public static void RequireUnique(IEnumerable<string> ids, string what) {
        var seen = new HashSet<string>();

        foreach (var id in ids) {
            if (!seen.Add(id)) {
                throw new InvalidDataException($"Duplicate {what} identifier '{id}'.");
            }
        }
    }
}
