using Avalonia;
using Avalonia.Controls;
using Avalonia.Rendering;

namespace FactoryPlanner.UI.Controls;

internal sealed class WorldCanvas : Canvas, ICustomHitTest {
    // GridCanvas clips input to the viewport. Its world canvas must also accept
    // blank-space hits outside the positive-only layout bounds.
    public bool HitTest(Point point) => true;
}
