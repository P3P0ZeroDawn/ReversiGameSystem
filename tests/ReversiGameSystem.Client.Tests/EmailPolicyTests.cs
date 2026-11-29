using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Validation;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class EmailPolicyTests
{
    [TestMethod]
    public void Validate_OrdinaryAddress_ReturnsNone()
    {
        string email = "player@example.com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_TaggedAddress_ReturnsNone()
    {
        string email = "first.last+tag@example.co.uk";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_InternationalizedDomain_ReturnsNone()
    {
        string email = "player@bücher.de";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_AddressAtMaximumLength_ReturnsNone()
    {
        string label = new string('a', 61);
        string email = new string('b', 64) + "@" + label + "." + label + "." + label + ".com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.None, actual);
    }

    [TestMethod]
    public void Validate_AddressAboveMaximumLength_ReturnsTooLong()
    {
        string email = new string('a', 250) + "@example.com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.TooLong, actual);
    }

    [TestMethod]
    public void Validate_MissingAtSign_ReturnsInvalidStructure()
    {
        string email = "player.example.com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidStructure, actual);
    }

    [TestMethod]
    public void Validate_MultipleAtSigns_ReturnsInvalidStructure()
    {
        string email = "player@@example.com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidStructure, actual);
    }

    [TestMethod]
    public void Validate_ConsecutiveLocalDots_ReturnsInvalidLocalPart()
    {
        string email = "first..last@example.com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidLocalPart, actual);
    }

    [TestMethod]
    public void Validate_DisplayName_ReturnsInvalidLocalPart()
    {
        string email = "Player <player@example.com>";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidLocalPart, actual);
    }

    [TestMethod]
    public void Validate_LocalPartAboveMaximum_ReturnsInvalidLocalPart()
    {
        string email = new string('a', 65) + "@example.com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidLocalPart, actual);
    }

    [TestMethod]
    public void Validate_AccentedLocalPart_ReturnsInvalidLocalPart()
    {
        string email = "josé@example.com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidLocalPart, actual);
    }

    [TestMethod]
    public void Validate_SingleLabelDomain_ReturnsInvalidDomain()
    {
        string email = "player@localhost";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidDomain, actual);
    }

    [TestMethod]
    public void Validate_HyphenAtDomainStart_ReturnsInvalidDomain()
    {
        string email = "player@-example.com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidDomain, actual);
    }

    [TestMethod]
    public void Validate_ConsecutiveDomainDots_ReturnsInvalidDomain()
    {
        string email = "player@example..com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidDomain, actual);
    }

    [TestMethod]
    public void Validate_TrailingDomainDot_ReturnsInvalidDomain()
    {
        string email = "player@example.com.";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidDomain, actual);
    }

    [TestMethod]
    public void Validate_DomainLabelAboveMaximum_ReturnsInvalidDomain()
    {
        string email = "player@" + new string('a', 64) + ".com";

        EmailValidationError actual = EmailPolicy.Validate(email);

        Assert.AreEqual(EmailValidationError.InvalidDomain, actual);
    }
}
