using Avalonia.Media;
using SkiaSharp;
using System;

namespace FactoryPlanner.UI;

/// <summary>Picks the color an icon is recognized by: its dominant saturated hue, not a muddy mean.</summary>
internal static class IconColorSampler {
    private const int SampleSize = 32;
    private const byte MinimumAlpha = 128;
    private const double GrayWeight = .02;
    private const double GraySaturation = .12;
    private const double MinimumSaturation = .45;
    private const double MaximumSaturation = .85;
    private const double MinimumValue = .6;
    private const double MaximumValue = .92;

    public static Color? FromEncodedImage(byte[] encoded) {
        using var source = SKBitmap.Decode(encoded);

        if (source is null) {
            return null;
        }

        var scale = Math.Min(1d, SampleSize / (double)Math.Max(source.Width, source.Height));
        var info = new SKImageInfo(
            Math.Max(1, (int)Math.Round(source.Width * scale)),
            Math.Max(1, (int)Math.Round(source.Height * scale)),
            SKColorType.Rgba8888,
            SKAlphaType.Unpremul
        );

        using var sample = source.Resize(info, SKSamplingOptions.Default);

        return sample is null ? null : FromRgba(sample.GetPixelSpan());
    }

    /// <param name="rgba">Straight-alpha pixels, four bytes each.</param>
    public static Color? FromRgba(ReadOnlySpan<byte> rgba) {
        double red = 0, green = 0, blue = 0, total = 0;

        for (var i = 0; i + 3 < rgba.Length; i += 4) {
            if (rgba[i + 3] < MinimumAlpha) {
                continue;
            }

            var pixel = Color.FromRgb(rgba[i], rgba[i + 1], rgba[i + 2]).ToHsv();
            var weight = pixel.S * pixel.V + GrayWeight;

            red += rgba[i] * weight;
            green += rgba[i + 1] * weight;
            blue += rgba[i + 2] * weight;
            total += weight;
        }

        if (total == 0) {
            return null;
        }

        var average = Color.FromRgb((byte)Math.Round(red / total), (byte)Math.Round(green / total), (byte)Math.Round(blue / total));

        return MakeLegible(average.ToHsv());
    }

    private static Color MakeLegible(HsvColor color) {
        var saturation = color.S < GraySaturation ? color.S : Math.Clamp(color.S, MinimumSaturation, MaximumSaturation);
        var value = Math.Clamp(color.V, MinimumValue, MaximumValue);

        return new HsvColor(1, color.H, saturation, value).ToRgb();
    }
}
