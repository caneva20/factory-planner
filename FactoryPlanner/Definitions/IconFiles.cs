using System.Text;

namespace FactoryPlanner.Definitions;

internal static class IconFiles {
    public const int MaxBytes = 64 * 1024;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static IconFormat? Detect(byte[] content) {
        if (content.AsSpan().StartsWith(PngSignature)) {
            return IconFormat.Png;
        }

        var head = Encoding.UTF8.GetString(content, 0, Math.Min(content.Length, 1024));

        return head.Contains("<svg", StringComparison.OrdinalIgnoreCase) ? IconFormat.Svg : null;
    }
}
