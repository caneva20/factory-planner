namespace FactoryPlanner.Calculation;

public static class PlanPower {
    private static readonly string[] Prefixes = ["", "k", "M", "G", "T"];

    /// <summary>Formats a per-second power amount with an SI prefix, such as <c>8 kW</c>.</summary>
    public static string Format(double amount, string unit) {
        var prefix = 0;
        while (Math.Abs(amount) >= 1000 && prefix < Prefixes.Length - 1) {
            amount /= 1000;
            prefix++;
        }

        return $"{amount:0.###} {Prefixes[prefix]}{unit}";
    }
}
