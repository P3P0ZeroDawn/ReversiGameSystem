using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Game;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class MatchCodePolicyTests
{
    [TestMethod]
    public void Normalize_LowercaseCode_ReturnsUppercaseCode()
    {
        string code = MatchCodePolicy.Normalize("an4b2c");

        Assert.AreEqual("AN4B2C", code);
        Assert.IsTrue(MatchCodePolicy.IsValid(code));
    }

    [TestMethod]
    [DataRow("ABC12")]
    [DataRow("ABC2345")]
    public void IsValid_IncorrectLength_ReturnsFalse(string code)
    {
        bool valid = MatchCodePolicy.IsValid(code);

        Assert.IsFalse(valid);
    }

    [TestMethod]
    public void IsValid_AmbiguousCharacters_ReturnsFalse()
    {
        bool valid = MatchCodePolicy.IsValid("ABCI01");

        Assert.IsFalse(valid);
    }
}
