using FactoryPlanner.Tests.Support;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.E2E;

/// <summary>
/// Hosts the real <see cref="MainWindow"/> with isolated settings and factory storage
/// so end-to-end tests never touch user data.
/// </summary>
public sealed class AppHarness : IDisposable {
    private readonly string _rootPath = Path.Combine(Path.GetTempPath(), "factory-planner-e2e", Guid.NewGuid().ToString("N"));

    public AppHarness(double width = 1100, double height = 720) {
        SettingsDirectory = Path.Combine(_rootPath, "settings");
        FactoriesDirectory = Path.Combine(_rootPath, "factories");
        Directory.CreateDirectory(SettingsDirectory);
        Directory.CreateDirectory(FactoriesDirectory);

        Settings = new SettingsService(SettingsDirectory);
        Application = new WorkspaceApplication(TestDefinitions.Source);
        _ = new AppearanceService(Settings);
        Window = new MainWindow(Application, Settings) {
            Width = width,
            Height = height
        };
        Home = Window.FindControl<HomeView>("HomeScreen")
               ?? throw new InvalidOperationException("The main window has no HomeScreen.");
        Home.FolderPicker = title => {
            RequestedFolderTitles.Add(title);

            return Task.FromResult(PickedFolder);
        };
        Window.Show();
        Settle();
    }

    public HomeView Home { get; }

    /// <summary>The folder returned by the next folder picker, or null to cancel it.</summary>
    public string? PickedFolder { get; set; }

    public List<string> RequestedFolderTitles { get; } = [];

    public string SettingsDirectory { get; }

    public string FactoriesDirectory { get; }

    public SettingsService Settings { get; }

    public WorkspaceApplication Application { get; }

    public MainWindow Window { get; }

    public Window Dialog => Window.OwnedWindows.SingleOrDefault()
                            ?? throw new InvalidOperationException("No dialog is open.");

    public T Find<T>(string name, TopLevel? root = null) where T : Control {
        return (root ?? Window).GetVisualDescendants()
                   .OfType<T>()
                   .FirstOrDefault(control => control.Name == name && control.IsEffectivelyVisible)
               ?? throw new InvalidOperationException($"No visible {typeof(T).Name} named '{name}' in the searched window.");
    }

    /// <summary>Finds a visible control by the text of a label it contains, as a user would.</summary>
    public T FindByText<T>(string text, TopLevel? root = null) where T : Control {
        return (root ?? Window).GetVisualDescendants()
                   .OfType<T>()
                   .FirstOrDefault(control => control.IsEffectivelyVisible
                                              && control.GetVisualDescendants()
                                                  .OfType<TextBlock>()
                                                  .Any(label => label.Text == text))
               ?? throw new InvalidOperationException($"No visible {typeof(T).Name} labelled '{text}'.");
    }

    public TextBox FindTextBox(string placeholder, TopLevel? root = null) {
        return (root ?? Window).GetVisualDescendants()
                   .OfType<TextBox>()
                   .FirstOrDefault(box => box.IsEffectivelyVisible && box.PlaceholderText == placeholder)
               ?? throw new InvalidOperationException($"No visible text box with placeholder '{placeholder}'.");
    }

    /// <summary>Activates a menu item by name or header without opening the menu popup.</summary>
    public void InvokeMenuItem(string name) {
        var item = Window.GetLogicalDescendants()
                       .OfType<MenuItem>()
                       .FirstOrDefault(menuItem => menuItem.Name == name || menuItem.Header as string == name)
                   ?? throw new InvalidOperationException($"No menu item named '{name}'.");

        Assert.True(item.IsEnabled, $"Menu item '{name}' is disabled.");

        // Pointer activation toggles before raising Click; raising Click alone does not.
        item.IsChecked = item.ToggleType switch {
            MenuItemToggleType.CheckBox => !item.IsChecked,
            MenuItemToggleType.Radio => true,
            _ => item.IsChecked
        };
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Settle();
    }

