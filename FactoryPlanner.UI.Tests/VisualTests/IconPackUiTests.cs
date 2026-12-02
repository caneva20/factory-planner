using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.IconPacks;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Serialization;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class IconPackUiTests {
    private static string WritePack(string directory, string name = "Test icons") {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "icon.svg"),
            """<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16"><rect width="16" height="16" fill="#ff6600"/></svg>""");
        var document = new IconPackDocument {
            SchemaVersion = 1,
            Id = "test-icons",
            Name = name,
            Icons = new Dictionary<string, string> { ["orange"] = "icon.svg" },
            Mappings = [
                new IconPackMapping {
                    Target = new IconPackTarget {
                        Source = "file:///test/index.json", Game = "sample-game", Version = "1.0", Variant = "standard"
                    },
                    Items = new Dictionary<string, string> { ["iron-ingot"] = "orange" },
                    Machines = new Dictionary<string, string> { ["smelter"] = "orange" },
                    Recipes = new Dictionary<string, string> { ["smelt-iron"] = "orange" }
                }
            ]
        };
        File.WriteAllText(Path.Combine(directory, "pack.json"), JsonSerialization.Serialize(document));
        var path = Path.Combine(directory, "index.json");
        File.WriteAllText(path, JsonSerialization.Serialize(new RepositoryIndexDocument {
            SchemaVersion = 1, Id = "test-icons-source", Name = name,
            IconPacks = [new IndexIconPackDocument { Url = "pack.json" }]
        }));
        return path;
    }

    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public async Task SourcesPageAddsRefreshesAndRemovesMountedPackRows(string theme) {
        var root = Path.Combine("/tmp/opencode", "icon-pack-ui-" + Guid.NewGuid());
        var settings = new SettingsService(Path.Combine(root, "settings"));
        var viewModel = new SettingsViewModel(new WorkspaceApplication(TestDefinitions.Source), settings) { SelectedPage = 2 };
        var application = Application.Current;
        Assert.NotNull(application);
        var previousTheme = application.RequestedThemeVariant;
        var window = new SettingsWindow(viewModel);
        try {
            application.RequestedThemeVariant = theme == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var path = WritePack(Path.Combine(root, "pack"));
            var field = Assert.IsType<ActionInputField>(window.FindControl<Control>("SourceLocation"));
            field.Text = path;
            await viewModel.Sources.AddCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal("Sources", window.GetVisualDescendants().OfType<TextBlock>()
                .Single(text => text.Classes.Contains("page-title") && text.IsEffectivelyVisible).Text);
            Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
            var rows = window.FindControl<ItemsControl>("SourceList");
            Assert.NotNull(rows);
            Assert.Equal(2, rows.Items.Count);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Test icons");
            Assert.Empty(viewModel.Sources.Error);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "0 definitions · 1 icon pack");
            rows.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Capture(window, $"icon-pack-sources-{theme}");

            viewModel.Sources.NewLocation = path;
            await viewModel.Sources.AddCommand.ExecuteAsync(null);
            Assert.NotEmpty(viewModel.Sources.Error);
            Assert.Equal(2, viewModel.Sources.Sources.Count);
            var added = viewModel.Sources.Sources.Single(source => source.CanRemove);

            WritePack(Path.Combine(root, "pack"), "Updated icons");
            await added.RefreshCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            added = viewModel.Sources.Sources.Single(source => source.CanRemove);
            Assert.Equal("Updated icons", added.Name);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Updated icons");

            await added.RemoveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(DefaultRepository.IndexLocation, Assert.Single(viewModel.Sources.Sources).Location);
            Assert.False(viewModel.Sources.Sources[0].CanRemove);
        } finally {
            window.Close();
            application.RequestedThemeVariant = previousTheme;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public async Task FactorySelectionUpdatesMountedNodesAndKeepsSharedOriginalIconsDistinct(string theme) {
        using var fixture = PlanEditorStateFixture.Open(1200, 800,
            theme == "Light" ? ThemeVariant.Light : ThemeVariant.Dark);
        var root = Path.Combine("/tmp/opencode", "icon-pack-render-" + Guid.NewGuid());
        try {
            fixture.Settings.ConnectionColorMode = ConnectionColorMode.Icon;
            var path = WritePack(root);
            var sidebar = fixture.View.GetVisualDescendants().OfType<WorkspaceSidebar>().Single();
            var sidebarModel = Assert.IsType<WorkspaceSidebarViewModel>(sidebar.DataContext);
            sidebarModel.ActiveActivity = WorkspaceSidebarActivity.WorkspaceSettings;
            var selection = Assert.IsType<FactoryIconPackViewModel>(sidebarModel.IconPacks);
            await fixture.Settings.Sources.AddAsync(path, _ => Task.FromResult(true));
            var source = Assert.Single(fixture.Settings.IconPacks.ListSources().Sources);
            fixture.Flush();
            var combo = Assert.IsType<ComboBox>(sidebar.FindControl<Control>("FactoryIconPackSelect"));
            Assert.True(combo.IsEffectivelyVisible);
            Assert.Equal("Definition icons", selection.SelectedOption?.Name);
            var state = fixture.Session.SelectedPlan?.State;
            var viewport = fixture.Editor.GetViewport();
            var beforeTint = EditorIconLibrary.Current.ResolveTint(EditorIconLibrary.ForEntity(IconEntityKind.Item, "iron-ingot", "iron"));

            combo.SelectedItem = selection.Options.Single(option => option.Source == source);
            fixture.Flush();

            Assert.Equal("3 / 15 icons", selection.Coverage);
            Assert.Equal(state, fixture.Session.SelectedPlan?.State);
            Assert.Equal(viewport, fixture.Editor.GetViewport());
            var ingot = EditorIconLibrary.Current.Resolve(EditorIconLibrary.ForEntity(IconEntityKind.Item, "iron-ingot", "iron"));
            var ore = EditorIconLibrary.Current.Resolve(EditorIconLibrary.ForEntity(IconEntityKind.Item, "iron-ore", "iron"));
            Assert.IsType<EditorIconContent.Picture>(ingot);
            Assert.IsType<EditorIconContent.Glyph>(ore);
            var node = fixture.View.GetVisualDescendants().OfType<NodeView>()
                .Single(view => view.Node is RecipeNode { RecipeId: "smelt-iron" });
            Assert.IsType<ImageBrush>(node.FindControl<PathIcon>("SlotIcon")?.Background);
            Assert.IsType<ImageBrush>(node.FindControl<PathIcon>("MachineIcon")?.Background);
            Capture(fixture.Window, $"factory-icon-pack-{theme}");
            combo.IsDropDownOpen = true;
            fixture.Flush();
            Assert.True(combo.IsDropDownOpen);
            Capture(fixture.Window, $"factory-icon-pack-dropdown-{theme}");
            combo.IsDropDownOpen = false;
            fixture.Flush();
            var ingotPort = node.Node.OutputPorts.OfType<NodePort>().Single();
            Assert.NotEqual(beforeTint, EditorIconLibrary.Current.ResolveTint(
                EditorIconLibrary.ForEntity(IconEntityKind.Item, ingotPort.ItemId, ingotPort.IconId)));
            var iconChoices = new PlanIconPickerViewModel(fixture.Session.Recipes, fixture.Session.Workspace.Game.GameId, PlanIcon.Default);
            Assert.IsType<EditorIconContent.Picture>(EditorIconLibrary.Current.Resolve(
                iconChoices.Choices.Single(choice => choice.Name == "Smelt iron").PresentationIconId));

            var manageRequested = false;
            fixture.View.ManageIconPacksRequested += () => manageRequested = true;
            selection.ManageCommand.Execute(null);
            Assert.True(manageRequested);
            combo.SelectedItem = selection.Options.Single(option => option.Source is null);
            fixture.Flush();
            Assert.Empty(selection.Coverage);
            Assert.IsType<EditorIconContent.Glyph>(EditorIconLibrary.Current.Resolve(
                EditorIconLibrary.ForEntity(IconEntityKind.Item, "iron-ingot", "iron")));
        } finally {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [AvaloniaFact]
    public async Task RefreshedSourceStaysPinnedUntilSelectedAndRemovalRevertsTheFactory() {
        using var fixture = PlanEditorStateFixture.Open(1200, 800, ThemeVariant.Dark);
        var root = Path.Combine("/tmp/opencode", "icon-pack-pinned-" + Guid.NewGuid());
        try {
            var library = fixture.Settings.IconPacks;
            var index = WritePack(root);
            await fixture.Settings.Sources.AddAsync(index, _ => Task.FromResult(true));
            var original = Assert.Single(library.ListSources().Sources);
            fixture.Flush();
            var sidebar = fixture.View.GetVisualDescendants().OfType<WorkspaceSidebar>().Single();
            var sidebarModel = Assert.IsType<WorkspaceSidebarViewModel>(sidebar.DataContext);
            var selection = Assert.IsType<FactoryIconPackViewModel>(sidebarModel.IconPacks);
            var combo = Assert.IsType<ComboBox>(sidebar.FindControl<Control>("FactoryIconPackSelect"));
            combo.SelectedItem = selection.Options.Single(option => option.Source == original);
            fixture.Flush();
            await fixture.Settings.Sources.RefreshAsync(WritePack(root, "Updated icons"));
            var updated = Assert.Single(library.ListSources().Sources);
            fixture.Flush();

            Assert.True(selection.SelectedOption?.IsPinned);
            Assert.Equal(original, selection.SelectedOption?.Source);
            combo.SelectedItem = selection.Options.Single(option => option.Source == updated);
            fixture.Flush();
            Assert.False(selection.SelectedOption?.IsPinned);
            Assert.Equal("Updated icons", selection.SelectedOption?.Name);

            await fixture.Settings.Sources.RemoveAsync(index);
            fixture.Flush();
            Assert.Equal("Definition icons", selection.SelectedOption?.Name);
            Assert.Single(selection.Options);
        } finally {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static void Capture(Window window, string name) {
        if (Environment.GetEnvironmentVariable("FP_UI_CAPTURE_DIRECTORY") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(Path.Combine(directory, name + ".png"), PngBitmapEncoderOptions.Default);
    }
}
