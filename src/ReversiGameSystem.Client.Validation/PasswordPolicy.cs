using System;
using System.Globalization;

namespace ReversiGameSystem.Validation;

public static class PasswordPolicy
{
    private const int MaximumCodeUnitsPerCharacter = 2;

    public const int MinimumLength = 8;
    public const int MaximumLength = 128;

    public const int MaximumInputLength = MaximumLength * MaximumCodeUnitsPerCharacter;

    public static PasswordValidationError Validate(string password)
    {
        int characterCount = 0;
        PasswordCharacterClasses characterClasses = PasswordCharacterClasses.None;

        int index = 0;
        while (index < password.Length)
        {
            if (!IsSupportedCodePoint(password, index))
            {
                return PasswordValidationError.UnsupportedCharacter;
            }

            characterClasses |= GetCharacterClass(password, index);

            index += char.IsHighSurrogate(password[index]) ? MaximumCodeUnitsPerCharacter : 1;

            characterCount++;
            if (characterCount > MaximumLength)
            {
                return PasswordValidationError.TooLong;
            }
        }

        if (characterCount < MinimumLength)
        {
            return PasswordValidationError.TooShort;
        }

        return ValidateCharacterClasses(characterClasses);
    }

    private static PasswordValidationError ValidateCharacterClasses(
        PasswordCharacterClasses characterClasses)
    {
        if ((characterClasses & PasswordCharacterClasses.UppercaseLetter)
            == PasswordCharacterClasses.None)
        {
            return PasswordValidationError.MissingUppercaseLetter;
        }

        if ((characterClasses & PasswordCharacterClasses.LowercaseLetter)
            == PasswordCharacterClasses.None)
        {
            return PasswordValidationError.MissingLowercaseLetter;
        }

        if ((characterClasses & PasswordCharacterClasses.Digit) == PasswordCharacterClasses.None)
        {
            return PasswordValidationError.MissingDigit;
        }

        return (characterClasses & PasswordCharacterClasses.Symbol) == PasswordCharacterClasses.None
            ? PasswordValidationError.MissingSymbol
            : PasswordValidationError.None;
    }

    private static PasswordCharacterClasses GetCharacterClass(string password, int index)
    {
        UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(password, index);
        if (category == UnicodeCategory.UppercaseLetter)
        {
            return PasswordCharacterClasses.UppercaseLetter;
        }

        if (category == UnicodeCategory.LowercaseLetter)
        {
            return PasswordCharacterClasses.LowercaseLetter;
        }

        if (category == UnicodeCategory.DecimalDigitNumber)
        {
            return PasswordCharacterClasses.Digit;
        }

        return char.IsPunctuation(password, index) || char.IsSymbol(password, index)
            ? PasswordCharacterClasses.Symbol
            : PasswordCharacterClasses.None;
    }

    private static bool IsSupportedCodePoint(string password, int index)
    {
        char character = password[index];
        if (char.IsLowSurrogate(character))
        {
            return false;
        }

        if (char.IsHighSurrogate(character)
            && (index == password.Length - 1 || !char.IsLowSurrogate(password[index + 1])))
        {
            return false;
        }

        UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(password, index);
        return category != UnicodeCategory.Control
            && category != UnicodeCategory.Format
            && category != UnicodeCategory.LineSeparator
            && category != UnicodeCategory.ParagraphSeparator;
    }

    [Flags]
    private enum PasswordCharacterClasses
    {
        None = 0,
        UppercaseLetter = 1,
        LowercaseLetter = 2,
        Digit = 4,
        Symbol = 8
    }
}

public enum PasswordValidationError
{
    None,
    TooShort,
    TooLong,
    UnsupportedCharacter,
    MissingUppercaseLetter,
    MissingLowercaseLetter,
    MissingDigit,
    MissingSymbol
}
