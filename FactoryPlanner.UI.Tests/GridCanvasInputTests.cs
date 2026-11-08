using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class GridCanvasInputTests {
    [AvaloniaTheory]
    [InlineData(ConnectionStyle.Orthogonal)]
    [InlineData(ConnectionStyle.Curved)]
    public void EntirelyNegativeConnectionsRenderLikePositiveConnections(ConnectionStyle style) {
        var canvas = new WorldCanvas { Background = Brushes.Transparent };
        var path = new ConnectionPathView();
        canvas.Children.Add(path);
        var viewport = new GridCanvas { Child = canvas, BackgroundBrush = Brushes.White, IsGridVisible = false };
        var window = new Window { Width = 400, Height = 300, Content = viewport };
        byte[] Capture() {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            using var frame = window.CaptureRenderedFrame()!;
            using var pixels = frame.Lock();
            var bytes = new byte[pixels.RowBytes * pixels.Size.Height];
            System.Runtime.InteropServices.Marshal.Copy(pixels.Address, bytes, 0, bytes.Length);
            return bytes;
        }
        try {
            window.Show();
            var empty = Capture();
            path.Draw(new Point(50, 80), PortSide.Right, new Point(300, 200), PortSide.Left, style);
            var positive = Capture();
            Assert.False(empty.SequenceEqual(positive));

            path.Draw(new Point(-950, -920), PortSide.Right, new Point(-700, -800), PortSide.Left, style);
            viewport.SetViewport(1000, 1000, 1);
            var negative = Capture();
            Assert.True(positive.Zip(negative, (a, b) => Math.Abs(a - b)).Average() < .1);
            viewport.SetViewport(0, 0, 1);
            Assert.Equal(empty, Capture());
            viewport.SetViewport(1000, 1000, 1);
            Assert.Equal(negative, Capture());
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void WorldHitTestingFollowsViewportChangesAndRemainsClipped() {
        var canvas = new WorldCanvas { Background = Brushes.Transparent };
        var viewport = new GridCanvas {
            Child = canvas, Width = 300, Height = 200,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top
        };
        var window = new Window {
            Width = 600, Height = 400,
            Content = new Grid { Background = Brushes.Blue, Children = { viewport } }
        };
        var presses = 0;
        Point world = default;
        canvas.PointerPressed += (_, e) => {
            presses++;
            world = e.GetPosition(canvas);
        };
        void Click(Point point) {
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
        }
        try {
            window.Show();
            window.UpdateLayout();
            viewport.SetViewport(500, 400, .5);
            Click(new Point(100, 100));
            Assert.Equal(1, presses);
            Assert.Equal(new Point(-800, -600), world);

            Click(new Point(350, 100));
            Assert.Equal(1, presses);
            viewport.Width = 500;
            window.UpdateLayout();
            Click(new Point(350, 100));
            Assert.Equal(2, presses);
            Assert.Equal(new Point(-300, -600), world);

            viewport.SetViewport(-200000, -200000, 2);
            Click(new Point(100, 100));
            Assert.Equal(3, presses);
            Assert.Equal(new Point(100050, 100050), world);
            Click(new Point(100, 250));
            Assert.Equal(3, presses);
        } finally {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(-400, 100, .8)]
    [InlineData(100, -400, 1.5)]
    [InlineData(-400, -400, .4)]
    [InlineData(100, 100, 1.2)]
    [InlineData(-200000, -200000, .8)]
    [InlineData(200000, 200000, 1.5)]
    public void VisibleWorldReceivesCanvasAndDescendantInput(double x, double y, double zoom) {
        var canvas = new WorldCanvas { Background = Brushes.Transparent };
        var target = new Border { Width = 50, Height = 50, Background = Brushes.Red };
        Canvas.SetLeft(target, x);
        Canvas.SetTop(target, y);
        canvas.Children.Add(target);
        var viewport = new GridCanvas { Child = canvas };
        viewport.SetViewport(100 - x * zoom, 100 - y * zoom, zoom);
        var window = new Window { Width = 600, Height = 400, Content = viewport };
        object? pressedSource = null;
        Point pressedWorld = default;
        object? movedSource = null;
        canvas.PointerPressed += (_, e) => {
            pressedSource = e.Source;
            pressedWorld = e.GetPosition(canvas);
        };
        canvas.PointerMoved += (_, e) => movedSource = e.Source;
        try {
            window.Show();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            var center = new Point(100 + 25 * zoom, 100 + 25 * zoom);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            Assert.Same(target, pressedSource);
            Assert.Equal(x + 25, pressedWorld.X, 4);
            Assert.Equal(y + 25, pressedWorld.Y, 4);

            var blank = new Point(100 + 80 * zoom, 100 + 80 * zoom);
            window.MouseMove(blank);
            Assert.Same(canvas, movedSource);
            window.MouseDown(blank, MouseButton.Left);
            window.MouseUp(blank, MouseButton.Left);
            Assert.Same(canvas, pressedSource);
            Assert.Equal(x + 80, pressedWorld.X, 4);
            Assert.Equal(y + 80, pressedWorld.Y, 4);
        } finally {
            window.Close();
        }
    }
}
