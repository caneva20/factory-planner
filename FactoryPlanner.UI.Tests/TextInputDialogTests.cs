using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class TextInputDialogTests {
    [AvaloniaTheory]
    [InlineData("Plan", false)]
    [InlineData("Plan", true)]
    [InlineData("Factory", false)]
    [InlineData("Factory", true)]
    public async Task RenameSelectsCurrentNameAndIgnoresUnchangedTrimmedText(string subject, bool light) {
        var owner = new Window();
        owner.Show();
        try {
            var dialog = new TextInputDialog($"Rename {subject}", $"{subject} name", "Rename", "Main") {
                RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark
            };
            var pending = dialog.ShowDialog<string?>(owner);
            var input = dialog.FindControl<TextBox>("ValueInput")!;
            var confirm = dialog.FindControl<AppButton>("ConfirmButton")!;
            var hint = dialog.FindControl<AppText>("UnchangedHint")!;

            Assert.Equal($"Rename {subject}", dialog.Title);
            Assert.Equal($"{subject} name", dialog.FindControl<FormField>("NameField")!.Label);
            Assert.True(input.IsFocused);
            Assert.Equal("Main", input.SelectedText);
            Assert.False(confirm.IsEnabled);
            Assert.True(hint.IsVisible);

            SetText(input, "  Main  ");
            Assert.False(confirm.IsEnabled);
            confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(pending.IsCompleted);

            SetText(input, "  main / East  works!  ");
            Assert.True(confirm.IsEnabled);
            Assert.False(hint.IsVisible);
            confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("main / East  works!", await pending);
        } finally {
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task BlankNameValidatesOnBlurAndSubmitAndClearsWhenCorrected() {
        var owner = new Window();
        owner.Show();
        try {
            var dialog = new TextInputDialog("Rename Plan", "Plan name", "Rename", "Main");
            var pending = dialog.ShowDialog<string?>(owner);
            var input = dialog.FindControl<TextBox>("ValueInput")!;
            var field = dialog.FindControl<FormField>("NameField")!;
            var confirm = dialog.FindControl<AppButton>("ConfirmButton")!;

            SetText(input, "   ");
            Assert.True(confirm.IsEnabled);
            Assert.Equal("", field.ValidationMessage);
            dialog.FindControl<AppButton>("CancelButton")!.Focus();
            Assert.Equal("Enter a name.", field.ValidationMessage);
            Assert.Contains("invalid", input.Classes);

            confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(pending.IsCompleted);
            Assert.True(input.IsFocused);
            SetText(input, "MAIN");
            Assert.Equal("", field.ValidationMessage);
            Assert.DoesNotContain("invalid", input.Classes);
            Assert.True(confirm.IsEnabled);
            confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("MAIN", await pending);
        } finally {
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task CancellationReturnsNoRename() {
        var owner = new Window();
        owner.Show();
        try {
            var dialog = new TextInputDialog("Rename Factory", "Factory name", "Rename", "Main");
            var pending = dialog.ShowDialog<string?>(owner);
            SetText(dialog.FindControl<TextBox>("ValueInput")!, "Replacement");
            dialog.FindControl<AppButton>("CancelButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Null(await pending);
        } finally {
            owner.Close();
        }
    }

    private static void SetText(TextBox input, string text) {
        input.Text = text;
        Dispatcher.UIThread.RunJobs();
    }
}
