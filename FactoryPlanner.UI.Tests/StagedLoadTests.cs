using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class StagedLoadTests {
    private const int Chains = 30;

    [AvaloniaFact]
    public async Task StagedEditorStartsEmptyThenBuildsEveryNodeAndWire() {
        var directory = Path.Combine("/tmp/opencode", "staged-load-" + Guid.NewGuid());
        try {
            var game = TestDefinitions.Standard;
            var repository = new WorkspaceRepository(directory);
            repository.SaveTestManifest(new FactoryWorkspace(Guid.NewGuid(), "Staged", game), null, []);
            var session = WorkspaceSession.Open(repository);
            var planSession = session.CreateDraft("Staged");
            var smelt = session.Recipes.Choices.Single(choice => choice.RecipeId == "smelt");
            var press = session.Recipes.Choices.Single(choice => choice.RecipeId == "press");
            for (var i = 0; i < Chains; i++) {
                var source = session.Recipes.CreateNode(smelt, new Position(i * 900, 0));
                var target = session.Recipes.CreateNode(press, new Position(i * 900 + 450, 0));
                planSession.Plan.Nodes.AddRange([source, target]);
                planSession.Plan.Connections.Add(new NodeConnection(source, source.OutputPorts[0], target, target.InputPorts[0]));
            }

            var settings = new SettingsService(Path.Combine(directory, "settings"));
            var editor = new PlanEditor(planSession, session.Recipes, settings, stagedLoad: true);
            var window = new Window { Width = 1100, Height = 720, Content = editor };
            window.Show();
            try {
                Assert.True(editor.IsLoadingContent);
                Assert.Empty(editor.GetVisualDescendants().OfType<NodeView>());

                for (var i = 0; i < 500 && editor.IsLoadingContent; i++) {
                    await Task.Delay(5);
                    Dispatcher.UIThread.RunJobs();
                }

                Assert.False(editor.IsLoadingContent);
                window.UpdateLayout();
                Assert.Equal(Chains * 2, editor.GetVisualDescendants().OfType<NodeView>().Count());
                Assert.Equal(Chains, editor.GetVisualDescendants().OfType<ConnectionPathView>().Count());
            } finally {
                editor.Dispose();
                window.Close();
            }
        } finally {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
