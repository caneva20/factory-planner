using Avalonia.Media;

namespace FactoryPlanner.UI.Tests;

public sealed class IconColorSamplerTests {
    [Fact]
    public void ASolidIconKeepsItsHue() {
        var color = Assert.IsType<Color>(IconColorSampler.FromRgba(Pixels((200, 40, 40, 255), 16)));

        var hsv = color.ToHsv();
        Assert.True(hsv.H is < 5 or > 355, $"Expected a red hue, got {hsv.H}.");
        Assert.InRange(hsv.S, .45, .85);
        Assert.InRange(hsv.V, .6, .92);
    }

    [Fact]
    public void TransparentPixelsAreIgnored() {
        var pixels = Pixels((0, 0, 0, 0), 48).Concat(Pixels((40, 40, 220, 255), 16)).ToArray();

        var hsv = IconColorSampler.FromRgba(pixels)!.Value.ToHsv();

        Assert.InRange(hsv.H, 235, 245);
    }

    [Fact]
    public void ASaturatedSubjectOutweighsDarkAndGrayOutlines() {
        var pixels = Pixels((30, 30, 30, 255), 20)
            .Concat(Pixels((140, 140, 140, 255), 20))
            .Concat(Pixels((230, 120, 20, 255), 24))
            .ToArray();

        var hsv = IconColorSampler.FromRgba(pixels)!.Value.ToHsv();

        Assert.InRange(hsv.H, 25, 35);
        Assert.True(hsv.S >= .45);
    }

    [Fact]
    public void AGrayIconStaysGrayButLegible() {
        var hsv = IconColorSampler.FromRgba(Pixels((20, 20, 20, 255), 16))!.Value.ToHsv();

        Assert.True(hsv.S < .12);
        Assert.InRange(hsv.V, .6, .92);
    }

    [Fact]
    public void AnEmptyIconHasNoColor() {
        Assert.Null(IconColorSampler.FromRgba(Pixels((255, 0, 0, 0), 16)));
        Assert.Null(IconColorSampler.FromRgba([]));
    }

    private static byte[] Pixels((byte R, byte G, byte B, byte A) pixel, int count) =>
        Enumerable.Repeat<byte[]>([pixel.R, pixel.G, pixel.B, pixel.A], count).SelectMany(bytes => bytes).ToArray();
}
