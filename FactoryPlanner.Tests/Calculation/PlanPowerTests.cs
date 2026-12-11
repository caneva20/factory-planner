using FactoryPlanner.Calculation;

namespace FactoryPlanner.Tests.Calculation;

public sealed class PlanPowerTests {
    [Theory]
    [InlineData(8, "8 W")]
    [InlineData(8000, "8 kW")]
    [InlineData(1_500_000, "1.5 MW")]
    [InlineData(0, "0 W")]
    public void FormatsWithSiPrefix(double amount, string expected) {
        Assert.Equal(expected, PlanPower.Format(amount, "W"));
    }
}
