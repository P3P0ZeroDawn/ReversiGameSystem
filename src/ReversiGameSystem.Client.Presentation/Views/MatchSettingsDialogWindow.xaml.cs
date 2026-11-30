using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using ReversiGameSystem.Game;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Views;

internal partial class MatchSettingsDialogWindow : Window
{
    private readonly DialogService _dialogService;

    internal MatchSettingsDialogWindow(
        LocalizationManager localization,
        DialogService dialogService,
        int currentTurnTimeSeconds)
    {
        InitializeComponent();
        _dialogService = dialogService;
        SelectedTurnTimeSeconds = currentTurnTimeSeconds;
        InitializeContent(localization, currentTurnTimeSeconds);
    }

    internal int SelectedTurnTimeSeconds { get; private set; }

    private void InitializeContent(LocalizationManager localization, int currentTurnTimeSeconds)
    {
        Title = localization["MatchSettings_Title"];
        dialogTitleTextBlock.Text = Title;
        dialogMessageTextBlock.Text = localization["MatchSettings_Description"];
        turnTimeLabel.Content = localization["MatchSettings_TurnTimeLabel"];
        secondsSuffixTextBlock.Text = localization["MatchCreation_SecondsSuffix"];
        turnTimeHintTextBlock.Text = localization["MatchSettings_TurnTimeHint"];
        cancelButton.Content = localization["Common_CancelButton"];
        saveButton.Content = localization["MatchSettings_SaveButton"];
        turnTimeTextBox.Text = currentTurnTimeSeconds.ToString();
        Loaded += OnDialogLoaded;
    }

    private void OnDialogLoaded(object sender, RoutedEventArgs e)
    {
        turnTimeTextBox.Focus();
        turnTimeTextBox.SelectAll();
    }

    private void OnTitleMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnTurnTimePreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = e.Text.Any(character => character < '0' || character > '9');
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(turnTimeTextBox.Text, NumberStyles.None, CultureInfo.InvariantCulture,
            out int turnTimeSeconds) || !TurnTimePolicy.IsValid(turnTimeSeconds))
        {
            ShowWarning("InvalidTurnTime");
            FocusTurnTime();
            return;
        }

        SelectedTurnTimeSeconds = turnTimeSeconds;
        DialogResult = true;
    }

    private void FocusTurnTime()
    {
        turnTimeTextBox.Focus();
        turnTimeTextBox.SelectAll();
    }

    private void ShowWarning(string resourceName)
    {
        _dialogService.ShowWarning(
            this,
            $"MatchSettings_{resourceName}Title",
            $"MatchSettings_{resourceName}Message");
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
