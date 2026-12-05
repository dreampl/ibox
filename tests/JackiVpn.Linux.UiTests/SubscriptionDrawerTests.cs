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
            void WaitFor(Func<bool> ready)
            {
                var timeout = DateTime.UtcNow.AddSeconds(15);
                while (!ready() && DateTime.UtcNow < timeout) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
                Assert.True(ready());
            }
            T Pump<T>(Task<T> task) { WaitFor(() => task.IsCompleted); return task.GetAwaiter().GetResult(); }
            await using var groupServer = new GroupSubscriptionFixture();
            var alpha = Pump(shell.Services.SubscriptionService.AddAsync(groupServer.Url("alpha"), "Same name", null, CancellationToken.None));
            var beta = Pump(shell.Services.SubscriptionService.AddAsync(groupServer.Url("beta"), "Same name", null, CancellationToken.None));
            Assert.Null(alpha.LastError); Assert.Null(beta.LastError);
            var requestedProfiles = new System.Collections.Concurrent.ConcurrentBag<string>();
            var probeDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var groupPage = new ServersPage(shell, (profiles, ct) =>
            {
                foreach (var profile in profiles) { requestedProfiles.Add(profile.Id); }
                return probeDone.Task.WaitAsync(ct);
            });
            groupPage.Show();
            var loadGroups = groupPage.LoadAsync(); WaitFor(() => loadGroups.IsCompleted); await loadGroups;
            var groupUpdates = groupPage.GetLogicalDescendants().OfType<Button>().Where(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Update group Same name").ToList();
            Assert.Equal(2, groupUpdates.Count);
            var alphaBefore = groupServer.Requests["alpha"]; var betaBefore = groupServer.Requests["beta"];
            groupUpdates.Single(b => b.Tag is string id && id == alpha.Id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            WaitFor(() => groupServer.Requests["alpha"] > alphaBefore);
            WaitFor(() => groupPage.GetLogicalDescendants().OfType<Button>().Count(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Update group Same name" && b.IsEnabled) == 2);
            Assert.Equal(betaBefore, groupServer.Requests["beta"]);
            var pings = groupPage.GetLogicalDescendants().OfType<Button>().Where(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Ping group Same name").ToList();
            Assert.Equal(2, pings.Count);
            pings.Single(b => b.Tag is string id && id == alpha.Id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var alphaProfile = (await shell.Services.Profiles.GetBySubscriptionAsync(alpha.Id, CancellationToken.None)).Single();
            WaitFor(() => !requestedProfiles.IsEmpty);
            Assert.Equal(new[] { alphaProfile.Id }, requestedProfiles.ToArray());
            Assert.All(groupPage.GetLogicalDescendants().OfType<Button>().Where(b => (Avalonia.Automation.AutomationProperties.GetName(b) ?? "").StartsWith("Ping group", StringComparison.Ordinal)), b => Assert.False(b.IsEnabled));
            probeDone.SetResult();
            WaitFor(() => groupPage.GetLogicalDescendants().OfType<Button>().Any(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Ping group Same name" && b.IsEnabled));
            groupPage.Reset();
            var rendered=new Shell(preview:true);
            try
            {
                rendered.Show(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); rendered.UpdateLayout();
                var longName = "🇳🇱 NL · Relay VIP · JACKI INTERNATIONAL " + new string('W', 160) + " کانفیگ با نام بسیار طولانی";
                var stressProfile = alphaProfile with { Name = longName, User = alphaProfile.User with { CustomName = longName, IsFavorite = true } };
                foreach (var width in new[] { 340, 400, 480, 640 })
                {
                    var compactRow = rendered.Servers.ServerRow(stressProfile, nex: true, isDefault: true, active: true, official: true);
                    compactRow.Measure(new Size(width, double.PositiveInfinity));
                    compactRow.Arrange(new Rect(0, 0, width, compactRow.DesiredSize.Height));
                    Assert.True(compactRow.Bounds.Height <= 60);
                    foreach (var part in compactRow.GetLogicalDescendants().OfType<Control>().Where(c => c.Name is "ServerLatency" or "ServerConnect" or "ServerName" or "ServerDetails"))
                    {
                        var point = part.TranslatePoint(default, compactRow); Assert.NotNull(point);
                        Assert.True(point.Value.X >= 0 && point.Value.X + part.Bounds.Width <= width + 0.5, part.Name);
                    }
                    var fullName = compactRow.GetLogicalDescendants().OfType<TextBlock>().Single(c => c.Name == "ServerName");
                    Assert.Equal(longName, ToolTip.GetTip(fullName));
                }
                await rendered.Services.ProfileService.RenameAsync(alphaProfile.Id, longName, CancellationToken.None);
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
                var advancedSetup=rendered.GetLogicalDescendants().OfType<Button>().Single(b=>b.Content is string t&&t.StartsWith("Advanced setup",StringComparison.Ordinal));advancedSetup.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Contains(rendered.GetLogicalDescendants().OfType<TextBlock>(),t=>t.Text=="Appearance");Assert.Contains(rendered.GetLogicalDescendants().OfType<TextBlock>(),t=>t.Text=="Language");
                var lightChoice=rendered.GetLogicalDescendants().OfType<Button>().Single(b=>Avalonia.Automation.AutomationProperties.GetName(b)=="Light");lightChoice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal(Domain.Settings.AppTheme.Light,rendered.Services.Settings.Current.Ui.Theme);
                Assert.Contains(rendered.GetLogicalDescendants().OfType<Button>(),b=>Avalonia.Automation.AutomationProperties.GetName(b)=="Light"&&b.BorderThickness==new Thickness(2));Capture("linux-advanced-setup.png");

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
