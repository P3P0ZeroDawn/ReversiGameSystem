using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed partial class LanguageChangeServiceTests
{
    [TestMethod]
    public void StyledSelector_TogglePressed_OpensLanguageList()
    {
        void VerifyDropdown(FrameworkElement control, Window window)
        {
            _ = window;
            ComboBox selector = (ComboBox)control;
            ToggleButton toggle = (ToggleButton)selector.Template.FindName(
                "dropdownToggle", selector);
            Popup popup = (Popup)selector.Template.FindName("PART_Popup", selector);
            try
            {
                toggle.IsChecked = true;

                Assert.IsTrue(popup.IsOpen);
            }
            finally
            {
                selector.IsDropDownOpen = false;
            }
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateStyledSelector, VerifyDropdown);
    }

    [TestMethod]
    public void StyledSelector_LanguageSelected_PreservesCultureCode()
    {
        void VerifySelection(FrameworkElement control, Window window)
        {
            _ = window;
            ComboBox selector = (ComboBox)control;
            ComboBoxItem selectedLanguage = (ComboBoxItem)selector.Items[1];
            string expectedCulture = selectedLanguage.Tag.ToString() ?? string.Empty;

            selectedLanguage.IsSelected = true;

            Assert.AreEqual(expectedCulture, selector.SelectedValue);
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateStyledSelector, VerifySelection);
    }

    private static FrameworkElement CreateStyledSelector()
    {
        ComboBox selector = new ComboBox
        {
            Style = (Style)Application.Current.FindResource("LanguageComboBoxStyle"),
            SelectedValuePath = "Tag"
        };
        selector.Items.Add(new ComboBoxItem { Tag = "en-US", Content = "English" });
        selector.Items.Add(new ComboBoxItem { Tag = "es-MX", Content = "Español" });
        return selector;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ConfirmSelection_CancelledConfirmation_PreservesLanguage(bool closeWindow)
    {
        void VerifySelection()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string currentCulture = localization.CultureName;
            ComboBox selector = new ComboBox();
            selector.Items.Add(currentCulture);
            selector.Items.Add(currentCulture == "es-MX" ? "en-US" : "es-MX");
            selector.SelectedIndex = 1;
            int saveCalls = 0;
            selector.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(CancelConfirmation));
            try
            {
                LanguageChangeService.ConfirmSelection(selector, SaveLanguage)
                    .GetAwaiter().GetResult();

                string expectedCulture = currentCulture;
                string actualCulture = localization.CultureName;

                Assert.AreEqual(expectedCulture, actualCulture);
            }
            finally
            {
                localization.CultureName = currentCulture;
            }

            void CancelConfirmation()
            {
                ConfirmationDialogWindow dialog = Application.Current.Windows
                    .OfType<ConfirmationDialogWindow>().Single();
                if (closeWindow)
                {
                    dialog.Close();
                    return;
                }
                Button cancel = (Button)dialog.FindName("cancelButton");
                cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            Task<PreferencesStatus> SaveLanguage(string cultureName)
            {
                _ = cultureName;
                saveCalls++;
                return Task.FromResult(PreferencesStatus.Success);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifySelection);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ConfirmSelection_CancelledConfirmation_RestoresSelection(bool closeWindow)
    {
        void VerifySelection()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string currentCulture = localization.CultureName;
            ComboBox selector = new ComboBox();
            selector.Items.Add(currentCulture);
            selector.Items.Add(currentCulture == "es-MX" ? "en-US" : "es-MX");
            selector.SelectedIndex = 1;
            int saveCalls = 0;
            selector.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(CancelConfirmation));
            try
            {
                LanguageChangeService.ConfirmSelection(selector, SaveLanguage)
                    .GetAwaiter().GetResult();

                string expectedSelection = currentCulture;
                string? actualSelection = selector.SelectedValue as string;

                Assert.AreEqual(expectedSelection, actualSelection);
            }
            finally
            {
                localization.CultureName = currentCulture;
            }

            void CancelConfirmation()
            {
                ConfirmationDialogWindow dialog = Application.Current.Windows
                    .OfType<ConfirmationDialogWindow>().Single();
                if (closeWindow)
                {
                    dialog.Close();
                    return;
                }
                Button cancel = (Button)dialog.FindName("cancelButton");
                cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            Task<PreferencesStatus> SaveLanguage(string cultureName)
            {
                _ = cultureName;
                saveCalls++;
                return Task.FromResult(PreferencesStatus.Success);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifySelection);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ConfirmSelection_CancelledConfirmation_DoesNotSavePreferences(bool closeWindow)
    {
        void VerifySelection()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string currentCulture = localization.CultureName;
            ComboBox selector = new ComboBox();
            selector.Items.Add(currentCulture);
            selector.Items.Add(currentCulture == "es-MX" ? "en-US" : "es-MX");
            selector.SelectedIndex = 1;
            int saveCalls = 0;
            selector.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(CancelConfirmation));
            try
            {
                LanguageChangeService.ConfirmSelection(selector, SaveLanguage)
                    .GetAwaiter().GetResult();

                int expectedSaveCalls = 0;
                int actualSaveCalls = saveCalls;

                Assert.AreEqual(expectedSaveCalls, actualSaveCalls);
            }
            finally
            {
                localization.CultureName = currentCulture;
            }

            void CancelConfirmation()
            {
                ConfirmationDialogWindow dialog = Application.Current.Windows
                    .OfType<ConfirmationDialogWindow>().Single();
                if (closeWindow)
                {
                    dialog.Close();
                    return;
                }
                Button cancel = (Button)dialog.FindName("cancelButton");
                cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            Task<PreferencesStatus> SaveLanguage(string cultureName)
            {
                _ = cultureName;
                saveCalls++;
                return Task.FromResult(PreferencesStatus.Success);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifySelection);
    }

    [TestMethod]
    public void ConfirmSelection_CurrentLanguage_DoesNotSavePreferences()
    {
        void VerifySelection()
        {
            ComboBox selector = new ComboBox();
            string currentCulture = LocalizationManager.Instance.CultureName;
            selector.Items.Add(currentCulture);
            selector.SelectedItem = currentCulture;
            int saveCalls = 0;
            int expectedSaveCalls = 0;

            LanguageChangeService.ConfirmSelection(selector, SaveLanguage)
                .GetAwaiter().GetResult();

            Assert.AreEqual(expectedSaveCalls, saveCalls);

            Task<PreferencesStatus> SaveLanguage(string cultureName)
            {
                _ = cultureName;
                saveCalls++;
                return Task.FromResult(PreferencesStatus.Success);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifySelection);
    }
}
