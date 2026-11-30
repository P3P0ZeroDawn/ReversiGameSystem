using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Validation;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class UsernamePolicyTests
{
    [TestMethod]
    public void Validate_ValidUsername_ReturnsNone()
    {
        string username = "Pedro123";

        UsernameValidationError actual = UsernamePolicy.Validate(username);

        Assert.AreEqual(UsernameValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_UsernameWithUnderscore_ReturnsNone()
    {
        string username = "Pedro_123";

        UsernameValidationError actual = UsernamePolicy.Validate(username);

        Assert.AreEqual(UsernameValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_EmptyUsername_ReturnsMissing()
    {
        string username = " ";

        UsernameValidationError actual = UsernamePolicy.Validate(username);

        Assert.AreEqual(UsernameValidationError.Missing, actual);
    }

    [TestMethod]
    public void Validate_TooShortUsername_ReturnsInvalidLength()
    {
        string username = "ab";

        UsernameValidationError actual = UsernamePolicy.Validate(username);

        Assert.AreEqual(UsernameValidationError.InvalidLength, actual);
    }

    [TestMethod]
    public void Validate_TooLongUsername_ReturnsInvalidLength()
    {
        string username = new string('a', UsernamePolicy.MaximumLength + 1);

        UsernameValidationError actual = UsernamePolicy.Validate(username);

        Assert.AreEqual(UsernameValidationError.InvalidLength, actual);
    }

    [TestMethod]
    public void Validate_LeadingUnderscore_ReturnsInvalidCharacters()
    {
        string username = "_pedro";

        UsernameValidationError actual = UsernamePolicy.Validate(username);

        Assert.AreEqual(UsernameValidationError.InvalidCharacters, actual);
    }

    [TestMethod]
    public void Validate_UsernameWithSpace_ReturnsInvalidCharacters()
    {
        string username = "Pedro 123";

        UsernameValidationError actual = UsernamePolicy.Validate(username);

        Assert.AreEqual(UsernameValidationError.InvalidCharacters, actual);
    }
}
