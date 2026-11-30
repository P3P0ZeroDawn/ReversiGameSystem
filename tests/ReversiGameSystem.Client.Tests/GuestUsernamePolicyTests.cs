using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Validation;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class GuestUsernamePolicyTests
{
    [TestMethod]
    public void Validate_ValidName_ReturnsNone()
    {
        Assert.AreEqual(
            UsernameValidationError.None,
            GuestUsernamePolicy.Validate("Pedro_27"));
    }

    [TestMethod]
    public void Validate_WhitespaceOnly_ReturnsMissing()
    {
        Assert.AreEqual(
            UsernameValidationError.Missing,
            GuestUsernamePolicy.Validate("   "));
    }

    [TestMethod]
    public void Normalize_NameWithOuterWhitespace_ReturnsBaseName()
    {
        Assert.AreEqual(
            "Pedro",
            GuestUsernamePolicy.Normalize("  Pedro  "));
    }
}
