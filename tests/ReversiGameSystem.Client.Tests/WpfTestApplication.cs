using System;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

internal sealed class WpfTestApplication
{
    private const string StyleResourcePrefix =
        "pack://application:,,,/ReversiGameSystem.Client.Presentation;component/Styles/";
    private const double TestWindowWidth = 420;
    private const double TestWindowHeight = 160;
    private const double OffscreenPosition = -20000;
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(55);
    private static readonly Lazy<WpfTestApplication> SharedApplication =
        new Lazy<WpfTestApplication>(() => new WpfTestApplication());
    private readonly Thread _uiThread;
    private Dispatcher? _dispatcher;
    private ExceptionDispatchInfo? _applicationFailure;

    private WpfTestApplication()
    {
        using ManualResetEventSlim started = new ManualResetEventSlim();
        _uiThread = new Thread(() => StartApplication(started)) { IsBackground = true };
        _uiThread.SetApartmentState(ApartmentState.STA);
        _uiThread.Start();
        if (!started.Wait(StartupTimeout))
        {
            throw new TimeoutException("The WPF test application did not start.");
        }
        _applicationFailure?.Throw();
    }

    internal static WpfTestApplication Current
    {
        get
        {
            return SharedApplication.Value;
        }
    }

    internal static void CloseSharedApplication()
    {
        if (SharedApplication.IsValueCreated)
        {
            SharedApplication.Value.CloseApplication();
        }
    }

    internal void VerifyScreen(Action verification)
    {
        void VerifyAndCloseWindows()
        {
            Window[] previousWindows = Application.Current.Windows.Cast<Window>().ToArray();
            try
            {
                verification();
            }
            finally
            {
                Window[] createdWindows = Application.Current.Windows.Cast<Window>()
                    .Where(window => !previousWindows.Contains(window)).ToArray();
                foreach (Window window in createdWindows)
                {
                    window.Close();
                }
            }
        }

        _applicationFailure?.Throw();
        Dispatcher dispatcher = _dispatcher
            ?? throw new InvalidOperationException("The WPF test dispatcher is unavailable.");
        dispatcher.Invoke(VerifyAndCloseWindows, DispatcherPriority.Normal,
            CancellationToken.None, OperationTimeout);
        _applicationFailure?.Throw();
    }

    internal void VerifyLoadedControl(
        Func<FrameworkElement> createControl, Action<FrameworkElement, Window> verification)
    {
        void VerifyLoadedContent()
        {
            FrameworkElement control = createControl();
            Window window = new Window
            {
                Content = control,
                Width = TestWindowWidth,
                Height = TestWindowHeight,
                ShowInTaskbar = false,
                ShowActivated = false,
                Left = OffscreenPosition,
                Top = OffscreenPosition
            };
            DispatcherFrame loading = new DispatcherFrame();
            control.Loaded += OnControlLoaded;
            try
            {
                window.Show();
                if (!control.IsLoaded)
                {
                    Dispatcher.PushFrame(loading);
                }
                verification(control, window);
            }
            finally
            {
                control.Loaded -= OnControlLoaded;
                window.Content = null;
                window.Close();
            }

            void OnControlLoaded(object sender, RoutedEventArgs args)
            {
                loading.Continue = false;
            }
        }
        VerifyScreen(VerifyLoadedContent);
    }

    private void CloseApplication()
    {
        void StopApplication()
        {
            ClientRuntime.Dispose();
            Application.Current.Shutdown();
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        }

        if (_uiThread.IsAlive && _dispatcher != null)
        {
            _dispatcher.Invoke(StopApplication, DispatcherPriority.Send,
                CancellationToken.None, StartupTimeout);
        }
        if (!_uiThread.Join(StartupTimeout))
        {
            throw new TimeoutException("The WPF test application did not stop.");
        }
        _applicationFailure?.Throw();
    }

    private void StartApplication(ManualResetEventSlim started)
    {
        try
        {
            if (Application.ResourceAssembly == null)
            {
                Application.ResourceAssembly = typeof(App).Assembly;
            }

            Application application = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            application.DispatcherUnhandledException += OnDispatcherFailure;
            string[] styleFiles = { "AuthenticationStyles.xaml", "MainMenuStyles.xaml" };
            foreach (string styleFile in styleFiles)
            {
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(StyleResourcePrefix + styleFile)
                });
            }
            _dispatcher = application.Dispatcher;
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherSynchronizationContext(_dispatcher));
        }
        catch (Exception exception)
        {
            _applicationFailure = ExceptionDispatchInfo.Capture(exception);
        }
        finally
        {
            started.Set();
        }

        if (_applicationFailure == null)
        {
            Dispatcher.Run();
        }
    }

    private void OnDispatcherFailure(object sender, DispatcherUnhandledExceptionEventArgs arguments)
    {
        _applicationFailure = ExceptionDispatchInfo.Capture(arguments.Exception);
        arguments.Handled = true;
    }
}
