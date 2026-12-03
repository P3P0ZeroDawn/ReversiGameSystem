using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class PasswordInputTests
{
    private const string OriginalPassword = " Original Password42! ";
    private const string EditedPassword = "Changed Password43!";

    [TestMethod]
    public void RevealPassword_SurroundingSpaces_PreservesExactValue()
    {
        void VerifyPassword(PasswordInput input)
        {
            input.Password = OriginalPassword;
            ToggleButton visibility = (ToggleButton)input.FindName("passwordVisibilityButton");

            visibility.IsChecked = true;
            string actualPassword = input.Password;

            Assert.AreEqual(OriginalPassword, actualPassword);
        }
        VerifyControl(VerifyPassword);
    }

    [TestMethod]
    public void RevealPassword_MaskedValue_ClearsInactiveMaskedField()
    {
        void VerifyMaskedField(PasswordInput input)
        {
            input.Password = OriginalPassword;
            ToggleButton visibility = (ToggleButton)input.FindName("passwordVisibilityButton");
            PasswordBox masked = (PasswordBox)input.FindName("maskedPasswordBox");

            visibility.IsChecked = true;

            Assert.AreEqual(string.Empty, masked.Password);
        }
        VerifyControl(VerifyMaskedField);
    }

    [TestMethod]
    public void HidePassword_EditedVisibleValue_PreservesPassword()
    {
        void VerifyEditedPassword(PasswordInput input)
        {
            ToggleButton visibility = (ToggleButton)input.FindName("passwordVisibilityButton");
            TextBox visible = (TextBox)input.FindName("visiblePasswordTextBox");
            visibility.IsChecked = true;
            visible.Text = EditedPassword;

            visibility.IsChecked = false;
            string actualPassword = input.Password;

            Assert.AreEqual(EditedPassword, actualPassword);
        }
        VerifyControl(VerifyEditedPassword);
    }

    [TestMethod]
    public void HidePassword_RevealedValue_RemovesVisibleCopy()
    {
        void VerifyVisibleCopy(PasswordInput input)
        {
            input.Password = OriginalPassword;
            ToggleButton visibility = (ToggleButton)input.FindName("passwordVisibilityButton");
            TextBox visible = (TextBox)input.FindName("visiblePasswordTextBox");
            visibility.IsChecked = true;

            visibility.IsChecked = false;

            Assert.AreEqual(string.Empty, visible.Text);
        }
        VerifyControl(VerifyVisibleCopy);
    }

    [TestMethod]
    public void ClearPassword_RevealedValue_ClearsAllFields()
    {
        void VerifyClearedPassword(PasswordInput input)
        {
            input.Password = OriginalPassword;
            ToggleButton visibility = (ToggleButton)input.FindName("passwordVisibilityButton");
            visibility.IsChecked = true;

            input.ClearPassword();
            PasswordBox masked = (PasswordBox)input.FindName("maskedPasswordBox");
            TextBox visible = (TextBox)input.FindName("visiblePasswordTextBox");
            string actualCopies = masked.Password + visible.Text;

            Assert.AreEqual(string.Empty, actualCopies);
        }
        VerifyControl(VerifyClearedPassword);
    }

    [TestMethod]
    public void ClearPassword_RevealedValue_RestoresHiddenMode()
    {
        void VerifyHiddenMode(PasswordInput input)
        {
            ToggleButton visibility = (ToggleButton)input.FindName("passwordVisibilityButton");
            visibility.IsChecked = true;

            input.ClearPassword();

            Assert.IsFalse(input.IsPasswordVisible);
        }
        VerifyControl(VerifyHiddenMode);
    }

    [TestMethod]
    public void ToggleVisibility_UnchangedPassword_DoesNotPublishPasswordChange()
    {
        void VerifyPasswordNotification(PasswordInput input)
        {
            input.Password = OriginalPassword;
            int actualNotifications = 0;
            input.PasswordChanged += OnPasswordChanged;
            ToggleButton visibility = (ToggleButton)input.FindName("passwordVisibilityButton");

            visibility.IsChecked = true;
            visibility.IsChecked = false;

            Assert.AreEqual(0, actualNotifications);

            void OnPasswordChanged(object sender, RoutedEventArgs args)
            {
                actualNotifications++;
            }
        }
        VerifyControl(VerifyPasswordNotification);
    }

    [TestMethod]
    [DataRow("en-US", false, "Show")]
    [DataRow("en-US", true, "Hide")]
    [DataRow("es-MX", false, "Mostrar")]
    [DataRow("es-MX", true, "Ocultar")]
    public void ToggleVisibility_SelectedCulture_DisplaysLocalizedAction(
        string cultureName, bool revealed, string expectedCaption)
    {
        void VerifyCaption()
        {
            LocalizationManager localization = LocalizationManager.Instance;
            string previousCulture = localization.CultureName;
            try
            {
                localization.CultureName = cultureName;
                PasswordInput input = new PasswordInput();
                ToggleButton visibility = (ToggleButton)input.FindName("passwordVisibilityButton");

                visibility.IsChecked = revealed;
                visibility.GetBindingExpression(ContentControl.ContentProperty)?.UpdateTarget();
                string actualCaption = visibility.Content as string ?? string.Empty;

                Assert.AreEqual(expectedCaption, actualCaption);
            }
            finally
            {
                localization.CultureName = previousCulture;
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCaption);
    }

    [TestMethod]
    public void RevealPassword_LoadedControl_KeepsFocusInEditableField()
    {
        void VerifyFocus(FrameworkElement control, Window window)
        {
            PasswordInput input = (PasswordInput)control;
            ToggleButton visibility = (ToggleButton)input.FindName("passwordVisibilityButton");
            TextBox expectedFocus = (TextBox)input.FindName("visiblePasswordTextBox");

            visibility.IsChecked = true;
            IInputElement actualFocus = FocusManager.GetFocusedElement(window);

            Assert.AreSame(expectedFocus, actualFocus);
        }
        WpfTestApplication.Current.VerifyLoadedControl(() => new PasswordInput(), VerifyFocus);
    }

    private static void VerifyControl(Action<PasswordInput> verification)
    {
        void VerifyPasswordControl()
        {
            PasswordInput input = new PasswordInput();
            verification(input);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyPasswordControl);
    }
}
