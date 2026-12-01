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
        AppBuilder.Configure<GuiApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing=false }).SetupWithoutStarting();
        var shell = new Shell(preview:true);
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
            var rendered=new Shell(preview:true);
            try
            {
                rendered.Show(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); rendered.UpdateLayout();
                var snapshot=Path.Combine(AppContext.BaseDirectory,"visuals");Directory.CreateDirectory(snapshot);
                void Capture(string file) { rendered.UpdateLayout();using var frame=rendered.CaptureRenderedFrame();Assert.NotNull(frame);frame.Save(Path.Combine(snapshot,file),new Avalonia.Media.Imaging.PngBitmapEncoderOptions()); }
                Capture("linux-home.png");
                var rail=rendered.GetLogicalDescendants().OfType<Border>().Single(b=>b.Name=="NavigationRail");Assert.Equal(new CornerRadius(24),rail.CornerRadius);Assert.True(rail.ClipToBounds);
                rendered.ShowDrawer("Test panel",new TextBox());rendered.UpdateLayout();
                var drawer=rendered.GetLogicalDescendants().OfType<Border>().Single(b=>b.Name=="DrawerSurface");Assert.Equal(new CornerRadius(24,0,0,24),drawer.CornerRadius);Assert.True(drawer.ClipToBounds);Capture("linux-drawer.png");rendered.CloseDrawer();
                rendered.Services.Settings.Update(s=>s with { Ui=s.Ui with { Theme=Domain.Settings.AppTheme.Gray } });Avalonia.Threading.Dispatcher.UIThread.RunJobs();Capture("linux-home-gray.png");
                rendered.Services.Settings.Update(s=>s with { Ui=s.Ui with { Theme=Domain.Settings.AppTheme.Black } });Avalonia.Threading.Dispatcher.UIThread.RunJobs();Capture("linux-home-black.png");
                rendered.Navigate(rendered.Servers);Avalonia.Threading.Dispatcher.UIThread.RunJobs();Capture("linux-servers.png");
                rendered.ShowSubscriptions();
                for(var repeat=0;repeat<2;repeat++)
                {
                    var add=rendered.GetLogicalDescendants().OfType<Button>().Single(b=>b.Content is string text&&text=="Add subscription");add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));rendered.CloseDrawer();
                    Assert.NotNull(rendered.Subscriptions.Parent);
                }
                var confirm=rendered.ConfirmAsync("Confirm","Test confirmation","Confirm");rendered.CloseDrawer();Assert.False(await confirm);Assert.NotNull(rendered.Subscriptions.Parent);
                var dual=DualVpnDialog.EditAsync(rendered,rendered.Services.DualVpn,[]);rendered.CloseDrawer();Avalonia.Threading.Dispatcher.UIThread.RunJobs();Assert.True(dual.IsCompleted);Assert.False(await dual);Assert.NotNull(rendered.Subscriptions.Parent);rendered.CloseDrawer();
                var settings=rendered.GetLogicalDescendants().OfType<Border>().Single(b=>Avalonia.Automation.AutomationProperties.GetName(b)=="Settings");settings.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent=Avalonia.Input.InputElement.KeyDownEvent,Key=Avalonia.Input.Key.Enter });
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();Capture("linux-settings.png");
                var about=rendered.GetLogicalDescendants().OfType<Button>().Single(b=>b.Content is string text&&text=="About");about.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var updates=rendered.GetLogicalDescendants().OfType<Button>().Single(b=>b.Content is string text&&text=="View updates");updates.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Capture("linux-updates.png");rendered.CloseDrawer();
                rendered.Services.Settings.Update(s=>s with { Ui=s.Ui with { ReduceMotion=true } });_=rendered.ShowTourAsync();Capture("linux-tour.png");

            }
            finally { rendered.Lifetime.Cancel();await rendered.Services.DisposeAsync(); }
            var controller=new JackiVpn.Application.Agent.AgentController(new()
            {
                Settings=shell.Services.Settings,Orchestrator=shell.Services.Orchestrator,Profiles=shell.Services.Profiles,
                Health=shell.Services.Health.Snapshot,CountryOf=_=>null,Logger=Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance,
                Subscriptions=shell.Services.Subscriptions,SubscriptionService=shell.Services.SubscriptionService,ProfileService=shell.Services.ProfileService,
            });
            await shell.Services.Subscriptions.AddAsync(new Domain.Subscriptions.Subscription { Id="cli-sub",Name="CLI account",Host="example.invalid",MaskedUrl="https://example.invalid/…" },"https://example.invalid/private-secret-token",CancellationToken.None);
            var listed=await controller.HandleAsync(new(1,Domain.Agent.AgentMethods.ListSubscriptions),CancellationToken.None);
            Assert.True(listed.Ok);Assert.Contains("cli-sub",listed.Result.ToString());Assert.DoesNotContain("private-secret-token",listed.Result.ToString());
            var removed=await controller.HandleAsync(new(2,Domain.Agent.AgentMethods.RemoveSubscription,System.Text.Json.JsonSerializer.SerializeToElement(new { id="cli-sub" })),CancellationToken.None);
            Assert.True(removed.Ok);Assert.DoesNotContain(await shell.Services.Subscriptions.GetAllAsync(CancellationToken.None),x=>x.Id=="cli-sub");
            var missing=await controller.HandleAsync(new(3,Domain.Agent.AgentMethods.RemoveSubscription,System.Text.Json.JsonSerializer.SerializeToElement(new { id="missing" })),CancellationToken.None);Assert.False(missing.Ok);
            var invalidImport=await controller.HandleAsync(new(4,Domain.Agent.AgentMethods.ImportProfiles,System.Text.Json.JsonSerializer.SerializeToElement(new { text="<html><body>Not a config</body></html>" })),CancellationToken.None);Assert.False(invalidImport.Ok);
            var setup=new JackiVpn.Linux.SetupProgress(shell.Services.DataDir);Assert.True(setup.NeedsSetup);setup.Complete();Assert.False(new JackiVpn.Linux.SetupProgress(shell.Services.DataDir).NeedsSetup);

        }
        finally
        {
            shell.Lifetime.Cancel();
            await shell.Services.DisposeAsync();
            Environment.SetEnvironmentVariable("JACKIVPN_DATA_ROOT", previousRoot);
        }
    }
}
