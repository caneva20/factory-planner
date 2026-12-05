using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Definitions;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class NewFactoryDialogTests : IDisposable {
    private readonly string _parentPath = Path.Combine(
        Path.GetTempPath(),
        $"factory-planner-new-factory-tests-{Guid.NewGuid():N}"
    );

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShowsNameGameAndLocationAndCancelsWithoutAnOutcome(bool light) {
        var owner = new Window();
        owner.Show();
        try {
            var dialog = new NewFactoryDialog(CreateViewModel(TestDefinitions.Offerings)) {
                RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark
            };
            var pending = dialog.ShowDialog<CreateFactoryOutcome?>(owner);
            Dispatcher.UIThread.RunJobs();
            var name = dialog.FindControl<TextBox>("NameInput")!;

            Assert.Equal("New Factory", dialog.Title);
            Assert.True(name.IsFocused);
            Assert.Equal(3, dialog.GetVisualDescendants().OfType<ComboBox>().Count());
            Assert.False(dialog.FindControl<InlineNotice>("RepositoryNotice")!.IsVisible);
            Assert.False(dialog.FindControl<InlineNotice>("CreateErrorNotice")!.IsVisible);

            name.Text = "Main Base";
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(Path.Combine(_parentPath, "Main Base"), dialog.FindControl<AppText>("LocationText")!.Text);

            dialog.FindControl<AppButton>("CancelButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Null(await pending);
        } finally {
            owner.Close();
        }
    }

    [AvaloniaFact]
    public void ShowsFieldErrors() {
        var occupied = Path.Combine(_parentPath, "Main");
        Directory.CreateDirectory(occupied);
        File.WriteAllText(Path.Combine(occupied, "notes.txt"), "content");
        var owner = new Window();
        owner.Show();
        try {
            var model = CreateViewModel([TestDefinitions.Offerings[0]]);
            var dialog = new NewFactoryDialog(model);
            _ = dialog.ShowDialog<CreateFactoryOutcome?>(owner);
            Dispatcher.UIThread.RunJobs();

            Assert.Same(model.CreateCommand, dialog.FindControl<AppButton>("CreateButton")!.Command);
            model.CreateCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("Enter a factory name.", dialog.FindControl<FormField>("NameField")!.ValidationMessage);

            model.FactoryName = "Main";
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("", dialog.FindControl<FormField>("NameField")!.ValidationMessage);
            Assert.Equal(
                "This folder already exists and is not empty.",
                dialog.FindControl<FormField>("LocationField")!.ValidationMessage
            );
            Assert.True(dialog.IsVisible);
        } finally {
            owner.Close();
        }
    }

    private CreateFactoryViewModel CreateViewModel(IReadOnlyList<GameOffering> offerings) {
        var application = new WorkspaceApplication(TestDefinitions.Source);

        return new CreateFactoryViewModel(
            offerings,
            _parentPath,
            null,
            null,
            string.Empty,
            request => application.CreateFactoryAsync(request.Path, request.Name, request.Offering),
            _ => Task.FromResult<string?>(null),
            application.IsFactoryLocationAvailable
        );
    }

    public void Dispose() {
        if (Directory.Exists(_parentPath)) {
            Directory.Delete(_parentPath, true);
        }
    }
}
