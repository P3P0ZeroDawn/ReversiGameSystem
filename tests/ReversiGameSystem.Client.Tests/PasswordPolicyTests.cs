using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Validation;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class PasswordPolicyTests
{
    [TestMethod]
    public void Validate_SevenCharacters_ReturnsTooShort()
    {
        string password = "Aa1234!";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.TooShort, actual);
    }

    [TestMethod]
    public void Validate_EightCharacters_ReturnsNone()
    {
        string password = "Aa12345!";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_AsteriskAsSymbol_ReturnsNone()
    {
        string password = "Aa12345*";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_UnicodeLettersAndDigits_ReturnsNone()
    {
        string password = "Áb١٢٣٤٥!";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_OneHundredTwentyEightCharacters_ReturnsNone()
    {
        string password = "Aa1!" + new string('x', 124);

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_OneHundredTwentyNineCharacters_ReturnsTooLong()
    {
        string password = "Aa1!" + new string('x', 125);

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.TooLong, actual);
    }

    [TestMethod]
    public void Validate_SupplementarySymbols_CountsCodePoints()
    {
        string password = "Aa12345😀";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_WithoutUppercase_ReturnsMissingUppercaseLetter()
    {
        string password = "lower123!";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.MissingUppercaseLetter, actual);
    }

    [TestMethod]
    public void Validate_WithoutLowercase_ReturnsMissingLowercaseLetter()
    {
        string password = "UPPER123!";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.MissingLowercaseLetter, actual);
    }

    [TestMethod]
    public void Validate_WithoutDigit_ReturnsMissingDigit()
    {
        string password = "Uppercase!";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.MissingDigit, actual);
    }

    [TestMethod]
    public void Validate_WithoutSymbol_ReturnsMissingSymbol()
    {
        string password = "Upper123";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.MissingSymbol, actual);
    }

    [TestMethod]
    public void Validate_SpaceWithoutSymbol_ReturnsMissingSymbol()
    {
        string password = "Aa12345 ";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.MissingSymbol, actual);
    }

    [TestMethod]
    public void Validate_ControlCharacter_ReturnsUnsupportedCharacter()
    {
        string password = "Aa1234!\n";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.UnsupportedCharacter, actual);
    }

    [TestMethod]
    public void Validate_InvisibleFormatCharacter_ReturnsUnsupportedCharacter()
    {
        string password = "Aa1234!\u200B";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.UnsupportedCharacter, actual);
    }

    [TestMethod]
    public void Validate_LineSeparator_ReturnsUnsupportedCharacter()
    {
        string password = "Aa1234!\u2028";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.UnsupportedCharacter, actual);
    }

    [TestMethod]
    public void Validate_UnpairedSurrogate_ReturnsUnsupportedCharacter()
    {
        string password = "Aa1234!\uD800";

        PasswordValidationError actual = PasswordPolicy.Validate(password);

        Assert.AreEqual(PasswordValidationError.UnsupportedCharacter, actual);
    }
}
