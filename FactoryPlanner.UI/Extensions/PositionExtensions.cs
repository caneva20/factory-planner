using Avalonia;
using FactoryPlanner.Models;

namespace FactoryPlanner.UI.Extensions;

public static class PositionExtensions {
    public static Point ToAvaloniaPoint(this Position position) => new(position.X, position.Y);
}