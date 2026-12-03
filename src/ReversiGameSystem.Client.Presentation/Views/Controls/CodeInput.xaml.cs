using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using ReversiGameSystem.Game;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Validation;

namespace ReversiGameSystem.Views.Controls;

internal enum CodeKind
{
    Verification,
    Match
}

internal partial class CodeInput : UserControl
{
    private TextBox[] _characterInputs = Array.Empty<TextBox>();
    private CodeKind _kind = CodeKind.Verification;
    private bool _updatingCode;

    public CodeInput()
    {
        InitializeComponent();
        CreateCharacterInputs();
        Loaded += OnCodeInputLoaded;
    }

    public event RoutedEventHandler? CodeChanged;

    public CodeKind Kind
    {
        get
        {
            return _kind;
        }
        set
        {
            if (value != CodeKind.Verification && value != CodeKind.Match)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            if (_kind != value)
            {
                _kind = value;
                CreateCharacterInputs();
            }
        }
    }

    public string Code
    {
        get
        {
            return string.Concat(_characterInputs.Select(input => input.Text));
        }
    }

    public bool IsComplete
    {
        get
        {
            return Kind == CodeKind.Verification
                ? VerificationCodePolicy.IsValid(Code) : MatchCodePolicy.IsValid(Code);
        }
    }

    public bool ReplaceCode(string text)
    {
        string normalized = NormalizeCode(text);
        if (normalized.Length > _characterInputs.Length || !normalized.All(IsAllowedCharacter))
        {
            return false;
        }
        string[] characters = new string[_characterInputs.Length];
        for (int index = 0; index < characters.Length; index++)
        {
            characters[index] = index < normalized.Length
                ? normalized[index].ToString() : string.Empty;
        }
        ApplyCharacters(characters);
        return true;
    }

    public bool InsertCode(string text, int startIndex = 0)
    {
        string normalized = NormalizeCode(text);
        if (normalized.Length == _characterInputs.Length)
        {
            startIndex = 0;
        }
        if (startIndex < 0 || startIndex >= _characterInputs.Length
            || normalized.Length == 0 || startIndex + normalized.Length > _characterInputs.Length
            || !normalized.All(IsAllowedCharacter))
        {
            return false;
        }
        string[] characters = _characterInputs.Select(input => input.Text).ToArray();
        for (int index = 0; index < normalized.Length; index++)
        {
            characters[startIndex + index] = normalized[index].ToString();
        }
        ApplyCharacters(characters);
        FocusCharacter(startIndex + normalized.Length);
        return true;
    }

    public void FocusCode()
    {
        int firstEmpty = Array.FindIndex(_characterInputs, input => input.Text.Length == 0);
        FocusCharacter(firstEmpty < 0 ? 0 : firstEmpty);
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (e.NewFocus == this)
        {
            FocusCode();
        }
    }

    private void CreateCharacterInputs()
    {
        codeCellsPanel.Children.Clear();
        int length = Kind == CodeKind.Verification
            ? VerificationCodePolicy.Length : MatchCodePolicy.Length;
        _characterInputs = new TextBox[length];
        codeCellsPanel.Columns = length;
        for (int index = 0; index < length; index++)
        {
            TextBox input = new TextBox
            {
                Style = (Style)FindResource("CodeCharacterTextBoxStyle")
            };
            input.PreviewTextInput += OnCharacterInput;
            input.PreviewKeyDown += OnCharacterKeyDown;
            input.GotKeyboardFocus += OnCharacterFocused;
            input.TextChanged += OnCharacterTextChanged;
            DataObject.AddPastingHandler(input, OnCodePasting);
            _characterInputs[index] = input;
            codeCellsPanel.Children.Add(input);
        }
    }

    private string NormalizeCode(string text)
    {
        return Kind == CodeKind.Match ? MatchCodePolicy.Normalize(text) : text.Trim();
    }

    private bool IsAllowedCharacter(char character)
    {
        return Kind == CodeKind.Verification
            ? VerificationCodePolicy.IsAllowedCharacter(character)
            : MatchCodePolicy.IsAllowedCharacter(character);
    }

    private void ApplyCharacters(string[] characters)
    {
        _updatingCode = true;
        try
        {
            for (int index = 0; index < _characterInputs.Length; index++)
            {
                _characterInputs[index].Text = characters[index];
            }
        }
        finally
        {
            _updatingCode = false;
        }
        CodeChanged?.Invoke(this, new RoutedEventArgs());
    }

    private void FocusCharacter(int index)
    {
        int boundedIndex = Math.Max(0, Math.Min(index, _characterInputs.Length - 1));
        _characterInputs[boundedIndex].Focus();
        _characterInputs[boundedIndex].SelectAll();
    }

    private void OnCharacterInput(object sender, TextCompositionEventArgs args)
    {
        int index = Array.IndexOf(_characterInputs, sender);
        InsertCode(args.Text, index);
        args.Handled = true;
    }

    private void OnCodePasting(object sender, DataObjectPastingEventArgs args)
    {
        string? text = args.SourceDataObject.GetData(DataFormats.UnicodeText, true) as string;
        if (text != null)
        {
            InsertCode(text, Array.IndexOf(_characterInputs, sender));
        }
        args.CancelCommand();
    }

    private void OnCharacterFocused(object sender, KeyboardFocusChangedEventArgs args)
    {
        ((TextBox)sender).SelectAll();
    }

    private void OnCharacterTextChanged(object sender, TextChangedEventArgs args)
    {
        if (_updatingCode)
        {
            return;
        }
        TextBox input = (TextBox)sender;
        string normalized = NormalizeCode(input.Text);
        if (normalized.Length > 1 || !normalized.All(IsAllowedCharacter))
        {
            normalized = string.Empty;
        }
        string[] characters = _characterInputs.Select(character => character.Text).ToArray();
        int index = Array.IndexOf(_characterInputs, input);
        characters[index] = normalized;
        ApplyCharacters(characters);
    }

    private void OnCharacterKeyDown(object sender, KeyEventArgs args)
    {
        TextBox input = (TextBox)sender;
        int index = Array.IndexOf(_characterInputs, input);
        switch (args.Key)
        {
            case Key.Back:
                if (input.Text.Length == 0 && index > 0)
                {
                    index--;
                }
                _characterInputs[index].Clear();
                FocusCharacter(index);
                break;
            case Key.Delete:
                input.Clear();
                break;
            case Key.Left:
                FocusCharacter(index - 1);
                break;
            case Key.Right:
                FocusCharacter(index + 1);
                break;
            default:
                return;
        }
        args.Handled = true;
    }

    private void OnCodeInputLoaded(object sender, RoutedEventArgs args)
    {
        string label = LocalizationManager.Instance["Common_CodeCharacterLabel"];
        for (int index = 0; index < _characterInputs.Length; index++)
        {
            string name = string.Format(CultureInfo.CurrentCulture,
                label, index + 1, _characterInputs.Length);
            AutomationProperties.SetName(_characterInputs[index], name);
        }
    }
}
