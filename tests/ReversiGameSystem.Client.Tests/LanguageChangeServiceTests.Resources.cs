using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class LanguageChangeServiceTests
{
    private const string EnglishCulture = "en-US";
    private const string SpanishCulture = "es-MX";
    private const string MissingResources = "MissingResources";
    private const string IncompleteResources = "IncompleteResources";
    private const string ResourcesErrorKey = "LanguageSettings_ResourcesErrorMessage";

    [TestMethod]
    [DataRow(MissingResources)]
    [DataRow(IncompleteResources)]
    [DataRow(nameof(MissingManifestResourceException))]
    [DataRow(nameof(MissingSatelliteAssemblyException))]
    [DataRow(nameof(IOException))]
    [DataRow(nameof(BadImageFormatException))]
    public void LanguageResources_CannotLoad_PreservesActiveLanguage(string failure)
    {
        VerifyResourcesFailure(failure, (localization, selector, message) =>
            Assert.AreEqual(EnglishCulture, localization.CultureName));
    }

    [TestMethod]
    public void LanguageResources_CannotLoad_RestoresSelectedLanguage()
    {
        VerifyResourcesFailure(MissingResources, (localization, selector, message) =>
            Assert.AreEqual(EnglishCulture, selector.SelectedValue));
    }

    [TestMethod]
    public void LanguageResources_CannotLoad_ShowsLocalizedError()
    {
        VerifyResourcesFailure(MissingResources, (localization, selector, message) =>
            Assert.AreEqual(localization[ResourcesErrorKey], message));
    }

    [TestMethod]
    public void LanguageResources_CannotLoad_ReenablesSelector()
    {
        VerifyResourcesFailure(MissingResources, (localization, selector, message) =>
            Assert.IsTrue(selector.IsEnabled));
    }

    private static void VerifyResourcesFailure(string failure,
        Action<LocalizationManager, ComboBox, string> verify)
    {
        void VerifyScreen()
        {
            CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
            CultureInfo previousUiCulture = Thread.CurrentThread.CurrentUICulture;
            CultureInfo? previousDefaultCulture = CultureInfo.DefaultThreadCurrentCulture;
            CultureInfo? previousDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
            LanguageResourceManagerStub resources = new LanguageResourceManagerStub(failure);
            try
            {
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(EnglishCulture);
                LocalizationManager localization = new LocalizationManager(resources);
                ComboBox selector = new ComboBox();
                selector.Items.Add(EnglishCulture);
                selector.Items.Add(SpanishCulture);
                selector.SelectedItem = SpanishCulture;
                string actualMessage = string.Empty;
                ClientRuntime.CurrentSession.StartGuest(new GuestAccountSession(
                    "resource-test-guest", "Visitor", DateTime.MaxValue));
                selector.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                    new Action(ConfirmChange));

                LanguageChangeService.ConfirmSelection(selector, SaveLanguage, localization)
                    .GetAwaiter().GetResult();

                verify(localization, selector, actualMessage);

                void ConfirmChange()
                {
                    ConfirmationDialogWindow dialog = Application.Current.Windows
                        .OfType<ConfirmationDialogWindow>().Single(window => window.IsVisible);
                    selector.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                        new Action(CloseError));
                    Button confirm = (Button)dialog.FindName("confirmButton");
                    confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }

                void CloseError()
                {
                    MessageDialogWindow dialog = Application.Current.Windows
                        .OfType<MessageDialogWindow>().Single(window => window.IsVisible);
                    TextBlock message = (TextBlock)dialog.FindName("dialogMessageTextBlock");
                    actualMessage = message.Text;
                    Button close = (Button)dialog.FindName("closeButton");
                    close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            }
            finally
            {
                ClientRuntime.CurrentSession.Clear();
                resources.ReleaseAllResources();
                Thread.CurrentThread.CurrentCulture = previousCulture;
                Thread.CurrentThread.CurrentUICulture = previousUiCulture;
                CultureInfo.DefaultThreadCurrentCulture = previousDefaultCulture;
                CultureInfo.DefaultThreadCurrentUICulture = previousDefaultUiCulture;
            }
        }

        WpfTestApplication.Current.VerifyScreen(VerifyScreen);
    }

    private static Task<PreferencesStatus> SaveLanguage(string cultureName)
    {
        _ = cultureName;
        throw new InvalidOperationException("Guest language changes must not save preferences.");
    }

    internal sealed class LanguageResourceManagerStub : ResourceManager
    {
        private readonly string _failure;
        private readonly ResourceSet _incompleteResources;

        internal LanguageResourceManagerStub(string failure)
            : base(Properties.Resources.ResourceManager.BaseName, typeof(App).Assembly)
        {
            _failure = failure;
            MemoryStream stream = new MemoryStream();
            using (ResourceWriter writer = new ResourceWriter(stream))
            {
                writer.Generate();
                _incompleteResources = new ResourceSet(new MemoryStream(stream.ToArray()));
            }
        }

        public override string? GetString(string name, CultureInfo? culture)
        {
            return Properties.Resources.ResourceManager.GetString(name, culture);
        }

        public override ResourceSet? GetResourceSet(
            CultureInfo culture, bool createIfNotExists, bool tryParents)
        {
            if (culture.Name != SpanishCulture)
            {
                return Properties.Resources.ResourceManager.GetResourceSet(
                    culture, createIfNotExists, tryParents);
            }
            ResourceSet? resources = null;
            switch (_failure)
            {
                case MissingResources:
                    break;
                case IncompleteResources:
                    resources = _incompleteResources;
                    break;
                case nameof(MissingManifestResourceException):
                    throw new MissingManifestResourceException();
                case nameof(MissingSatelliteAssemblyException):
                    throw new MissingSatelliteAssemblyException();
                case nameof(IOException):
                    throw new IOException();
                case nameof(BadImageFormatException):
                    throw new BadImageFormatException();
                default:
                    throw new InvalidOperationException("The resource failure is not supported.");
            }
            return resources;
        }

        public override void ReleaseAllResources()
        {
            _incompleteResources.Dispose();
            base.ReleaseAllResources();
        }
    }
}
