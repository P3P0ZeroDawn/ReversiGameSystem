using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Game;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class TurnTimePolicyTests
{
    [TestMethod]
    public void IsValid_DefaultValue_ReturnsTrue()
    {
        bool valid = TurnTimePolicy.IsValid(TurnTimePolicy.DefaultSeconds);

        Assert.IsTrue(valid);
    }

    [TestMethod]
    public void IsValid_MinimumAndMaximum_ReturnTrue()
    {
        Assert.IsTrue(TurnTimePolicy.IsValid(10));
        Assert.IsTrue(TurnTimePolicy.IsValid(120));
    }

    [TestMethod]
    public void IsValid_OutsideRange_ReturnsFalse()
    {
        Assert.IsFalse(TurnTimePolicy.IsValid(9));
        Assert.IsFalse(TurnTimePolicy.IsValid(121));
    }
}
