using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;
using FactoryPlanner.UI.Tests.E2E;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class WorkspaceChromeStateTests {
    private static void AssertTitleBarControls(WindowTitleBar titleBar) {
        var buttons = titleBar.GetVisualDescendants().OfType<IconButton>().ToArray();
        Assert.Equal(4, buttons.Length);
        var captions = buttons.Where(button => button.Classes.Contains("window-caption")).ToArray();
        Assert.Equal(3, captions.Length);
        Assert.Equal(new[] { "Minimize", "Maximize", "Close" }, captions.Select(button => button.Label));
        Assert.Equal(2d, Assert.IsType<StackPanel>(captions[0].Parent).Spacing);
        foreach (var button in buttons) {
            Assert.Contains("window-action", button.Classes);
            Assert.Equal(new Thickness(1), button.BorderThickness);
            var presenter = button.GetVisualDescendants().OfType<ContentPresenter>()
                .Single(control => control.Name == "PART_ContentPresenter");
            Assert.Equal(28d, button.Width);
            Assert.Equal(30d, button.Height);
            Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color);
            Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(presenter.BorderBrush).Color);
        }
    }

    [AvaloniaTheory]
    [InlineData("Dark", 1100, 720)]
    [InlineData("Light", 1100, 720)]
    [InlineData("Dark", 720, 480)]
    [InlineData("Light", 720, 480)]
    public async Task MainWindowHostsWorkspaceChrome(string theme, int width, int height) {
        using var app = new AppHarness(width, height);
        app.Window.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        AppHarness.Settle();
        AssertTitleBarControls(app.Find<WindowTitleBar>("TitleBar"));
        var path = Path.Combine(app.FactoriesDirectory, "chrome-sample");
        var seed = PlanEditorTestGraph.CreateWorkspace(path);
        var firstPlanId = seed.SelectedPlan!.Plan.Id;
        PlanEditorTestGraph.AddBoundaryGraph(seed, PlanningMode.TargetDriven);
        seed.CreateDraft("Gear production");
        seed.CreateDraft("Assembly");
        seed.SaveAll();
        seed.SelectPlan(firstPlanId);
        app.PickedFolder = path;
        await app.Home.BeginOpenFactory();
        AppHarness.Settle();
        var workspace = app.Find<WorkspaceView>("WorkspaceScreen");
        var editor = workspace.GetVisualDescendants().OfType<PlanEditor>().Single();
        editor.FitToContent();
        AppHarness.Settle();
        Assert.True(app.Find<WindowTitleBar>("TitleBar").IsEffectivelyVisible);
        AssertTitleBarControls(app.Find<WindowTitleBar>("TitleBar"));
        Assert.Equal(3, workspace.GetVisualDescendants().OfType<PlanSidebarRow>().Count());
        foreach (var row in workspace.GetVisualDescendants().OfType<PlanSidebarRow>()) {
            var fallback = row.GetVisualDescendants().OfType<AppIcon>()
                .Single(icon => icon.Icon == AppIconName.Plan);
            Assert.True(fallback.IsEffectivelyVisible);
            Assert.True(fallback.Bounds.Width > 0);
            var iconButton = row.GetVisualDescendants().OfType<IconButton>()
                .Single(button => button.Label == "Change plan icon");
            var presenter = iconButton.GetVisualDescendants().OfType<ContentPresenter>()
                .Single(control => control.Name == "PART_ContentPresenter");
            Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color);
        }
        Capture(app.Window, $"main-window-{theme}-{width}");

        var menu = app.Find<WindowTitleBar>("TitleBar").GetVisualDescendants().OfType<Menu>().Single();
        var file = Assert.IsType<MenuItem>(menu.Items[0]);
        Click(app.Window, file);
        AppHarness.Settle();
        Assert.True(file.IsSubMenuOpen);
        var settingsMenu = file.Items.OfType<MenuItem>().Single(item => item.Name == "SettingsMenuItem");
        Assert.True(settingsMenu.IsEnabled);
        Assert.Equal("_Application settings...", settingsMenu.Header);
        Capture(app.Window, $"file-menu-{theme}-{width}");
        file.IsSubMenuOpen = false;
        AppHarness.Settle();

        var sidebar = workspace.GetVisualDescendants().OfType<WorkspaceSidebar>().Single();
        var model = Assert.IsType<WorkspaceSidebarViewModel>(sidebar.DataContext);
        var selectedPlanName = model.Plans.Single(plan => plan.IsSelected).DisplayName;
        var expandedWidth = editor.Bounds.Width;
        var collapse = sidebar.GetVisualDescendants().OfType<IconButton>()
            .Single(button => button.Label == "Collapse sidebar");
        var reopen = sidebar.FindControl<AppButton>("ReopenSidebarButton")!;
        var canvas = workspace.FindControl<Grid>("CanvasArea")!;
        var viewport = editor.GetVisualDescendants().OfType<GridCanvas>().Single();
        var session = app.Application.ActiveWorkspace!;
        viewport.SetViewport(-175, 63, 0.8);
        session.UpdateViewport(firstPlanId, -175, 63, 0.8);
        AppHarness.Settle();
        var pan = viewport.PanOffset;
        var zoom = viewport.Zoom;
        var world = new Point(325, 180);
        var worldCanvas = editor.FindControl<WorldCanvas>("NodeCanvas")!;
        var graphPosition = worldCanvas.TranslatePoint(world, app.Window)!.Value;
        Capture(app.Window, $"main-window-sidebar-expanded-{theme}-{width}");
        void AssertStableGraph() {
            var position = worldCanvas.TranslatePoint(world, app.Window)!.Value;
            Assert.Equal(graphPosition.X, position.X, 6);
            Assert.Equal(graphPosition.Y, position.Y, 6);
            Assert.Equal(zoom, viewport.Zoom);
            var saved = session.SelectedPlan!.Viewport;
            Assert.Equal(viewport.PanOffset.X, saved.PanX);
            Assert.Equal(viewport.PanOffset.Y, saved.PanY);
            Assert.Equal(viewport.Zoom, saved.Zoom);
        }
        foreach (var activity in new[] {
            WorkspaceSidebarActivity.Plans,
            WorkspaceSidebarActivity.Trash,
            WorkspaceSidebarActivity.WorkspaceSettings
        }) {
            if (model.ActiveActivity != activity) {
                var command = activity switch {
                    WorkspaceSidebarActivity.Plans => model.ShowPlansCommand,
                    WorkspaceSidebarActivity.Trash => model.ShowTrashCommand,
                    _ => model.ShowWorkspaceSettingsCommand
                };
                var navigation = sidebar.GetVisualDescendants().OfType<ToggleButton>()
                    .Single(button => Equals(button.Command, command));
                Click(app.Window, navigation);
                AppHarness.Settle();
            }
            collapse.Focus();
            Click(app.Window, collapse);
            AppHarness.Settle();
            Assert.False(model.IsActivityPanelVisible);
            Assert.Equal(activity, model.ActiveActivity);
            Assert.True(reopen.IsEffectivelyVisible);
            Assert.Same(reopen, Assert.Single(sidebar.GetVisualDescendants().OfType<AppButton>()
                .Where(button => button.IsEffectivelyVisible)));
            Assert.True(reopen.IsFocused);
            Assert.Equal(AppButtonVariant.Neutral, reopen.Variant);
            Assert.Equal(AppButtonSize.Compact, reopen.Size);
            Assert.Contains(reopen.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == model.PanelTitle);
            Assert.Equal(reopen.Bounds.Size, sidebar.Bounds.Size);
            Assert.Equal(expandedWidth + 236, editor.Bounds.Width);
            Assert.Equal(new Point(12, 12), reopen.TranslatePoint(default, canvas)!.Value);
            Assert.DoesNotContain(sidebar.GetVisualDescendants().OfType<NavigationRailItem>(),
                item => item.IsEffectivelyVisible);
            AssertStableGraph();
            Assert.Equal(pan.X + 236, viewport.PanOffset.X);
            Assert.Equal(selectedPlanName, model.Plans.Single(plan => plan.IsSelected).DisplayName);
            Capture(app.Window, $"main-window-collapsed-{activity}-{theme}-{width}");

            Click(app.Window, reopen);
            AppHarness.Settle();
            Assert.True(model.IsActivityPanelVisible);
            Assert.Equal(activity, model.ActiveActivity);
            Assert.True(collapse.IsFocused);
            Assert.False(reopen.IsEffectivelyVisible);
            Assert.Equal(236, sidebar.Bounds.Width);
            Assert.Equal(expandedWidth, editor.Bounds.Width);
            Assert.Equal(pan, viewport.PanOffset);
            AssertStableGraph();
            Assert.Equal(selectedPlanName, model.Plans.Single(plan => plan.IsSelected).DisplayName);
        }

        // Multiple commands before layout retain the first arranged graph anchor.
        foreach (var count in new[] { 2, 3, 1 }) {
            for (var toggle = 0; toggle < count; toggle++) {
                model.TogglePanelCommand.Execute(null);
            }
            AppHarness.Settle();
            AssertStableGraph();
            Assert.Equal(model.IsActivityPanelVisible ? expandedWidth : expandedWidth + 236, editor.Bounds.Width);
        }
        Assert.True(model.IsActivityPanelVisible);
        Assert.Equal(pan, viewport.PanOffset);

        // Ordinary window resizing must not invoke sidebar compensation.
        app.Window.Width += 80;
        AppHarness.Settle();
        Assert.Equal(pan, viewport.PanOffset);
        AssertStableGraph();
        app.Window.Width = width;
        AppHarness.Settle();

        var selected = session.SelectedPlan!;
        Assert.False(selected.IsDraft);
        selected.MarkDirty();
        AppHarness.Settle();
        Assert.True(selected.IsDirty);
        var restoredViewport = selected.Viewport;

        model.TogglePanelCommand.Execute(null);
        // Replace the editor before layout can apply the pending compensation.
        session.DiscardPlan(firstPlanId);
        AppHarness.Settle();

        Assert.Same(selected, session.SelectedPlan);
        Assert.False(selected.IsDirty);
        Assert.False(model.IsActivityPanelVisible);
        var replacement = workspace.GetVisualDescendants().OfType<PlanEditor>().Single();
        Assert.NotSame(editor, replacement);
        var replacementViewport = replacement.GetVisualDescendants().OfType<GridCanvas>().Single();
        Assert.Equal(new Point(restoredViewport.PanX, restoredViewport.PanY), replacementViewport.PanOffset);
        Assert.Equal(restoredViewport.Zoom, replacementViewport.Zoom);
        Assert.Equal(restoredViewport.PanX, selected.Viewport.PanX);
        Assert.Equal(restoredViewport.PanY, selected.Viewport.PanY);
        Assert.Equal(restoredViewport.Zoom, selected.Viewport.Zoom);

        app.InvokeMenuItem("SettingsMenuItem");
        var settingsWindow = Assert.IsType<SettingsWindow>(app.Dialog);
        Assert.Equal(ThemeVariant.Dark, settingsWindow.ActualThemeVariant);
        Capture(settingsWindow, $"application-settings-{theme}-{width}");
        settingsWindow.Close();
    }

    [AvaloniaTheory]
    [InlineData("Dark", 1100, 720)]
    [InlineData("Light", 1100, 720)]
    [InlineData("Dark", 720, 480)]
    [InlineData("Light", 720, 480)]
    public async Task WorkspaceRoutesAndPickerUseMountedControls(string theme, int width, int height) {
        using var fixture = PlanEditorStateFixture.Open(width, height,
            theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light);
        var sidebar = fixture.View.GetVisualDescendants().OfType<WorkspaceSidebar>().Single();
        var model = Assert.IsType<WorkspaceSidebarViewModel>(sidebar.DataContext);
        var strip = fixture.Editor.GetVisualDescendants().OfType<CanvasZoomStrip>().Single();
        Assert.Equal(Avalonia.Layout.VerticalAlignment.Bottom, strip.VerticalAlignment);
        var zoomLevel = strip.FindControl<AppButton>("ZoomLevelButton")!;
        Assert.Equal(AppButtonVariant.Neutral, zoomLevel.Variant);
        Assert.Equal(new CornerRadius(2), zoomLevel.CornerRadius);
        var zoomPresenter = zoomLevel.GetVisualDescendants().OfType<ContentPresenter>()
            .Single(control => control.Name == "PART_ContentPresenter");
        Assert.NotEqual(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(zoomPresenter.Background).Color);
        Assert.Equal(AppButtonVariant.Neutral, strip.FindControl<AppButton>("ZoomInButton")!.Variant);
        Capture(fixture.Window, $"workspace-{theme}-{width}");

        model.ShowWorkspaceSettingsCommand.Execute(null);
        fixture.Flush();
        Assert.True(model.IsWorkspaceSettingsActive);
        Assert.Contains(sidebar.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "Factory");
        Assert.Contains(sidebar.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "Current plan");
        var settingsHeaders = sidebar.GetVisualDescendants().OfType<SectionHeader>()
            .Where(header => header.IsEffectivelyVisible).ToArray();
        Assert.Equal(new[] { "Factory", "Current plan" }, settingsHeaders.Select(header => header.Title));
        Assert.Equal(new[] { AppIconName.Factory, AppIconName.PlanSettings }, settingsHeaders.Select(header => header.Icon));
        foreach (var header in settingsHeaders) {
            Assert.True(header.IsCompact);
            var heading = header.GetVisualDescendants().OfType<AppText>().Single();
            Assert.Equal(13d, heading.FontSize);
            Assert.Equal(FontWeight.SemiBold, heading.FontWeight);
            var icon = header.GetVisualDescendants().OfType<AppIcon>().Single();
            Assert.True(icon.IsEffectivelyVisible);
            Assert.Equal(header.Icon, icon.Icon);
            Assert.NotNull(icon.Data);
        }
        var summaries = sidebar.GetVisualDescendants().OfType<WorkspaceMetadataSummary>()
            .Where(summary => summary.IsEffectivelyVisible).ToArray();
        Assert.Equal(2, summaries.Length);
        foreach (var summary in summaries) {
            var fields = summary.GetVisualDescendants().OfType<MetadataField>().ToArray();
            Assert.Equal(new[] { "Name", "Game", "Version", "Variant" }, fields.Select(field => field.Label));
            foreach (var field in fields) {
                Assert.Equal(AppTextRole.Caption, field.LabelRole);
                var label = field.GetVisualDescendants().OfType<AppText>().Single(text => text.Text == field.Label);
                Assert.Equal(AppTextRole.Caption, label.Role);
                Assert.Equal(AppTextTone.Muted, label.Tone);
                Assert.Equal(FontWeight.Normal, label.FontWeight);
            }
            Assert.Equal(AppButtonVariant.Neutral,
                summary.GetVisualDescendants().OfType<AppButton>().Single().Variant);
        }
        Assert.Contains(sidebar.GetVisualDescendants().OfType<AppButton>(), button => button.IsEffectivelyVisible && Equals(button.Content, "Calculation settings..."));
        Capture(fixture.Window, $"workspace-settings-{theme}-{width}");
        var calculationSettings = sidebar.GetVisualDescendants().OfType<AppButton>()
            .Single(button => button.IsEffectivelyVisible && Equals(button.Content, "Calculation settings..."));
        Assert.Equal(AppButtonVariant.Neutral, calculationSettings.Variant);
        calculationSettings.BringIntoView();
        fixture.Flush();
        var position = calculationSettings.TranslatePoint(default, sidebar)!.Value;
        Assert.InRange(position.Y, 0, sidebar.Bounds.Height - calculationSettings.Bounds.Height);
        Capture(fixture.Window, $"workspace-settings-lower-{theme}-{width}");

        model.ShowPlansCommand.Execute(null);
        var selectedId = fixture.Session.SelectedPlanId;
        var pending = model.Plans.Single(plan => plan.IsSelected).ChangeIconCommand.ExecuteAsync(null);
        var dialog = Assert.IsType<PlanIconPickerDialog>(Assert.Single(fixture.Window.OwnedWindows));
        var picker = Assert.IsType<PlanIconPickerViewModel>(dialog.DataContext);
        dialog.UpdateLayout();
        Assert.Equal(Color.Parse(theme == "Dark" ? "#30383E" : "#FFFFFF"),
            Assert.IsAssignableFrom<ISolidColorBrush>(dialog.Background).Color);
        Assert.Equal(new CornerRadius(2), dialog.FindControl<TextBox>("SearchInput")!.CornerRadius);
        var confirmButton = dialog.FindControl<AppButton>("ConfirmButton")!;
        Assert.Equal(new CornerRadius(2), confirmButton.CornerRadius);
        Assert.Equal(FontWeight.SemiBold, confirmButton.FontWeight);
        Assert.Equal(Color.Parse(theme == "Dark" ? "#E2BC77" : "#9A6B23"),
            Assert.IsAssignableFrom<ISolidColorBrush>(confirmButton.Background).Color);
        var confirmPresenter = confirmButton.GetVisualDescendants().OfType<ContentPresenter>()
            .Single(control => control.Name == "PART_ContentPresenter");
        Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(confirmButton.Background).Color,
            Assert.IsAssignableFrom<ISolidColorBrush>(confirmPresenter.Background).Color);
        Capture(dialog, $"icon-picker-{theme}-{width}");
        var choice = picker.Choices.First(candidate => candidate.Icon is GameEntityPlanIcon);
        dialog.FindControl<TextBox>("SearchInput")!.Text = "no-such-icon-93";
        Assert.True(picker.HasNoResults);
        Assert.False(dialog.FindControl<AppButton>("ConfirmButton")!.IsEnabled);
        dialog.FindControl<TextBox>("SearchInput")!.Text = "";
        dialog.FindControl<ListBox>("IconChoices")!.SelectedItem = choice;
        Assert.True(dialog.FindControl<AppButton>("ConfirmButton")!.IsEnabled);
        dialog.FindControl<AppButton>("ConfirmButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await pending;
        fixture.Flush();
        Assert.Equal(selectedId, fixture.Session.SelectedPlanId);
        Assert.Equal(choice.Icon, fixture.Session.SelectedPlan!.Plan.Icon);
        Assert.Equal(choice.IconId, model.Plans.Single(plan => plan.IsSelected).IconId);

        var settingsPending = model.Plans.Single(plan => plan.IsSelected).SettingsCommand.ExecuteAsync(null);
        var settings = Assert.IsType<PlanSettingsDialog>(Assert.Single(fixture.Window.OwnedWindows));
        settings.UpdateLayout();
        Assert.Equal(Color.Parse(theme == "Dark" ? "#30383E" : "#FFFFFF"),
            Assert.IsAssignableFrom<ISolidColorBrush>(settings.Background).Color);
        var targetMode = settings.FindControl<RadioButton>("TargetModeInput")!;
        var capacityMode = settings.FindControl<RadioButton>("CapacityModeInput")!;
        Assert.True(targetMode.IsChecked);
        Assert.Equal(Color.Parse(theme == "Dark" ? "#504735" : "#F2E6CF"),
            Assert.IsAssignableFrom<ISolidColorBrush>(targetMode.Background).Color);
        Assert.Equal(new CornerRadius(2), targetMode.CornerRadius);
        var save = settings.FindControl<AppButton>("ConfirmButton")!;
        Assert.Equal(Color.Parse(theme == "Dark" ? "#E2BC77" : "#9A6B23"),
            Assert.IsAssignableFrom<ISolidColorBrush>(save.Background).Color);
        Assert.Equal(2, settings.GetVisualDescendants().OfType<FormField>().Count(field => field.IsEffectivelyVisible));
        Capture(settings, $"plan-settings-{theme}-{width}");
        settings.FindControl<RadioButton>("SurplusInput")!.IsChecked = true;
        Assert.Equal(PlanningObjective.MinimizeSurplus, settings.Model.SelectedObjective.Value);
        capacityMode.IsChecked = true;
        AppHarness.Settle();
        Assert.False(targetMode.IsChecked);
        Assert.False(settings.FindControl<FormField>("TargetObjectiveField")!.IsEffectivelyVisible);
        Assert.True(settings.FindControl<StackPanel>("CapacityObjectiveSection")!.IsEffectivelyVisible);
        Assert.Equal(PlanningObjective.MaximizeTargetOutput, settings.Model.SelectedObjective.Value);
        targetMode.IsChecked = true;
        AppHarness.Settle();
        Assert.True(settings.FindControl<FormField>("TargetObjectiveField")!.IsEffectivelyVisible);
        Assert.False(settings.FindControl<StackPanel>("CapacityObjectiveSection")!.IsEffectivelyVisible);
        Assert.True(settings.FindControl<RadioButton>("ExternalSupplyInput")!.IsChecked);
        Assert.Equal(PlanningObjective.MinimizeExternalSupply, settings.Model.SelectedObjective.Value);
        settings.FindControl<AppButton>("CancelButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await settingsPending;
        Assert.Equal(selectedId, fixture.Session.SelectedPlanId);

        var zoomBefore = fixture.Viewport.Zoom;
        fixture.Click(fixture.Center(strip.FindControl<AppButton>("ZoomInButton")!));
        Assert.True(fixture.Viewport.Zoom > zoomBefore);
        fixture.Click(fixture.Center(strip.FindControl<AppButton>("ZoomLevelButton")!));
        Assert.Equal(1, fixture.Viewport.Zoom);
        var grid = strip.FindControl<AppButton>("GridButton")!;
        fixture.Click(fixture.Center(grid));
        var options = Assert.IsType<Flyout>(grid.Flyout);
        Assert.True(options.IsOpen);
        var gridToggle = strip.FindControl<ToggleSwitch>("GridToggle")!;
        var coordinatesToggle = strip.FindControl<ToggleSwitch>("CoordinatesToggle")!;
        Assert.True(gridToggle.IsChecked);
        gridToggle.IsChecked = false;
        Assert.False(fixture.Viewport.IsGridVisible);
        Assert.False(gridToggle.IsChecked);
        Capture(fixture.Window, $"zoom-grid-off-{theme}-{width}");
        gridToggle.IsChecked = true;
        Assert.True(fixture.Viewport.IsGridVisible);
        Assert.True(gridToggle.IsChecked);
        var readout = fixture.Editor.FindControl<CanvasReadout>("Readout")!;
        coordinatesToggle.IsChecked = false;
        Assert.False(readout.FindControl<Control>("PositionItem")!.IsVisible);
        Assert.False(readout.FindControl<TextBlock>("CellText")!.IsVisible);
        coordinatesToggle.IsChecked = true;
        Assert.True(readout.FindControl<Control>("PositionItem")!.IsVisible);
        Assert.True(readout.FindControl<TextBlock>("CellText")!.IsVisible);
        options.Hide();

        var row = fixture.View.GetVisualDescendants().OfType<PlanSidebarRow>()
            .Single(control => Assert.IsType<PlanSidebarItemViewModel>(control.DataContext).IsSelected);
        var rowButton = row.GetVisualDescendants().OfType<ToggleButton>().Single();
        var contextMenu = rowButton.ContextMenu!;
        contextMenu.Open(rowButton);
        fixture.Flush();
        Assert.True(contextMenu.IsOpen);
        Assert.Equal(5, contextMenu.Items.Count);
        Assert.Equal(fixture.Window.ActualThemeVariant, contextMenu.ActualThemeVariant);
        Capture(fixture.Window, $"plan-context-menu-{theme}-{width}");
        contextMenu.Close();
    }

    private static void Capture(Window window, string name) {
        if (Environment.GetEnvironmentVariable("FP_UI_CAPTURE_DIRECTORY") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(Path.Combine(directory, name + ".png"), PngBitmapEncoderOptions.Default);
    }

    private static void Click(Window window, Control control) {
        var position = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window);
        Assert.NotNull(position);
        window.MouseMove(position.Value);
        window.MouseDown(position.Value, MouseButton.Left);
        window.MouseUp(position.Value, MouseButton.Left);
    }
}
