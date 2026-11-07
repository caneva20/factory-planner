using Avalonia.Controls;
using System;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Controls;

public partial class CanvasReadout : UserControl {
    public CanvasReadout() {
        InitializeComponent();
        UpdatePosition(0, 0);
    }

    public void ShowPosition(bool show) {
        PositionItem.IsVisible = show;
    }

    public void ShowCells(bool show) {
        CellText.IsVisible = show;
    }

    public void UpdatePosition(double x, double y) {
        PositionXText.Text = $"X {x:0.#}";
        PositionYText.Text = $"Y {y:0.#}";
        CellText.Text = $"Cell {Math.Floor(x / GridSpacing):0}, {Math.Floor(y / GridSpacing):0}";
    }
}