    public void Click(Control control) {
        var root = TopLevel.GetTopLevel(control)
                   ?? throw new InvalidOperationException($"'{control.Name}' is not attached to a window.");
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), root)
                     ?? throw new InvalidOperationException($"'{control.Name}' is not attached to a window.");

        root.MouseMove(center);
        root.MouseDown(center, MouseButton.Left);
        root.MouseUp(center, MouseButton.Left);
        Settle();
    }

    public void DoubleClick(Point windowPoint) {
        Window.MouseMove(windowPoint);

        for (var click = 0; click < 2; click++) {
            Window.MouseDown(windowPoint, MouseButton.Left);
            Window.MouseUp(windowPoint, MouseButton.Left);
        }

        Settle();
    }

    public void DoubleClick(Control control) {
        var root = TopLevel.GetTopLevel(control)
                   ?? throw new InvalidOperationException($"'{control.Name}' is not attached to a window.");
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), root)
                     ?? throw new InvalidOperationException($"'{control.Name}' is not attached to a window.");
        root.MouseMove(center);
        for (var click = 0; click < 2; click++) {
            root.MouseDown(center, MouseButton.Left);
            // Confirmation can close the dialog on the second press.
            (root.IsVisible ? root : Window).MouseUp(center, MouseButton.Left);
        }
        Settle();
    }

    public void Drag(Point from, Point to, RawInputModifiers modifiers = RawInputModifiers.None) {
        Window.MouseMove(from, modifiers);
        Window.MouseDown(from, MouseButton.Left, modifiers);

        // Intermediate moves mimic a real drag so gesture thresholds are crossed.
        for (var step = 1; step <= 4; step++) {
            Window.MouseMove(from + (to - from) * (step / 4d), modifiers);
        }

        Window.MouseUp(to, MouseButton.Left, modifiers);
        Settle();
    }

    public void Type(string text) {
        Window.KeyTextInput(text);
        Settle();
    }

    public void Press(Key key, RawInputModifiers modifiers = RawInputModifiers.None) {
        Window.KeyPressQwerty(ToPhysicalKey(key), modifiers);
        Window.KeyReleaseQwerty(ToPhysicalKey(key), modifiers);
        Settle();
    }

    /// <summary>Creates a plan in the open workspace through the New Plan dialog.</summary>
    public void CreatePlan(string name) {
        Press(Key.N, RawInputModifiers.Control);
        Type(name);
        Click(FindByText<AppButton>("Create", Dialog));
    }

    /// <summary>Creates a factory in <see cref="FactoriesDirectory"/> through the New Factory dialog and opens its workspace.</summary>
    public void CreateFactory(string name) {
        Click(FindByText<AppButton>("New factory…"));
        var dialog = Dialog;

        PickedFolder = FactoriesDirectory;
        Click(FindByText<AppButton>("Change…", dialog));

        Click(FindTextBox("My New Factory", dialog));
        Type(name);

        // Choosing a game or version repopulates the dependent lists, so repeat until stable.
        for (var pass = 0; pass < 3; pass++) {
            foreach (var choice in dialog.GetVisualDescendants().OfType<ComboBox>()) {
                if (choice.IsEffectivelyEnabled && choice.SelectedItem == null) {
                    choice.SelectedIndex = 0;
                    Settle();
                }
            }
        }

        Click(FindByText<AppButton>("Create", dialog));
    }

    public static void Settle() => Dispatcher.UIThread.RunJobs();

    public void Dispose() {
        Window.Close();
        Settle();

        if (Directory.Exists(_rootPath)) {
            Directory.Delete(_rootPath, true);
        }
    }

    private static PhysicalKey ToPhysicalKey(Key key) => key switch {
        Key.Enter => PhysicalKey.Enter,
        Key.Up => PhysicalKey.ArrowUp,
        Key.Down => PhysicalKey.ArrowDown,
        Key.Left => PhysicalKey.ArrowLeft,
        Key.Right => PhysicalKey.ArrowRight,
        _ => Enum.TryParse<PhysicalKey>(key.ToString(), out var physical)
            ? physical
            : throw new ArgumentException($"{key} has no physical key mapping.", nameof(key))
    };
}
