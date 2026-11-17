using Avalonia.Media;
using Avalonia.Media.Imaging;
using FactoryPlanner.Definitions;
using FactoryPlanner.IconPacks;
using SkiaSharp;
using Svg.Skia;
using System;
using System.Collections.Generic;
using System.IO;

namespace FactoryPlanner.UI;

internal abstract record EditorIconContent {
    public sealed record Glyph(Geometry Geometry) : EditorIconContent;

    public sealed record Picture(Bitmap Image, byte[] Encoded) : EditorIconContent {
        private readonly Lazy<Color?> _tint = new(() => IconColorSampler.FromEncodedImage(Encoded));

        /// <summary>The icon's characteristic color, sampled on first use.</summary>
        public Color? Tint => _tint.Value;
    }
}

/// <summary>Resolves the icon a definition names to an embedded image, falling back to a built-in glyph.</summary>
internal sealed class EditorIconLibrary(Func<string, DefinitionIcon?> loader, FactoryIconService? factoryIcons = null) {
    private const int SvgRasterSize = 128;

    private readonly Dictionary<string, EditorIconContent> _cache = [];

    public static EditorIconLibrary Empty { get; } = new(_ => null);

    /// <summary>The icons of the open factory; replaced whenever a factory is opened or closed.</summary>
    private static EditorIconLibrary _current = Empty;
    public static event Action? CurrentChanged;
    public static EditorIconLibrary Current {
        get => _current;
        set {
            _current = value;
            CurrentChanged?.Invoke();
        }
    }

    public static string? ForEntity(IconEntityKind kind, string? entityId, string? fallback = null) =>
        entityId is null ? fallback
            : $"factory-icon:{kind}:{Uri.EscapeDataString(entityId)}:{Uri.EscapeDataString(fallback ?? string.Empty)}";

    public EditorIconContent Resolve(string? iconId) {
        if (iconId is null) {
            return Glyph(null);
        }

        if (!_cache.TryGetValue(iconId, out var content)) {
            content = ResolveContent(iconId);
            _cache[iconId] = content;
        }

        return content;
    }

    /// <summary>The icon's characteristic color, or null for built-in glyphs and missing icons.</summary>
    public Color? ResolveTint(string? iconId) => (Resolve(iconId) as EditorIconContent.Picture)?.Tint;

    private static EditorIconContent Glyph(string? iconId) => new EditorIconContent.Glyph(EditorIconRegistry.Resolve(iconId));

    private EditorIconContent ResolveContent(string iconId) {
        if (iconId.StartsWith("factory-icon:", StringComparison.Ordinal)) {
            var parts = iconId.Split(':', 4);
            if (parts.Length == 4 && Enum.TryParse<IconEntityKind>(parts[1], out var kind) && Enum.IsDefined(kind)) {
                var entityId = Uri.UnescapeDataString(parts[2]);
                var fallback = parts[3].Length == 0 ? null : Uri.UnescapeDataString(parts[3]);
                var image = factoryIcons?.Resolve(kind, entityId);
                return LoadPicture(image)
                    ?? (fallback is null ? null : LoadPicture(loader(fallback)))
                    ?? Glyph(fallback);
            }
        }
        return LoadPicture(loader(iconId)) ?? Glyph(iconId);
    }

    private static EditorIconContent? LoadPicture(DefinitionIcon? icon) {
        if (icon is null) return null;
        try {
            var encoded = icon.Format == IconFormat.Svg ? RasterizeSvg(icon.Content) : icon.Content;
            using var stream = new MemoryStream(encoded);

            return new EditorIconContent.Picture(new Bitmap(stream), encoded);
        } catch (Exception exception) when (exception is ArgumentException or InvalidDataException or InvalidOperationException) {
            return null;
        }
    }

    private static byte[] RasterizeSvg(byte[] content) {
        using var svg = new SKSvg();

        using var source = new MemoryStream(content);

        if (svg.Load(source) is not { } picture || picture.CullRect.Width <= 0 || picture.CullRect.Height <= 0) {
            throw new InvalidDataException("The SVG has no drawable area.");
        }

        var scale = SvgRasterSize / Math.Max(picture.CullRect.Width, picture.CullRect.Height);
        var width = Math.Max(1, (int)Math.Ceiling(picture.CullRect.Width * scale));
        var height = Math.Max(1, (int)Math.Ceiling(picture.CullRect.Height * scale));

        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.Scale(scale);
        surface.Canvas.Translate(-picture.CullRect.Left, -picture.CullRect.Top);
        surface.Canvas.DrawPicture(picture);

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
