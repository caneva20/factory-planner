using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using FactoryPlanner.Definitions;
using FactoryPlanner.UI.Controls;
using SkiaSharp;

namespace FactoryPlanner.UI.Tests;

public sealed class EditorIconLibraryTests : IDisposable {
    private const string Svg = """<svg xmlns="http://www.w3.org/2000/svg" width="40" height="20"><rect width="40" height="20" fill="red"/></svg>""";

    public void Dispose() => EditorIconLibrary.Current = EditorIconLibrary.Empty;

    [AvaloniaFact]
    public void ResolvesAnEmbeddedPngToItsImage() {
        var library = LibraryWith(("icons/a.png", new DefinitionIcon(IconFormat.Png, Png(8, 4))));

        var picture = Assert.IsType<EditorIconContent.Picture>(library.Resolve("icons/a.png"));

        Assert.Equal(8, picture.Image.Size.Width);
        Assert.Equal(4, picture.Image.Size.Height);
    }

    [AvaloniaFact]
    public void RasterizesAnEmbeddedSvgKeepingItsAspectRatio() {
        var library = LibraryWith(("icons/a.svg", new DefinitionIcon(IconFormat.Svg, System.Text.Encoding.UTF8.GetBytes(Svg))));

        var picture = Assert.IsType<EditorIconContent.Picture>(library.Resolve("icons/a.svg"));

        Assert.Equal(2, picture.Image.Size.Width / picture.Image.Size.Height);
    }

    [AvaloniaFact]
    public void FallsBackToABuiltInGlyphWhenNothingIsEmbeddedOrTheImageIsCorrupt() {
        var library = LibraryWith(("icons/bad.png", new DefinitionIcon(IconFormat.Png, [1, 2, 3])));

        Assert.IsType<EditorIconContent.Glyph>(library.Resolve("furnace"));
        Assert.IsType<EditorIconContent.Glyph>(library.Resolve("icons/missing.png"));
        Assert.IsType<EditorIconContent.Glyph>(library.Resolve("icons/bad.png"));
        Assert.IsType<EditorIconContent.Glyph>(library.Resolve(null));
    }

    [AvaloniaFact]
    public void SamplesTheTintOfAPictureAndHasNoneForGlyphs() {
        var library = LibraryWith(("icons/a.png", new DefinitionIcon(IconFormat.Png, Png(8, 8))));

        var tint = library.ResolveTint("icons/a.png");

        Assert.NotNull(tint);
        Assert.True(tint.Value.ToHsv().H is < 5 or > 355);
        Assert.Null(library.ResolveTint("furnace"));
        Assert.Null(library.ResolveTint(null));
    }

    [AvaloniaFact]
    public void TheControlShowsTheEmbeddedImageInsteadOfAGlyph() {
        EditorIconLibrary.Current = LibraryWith(("icons/a.png", new DefinitionIcon(IconFormat.Png, Png(8, 8))));

        var picture = new PathIcon();
        var glyph = new PathIcon();
        EditorIcon.Apply(picture, "icons/a.png");
        EditorIcon.Apply(glyph, "furnace");

        Assert.Null(picture.Data);
        Assert.IsType<ImageBrush>(picture.Background);
        Assert.NotNull(glyph.Data);
        Assert.Null(glyph.Background);
    }

    private static EditorIconLibrary LibraryWith(params (string Location, DefinitionIcon Icon)[] icons) {
        var byLocation = icons.ToDictionary(entry => entry.Location, entry => entry.Icon);

        return new EditorIconLibrary(location => byLocation.GetValueOrDefault(location));
    }

    private static byte[] Png(int width, int height) {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Red);
        using var image = SKImage.FromBitmap(bitmap);

        return image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }
}
