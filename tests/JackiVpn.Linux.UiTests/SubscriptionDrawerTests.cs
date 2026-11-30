using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using JackiVpn.Linux.Ui;
using Xunit;

namespace JackiVpn.Linux.UiTests;

public sealed class SubscriptionDrawerTests
{
    [Fact]
    public async Task Subscription_forms_can_reopen_after_deletion_and_page_rebuild()
    {
        var previousRoot = Environment.GetEnvironmentVariable("JACKIVPN_DATA_ROOT");
        Environment.SetEnvironmentVariable("JACKIVPN_DATA_ROOT", Path.Combine(Path.GetTempPath(), "ibox-ui-test-" + Guid.NewGuid().ToString("N")));
        AppBuilder.Configure<GuiApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();
        var shell = new Shell();
        try
        {
            var form = new StackPanel { Children = { new TextBox { Text = "subscription input" } } };
            for (var i = 0; i < 20; i++)
            {
                shell.ShowDrawer("Add subscription", form); shell.CloseDrawer();
                Assert.Null(form.Parent);
            }
            shell.Subscriptions.Show();
            await shell.Services.Subscriptions.AddAsync(new Domain.Subscriptions.Subscription { Id = "remove-me", Name = "Test subscription", Host = "example.invalid", MaskedUrl = "https://example.invalid/sub/…" }, "https://example.invalid/sub/test", CancellationToken.None);
            await shell.Services.SubscriptionService.DeleteAsync("remove-me", CancellationToken.None);
            shell.Subscriptions.Reset();
            shell.Subscriptions.Show();
            shell.ShowDrawer("Add subscription", form); shell.CloseDrawer();
            Assert.Null(form.Parent);

            var root = new Grid(); shell.Content = root;
            _ = shell.ShowTourAsync();
            Assert.Single(root.Children);
            Button Find(string label) => root.GetLogicalDescendants().OfType<Button>().Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == label);
            void Click(string label) => Find(label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Click("Continue without Telegram");
            Assert.NotNull(Find("Add and continue"));
            Click("Add and continue");
            Assert.Contains(root.GetLogicalDescendants().OfType<TextBlock>(), text => text.Text == "Paste a link first.");
            root.Measure(new Size(1024, 700)); root.Arrange(new Rect(0, 0, 1024, 700));
            Assert.All(root.GetLogicalDescendants().OfType<TextBox>(), box => Assert.True(box.Bounds.Width <= 880));
            var tiles = root.GetLogicalDescendants().OfType<Avalonia.Controls.Primitives.UniformGrid>().Single();
            Assert.Equal(3, tiles.Columns);
            Assert.DoesNotContain(root.GetLogicalDescendants(), control => control is ScrollViewer);
            Assert.All(tiles.Children.OfType<Button>(), tile => Assert.Equal(tile.Width, tile.Height));
            Click("Back");
            Assert.NotNull(Find("Sign in with Telegram"));
            Assert.False(shell.Services.Settings.Current.Ui.TourSeen);
        }
        finally
        {
            shell.Lifetime.Cancel();
            await shell.Services.DisposeAsync();
            Environment.SetEnvironmentVariable("JACKIVPN_DATA_ROOT", previousRoot);
        }
    }
}
