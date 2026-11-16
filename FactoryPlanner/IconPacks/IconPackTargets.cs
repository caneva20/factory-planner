using FactoryPlanner.Definitions;

namespace FactoryPlanner.IconPacks;

internal static class IconPackTargets {
    public static IconPackTarget For(DefinitionSource source) => new() {
        Source = source.RepositoryUrl,
        Game = source.Metadata.Game.GameId,
        Version = source.Metadata.Game.VersionId,
        Variant = source.Metadata.Game.VariantId
    };

    public static string Key(IconPackTarget target) {
        var source = LocationResolver.FromUserInput(target.Source).AbsoluteUri;
        return string.Join('\n', source, target.Game, target.Version, target.Variant);
    }
}
