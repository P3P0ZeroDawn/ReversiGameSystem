using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Chat;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Matches;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[TestCategory("Integration")]
[DoNotParallelize]
public sealed partial class MatchScreenTests
{
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 850;
    private const int OffscreenPosition = -20000;
    private static readonly TimeSpan ScreenUpdateTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ScreenPollInterval = TimeSpan.FromMilliseconds(20);

    [TestMethod]
    public void ExistingGamePage_RealMatch_RendersPlayersBoardAndChat()
    {
        WpfTestApplication.Current.VerifyScreen(RunScreen);
    }

    private static void RunScreen()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        using InMemoryClientWcfHost host = new InMemoryClientWcfHost();
        SessionClient sessions = new SessionClient(NullLogger<SessionClient>.Instance,
            () => new Proxy.SessionServiceClient(
                InMemoryClientWcfHost.CreateBinding(), host.SessionEndpoint));
        AuthenticatedAccountSession alpha = Authenticate(sessions, "ReviewAlpha", "000001");
        AuthenticatedAccountSession beta = Authenticate(sessions, "ReviewBeta", "000002");
        ClientRuntime.CurrentSession.StartAuthenticated(alpha);
        using MatchLobbyClient firstLobby = new MatchLobbyClient(alpha.SessionToken,
            host.MatchLobbyEndpoint.Uri.AbsoluteUri, NullLogger<MatchLobbyClient>.Instance);
        using GameplayClient first = new GameplayClient(alpha.SessionToken,
            host.GameplayMatchEndpoint.Uri.AbsoluteUri, NullLogger<GameplayClient>.Instance);
        using MatchChatClient firstChat = new MatchChatClient(alpha.SessionToken,
            host.MatchChatEndpoint.Uri.AbsoluteUri, NullLogger<MatchChatClient>.Instance);
        using MatchLobbyClient secondLobby = new MatchLobbyClient(beta.SessionToken,
            host.MatchLobbyEndpoint.Uri.AbsoluteUri, NullLogger<MatchLobbyClient>.Instance);
        using GameplayClient second = new GameplayClient(beta.SessionToken,
            host.GameplayMatchEndpoint.Uri.AbsoluteUri, NullLogger<GameplayClient>.Instance);
        using MatchChatClient secondChat = new MatchChatClient(beta.SessionToken,
            host.MatchChatEndpoint.Uri.AbsoluteUri, NullLogger<MatchChatClient>.Instance);
        Window window = new Window
        {
            Width = ScreenWidth,
            Height = ScreenHeight,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = OffscreenPosition,
            Top = OffscreenPosition
        };
        try
        {
            MatchStatus creation = firstLobby.CreateMatch(40).GetAwaiter().GetResult();
            Assert.AreEqual(MatchStatus.Success, creation);
            LobbySnapshot waiting = firstLobby.ReadCurrentLobby();
            secondLobby.JoinMatch(waiting.MatchCode).GetAwaiter().GetResult();
            second.LoadMatchState(waiting.MatchId).GetAwaiter().GetResult();
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            GamePage page = new GamePage(first, firstChat, waiting.MatchId, null);
            window.Content = new Frame
            {
                Content = page,
                NavigationUIVisibility =
                System.Windows.Navigation.NavigationUIVisibility.Hidden
            };
            window.Show();
            Button send = Control<Button>(page, "sendMessageButton");
            ListBox messages = Control<ListBox>(page, "chatMessagesListBox");
            PumpUntil(() => send.IsEnabled);
            Assert.AreEqual("ReviewAlpha", Control<TextBlock>(page, "creatorNameTextBlock").Text);
            Assert.AreEqual("ReviewBeta", Control<TextBlock>(page, "opponentNameTextBlock").Text);
            PumpUntil(() => Control<TextBlock>(page, "creatorConnectionTextBlock").Text
                == LocalizationManager.Instance["Game_PresenceConnected"]
                && Control<TextBlock>(page, "opponentConnectionTextBlock").Text
                == LocalizationManager.Instance["Game_PresenceConnected"]);
            ReversiBoardControl board = Control<ReversiBoardControl>(page, "gameBoardControl");
            Assert.AreEqual(4, Control<Grid>(board, "piecesGrid").Children.Count);
            foreach (Grid pieceContainer in Control<Grid>(board, "piecesGrid").Children)
            {
                Image piece = pieceContainer.Children.OfType<Image>().Single();
                Assert.IsGreaterThan(0, ((BitmapSource)piece.Source).PixelWidth);
            }
            Grid interaction = Control<Grid>(board, "interactionGrid");
            Assert.IsTrue(interaction.IsHitTestVisible);
            Assert.AreEqual(4, interaction.Children.Cast<Border>()
                .Count(square => square.Child != null));

            MatchStateSnapshot confirmedState = first.ReadMatchState(waiting.MatchId);
            Task<MatchStatus> placementRequest = first.PlacePiece(new MatchPlacement
            {
                MatchId = confirmedState.MatchId,
                ExpectedVersion = confirmedState.Version,
                Row = 2,
                Column = 3
            });
            PumpUntil(() => placementRequest.IsCompleted);
            MatchStatus placement = placementRequest.GetAwaiter().GetResult();
            Assert.AreEqual(MatchStatus.Success, placement);
            PumpUntil(() => Control<Grid>(board, "piecesGrid").Children.Count == 5);

            Control<TextBox>(page, "chatMessageTextBox").Text = "Hello from the original screen";
            send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(() => messages.Items.Cast<object>().Any(item =>
                item.ToString().Contains("Hello from the original screen"))
                && Control<TextBox>(page, "chatMessageTextBox").Text.Length == 0);
            AwaitUi(secondChat.OpenChatChannel(waiting.MatchId));
            AwaitUi(secondChat.SendChatMessage(waiting.MatchId, "Reply from the second player"));
            PumpUntil(() => messages.Items.Count == 2);

            const int MuteDurationSeconds = 2;
            firstChat.OnPlayerMuted(new Proxy.ChatMuteNotification
            {
                MatchId = waiting.MatchId,
                EndsAtUtc = DateTime.UtcNow.AddSeconds(MuteDurationSeconds)
            });
            TextBox composer = Control<TextBox>(page, "chatMessageTextBox");
            PumpUntil(() => !composer.IsEnabled && !send.IsEnabled);
            PumpUntil(() => composer.IsEnabled && send.IsEnabled);

            foreach (string culture in new[] { "en-US", "es-MX" })
            {
                LocalizationManager.Instance.CultureName = culture;
                page.UpdateLayout();
                PumpUntil(() => messages.Items.Count == 2);
                Assert.AreEqual(string.Format(LocalizationManager.Instance["Game_ScoreFormat"], 4),
                    Control<TextBlock>(page, "creatorScoreTextBlock").Text);
                string[] displayedMessages = messages.Items.Cast<object>()
                    .Select(item => item.ToString()).ToArray();
                Assert.Contains(
                    "Reply from the second player", string.Join("\n", displayedMessages));
                SavePreview(page, culture);
            }
            AssertSystemOpponentLocalization(window, firstLobby, first, firstChat);
            Console.WriteLine(
                "Passed original GamePage rendering and two-way UI chat in en-US and es-MX.");
        }
        finally
        {
            if (window.Content is Frame frame && frame.Content is FrameworkElement activePage)
            {
                window.Content = null;
                PumpUntil(() => !activePage.IsLoaded);
            }
            window.Close();
            ClientRuntime.CurrentSession.Clear();
            sessions.CloseSession(beta.SessionToken).GetAwaiter().GetResult();
            sessions.CloseSession(alpha.SessionToken).GetAwaiter().GetResult();
        }
    }

    private static void AssertSystemOpponentLocalization(Window window,
        MatchLobbyClient lobby, GameplayClient gameplay, MatchChatClient chat)
    {
        FrameworkElement previousPage = (FrameworkElement)((Frame)window.Content).Content;
        window.Content = null;
        PumpUntil(() => !previousPage.IsLoaded);
        Assert.AreEqual(MatchStatus.Success,
            gameplay.ForfeitMatch(lobby.ReadCurrentLobby().MatchId).GetAwaiter().GetResult());
        Assert.AreEqual(MatchStatus.Success, lobby.CreateMatch(40).GetAwaiter().GetResult());
        long matchId = lobby.ReadCurrentLobby().MatchId;
        Assert.AreEqual(MatchStatus.Success,
            lobby.StartSystemMatch(matchId).GetAwaiter().GetResult());
        GamePage page = new GamePage(gameplay, chat, matchId, null);
        window.Content = new Frame { Content = page };
        PumpUntil(() => Control<TextBlock>(page, "creatorNameTextBlock").Text == "ReviewAlpha");
        MatchStateSnapshot state = gameplay.ReadMatchState(matchId);
        AwaitUi(gameplay.PlacePiece(new MatchPlacement
        {
            MatchId = matchId,
            ExpectedVersion = state.Version,
            Row = 2,
            Column = 3
        }));
        foreach (string culture in new[] { "en-US", "es-MX" })
        {
            LocalizationManager.Instance.CultureName = culture;
            string systemName = culture == "en-US" ? "System" : "Sistema";
            PumpUntil(() => Control<TextBlock>(page, "opponentNameTextBlock").Text == systemName);
            Assert.AreEqual(string.Format(
                LocalizationManager.Instance["Game_CurrentTurnFormat"], systemName),
                Control<TextBlock>(page, "turnTextBlock").Text);
            Assert.AreEqual(Visibility.Hidden,
                Control<FrameworkElement>(page, "chatPanel").Visibility);
            Assert.AreEqual(Visibility.Hidden,
                Control<TextBlock>(page, "opponentConnectionTextBlock").Visibility);
        }
    }

    private static AuthenticatedAccountSession Authenticate(
        SessionClient sessions,
        string login,
        string verificationCode)
    {
        SessionStatus status = sessions.CompleteLogin(
            login,
            verificationCode).GetAwaiter().GetResult();
        Assert.AreEqual(SessionStatus.Success, status);
        return sessions.ReadAuthenticatedSession();
    }

    private static T Control<T>(FrameworkElement owner, string name) where T : FrameworkElement
    {
        return (T)(owner.FindName(name)
            ?? throw new InvalidOperationException("Missing screen control: " + name));
    }

    private static Window CreateScreenWindow(Page page)
    {
        return new Window
        {
            Content = new Frame { Content = page },
            Width = ScreenWidth,
            Height = ScreenHeight,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = OffscreenPosition,
            Top = OffscreenPosition
        };
    }

    private static void CloseScreenWindow(Window window, FrameworkElement page)
    {
        window.Content = null;
        PumpUntil(() => !page.IsLoaded);
        window.Close();
    }

    private static void AwaitUi(Task request)
    {
        PumpUntil(() => request.IsCompleted);
        request.GetAwaiter().GetResult();
    }

    internal static void PumpUntil(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow.Add(ScreenUpdateTimeout);
        do
        {
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer timer = new DispatcherTimer { Interval = ScreenPollInterval };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
            if (condition())
            {
                return;
            }
        } while (DateTime.UtcNow < deadline);
        throw new TimeoutException(
            "The existing screen did not receive its confirmed remote data.");
    }

    private static void SavePreview(FrameworkElement page, string culture)
    {
        RenderTargetBitmap bitmap = new RenderTargetBitmap((int)page.ActualWidth,
            (int)page.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(page);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        string path = Path.Combine(Path.GetTempPath(), "ReversiGamePage-" + culture + ".png");
        using FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write);
        encoder.Save(stream);
        Console.WriteLine("Screen preview: " + path);
    }
}
