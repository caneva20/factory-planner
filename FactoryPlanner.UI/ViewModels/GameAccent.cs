using Avalonia.Media;
using System.Linq;

namespace FactoryPlanner.UI.ViewModels;

/// <summary>A stable color per game id, shared by recent factories and game cards.</summary>
public static class GameAccent {
    public static IBrush For(string gameId) {
        var hue = gameId.Aggregate(0, (sum, character) => (sum * 31 + character) % 360);

        return new SolidColorBrush(new HslColor(1, hue, 0.5, 0.55).ToRgb());
    }
}
