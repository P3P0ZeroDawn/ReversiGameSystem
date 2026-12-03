using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ReversiGameSystem.Views.Controls;

internal partial class PasswordInput : UserControl
{
    private bool _updatingPassword;

    public PasswordInput()
    {
        InitializeComponent();
        Unloaded += OnPasswordInputUnloaded;
    }

    public event RoutedEventHandler? PasswordChanged;

    public bool IsPasswordVisible
    {
        get
        {
            return passwordVisibilityButton.IsChecked == true;
        }
    }

    public string Password
    {
        get
        {
            return IsPasswordVisible ? visiblePasswordTextBox.Text : maskedPasswordBox.Password;
        }
        set
        {
            if (IsPasswordVisible)
            {
                visiblePasswordTextBox.Text = value;
            }
            else
            {
                maskedPasswordBox.Password = value;
            }
        }
    }

    public void ClearPassword()
    {
        _updatingPassword = true;
        try
        {
            maskedPasswordBox.Clear();
            visiblePasswordTextBox.Clear();
            passwordVisibilityButton.IsChecked = false;
        }
        finally
        {
            _updatingPassword = false;
        }
        PasswordChanged?.Invoke(this, new RoutedEventArgs());
    }

    public void FocusPassword()
    {
        if (IsPasswordVisible)
        {
            visiblePasswordTextBox.Focus();
        }
        else
        {
            maskedPasswordBox.Focus();
        }
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (e.NewFocus == this)
        {
            FocusPassword();
        }
    }

    private void OnPasswordVisibilityChanged(object sender, RoutedEventArgs args)
    {
        bool wasUpdating = _updatingPassword;
        _updatingPassword = true;
        try
        {
            if (IsPasswordVisible)
            {
                visiblePasswordTextBox.Text = maskedPasswordBox.Password;
                maskedPasswordBox.Clear();
                maskedPasswordBox.Visibility = Visibility.Collapsed;
                visiblePasswordTextBox.Visibility = Visibility.Visible;
                visiblePasswordTextBox.CaretIndex = visiblePasswordTextBox.Text.Length;
            }
            else
            {
                maskedPasswordBox.Password = visiblePasswordTextBox.Text;
                visiblePasswordTextBox.Clear();
                visiblePasswordTextBox.Visibility = Visibility.Collapsed;
                maskedPasswordBox.Visibility = Visibility.Visible;
            }
        }
        finally
        {
            _updatingPassword = wasUpdating;
        }
        if (!wasUpdating)
        {
            FocusPassword();
        }
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs args)
    {
        if (!_updatingPassword)
        {
            PasswordChanged?.Invoke(this, new RoutedEventArgs());
        }
    }

    private void OnPasswordInputUnloaded(object sender, RoutedEventArgs args)
    {
        ClearPassword();
    }
}
