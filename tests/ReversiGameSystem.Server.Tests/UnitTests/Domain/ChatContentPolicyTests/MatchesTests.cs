using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Domain.Chat;

namespace ReversiGameSystem.Server.Tests.UnitTests.Domain.ChatContentPolicyTests;

[TestClass]
[TestCategory("Unit")]
public sealed class MatchesTests
{
    [TestMethod]
    public void Matches_AccentsCaseAndPunctuation_MatchesCompletePhrase()
    {
        const string Content = "A message: FÓRBIDDEN, WÓRD!";
        bool expectedMatch = true;

        bool actualMatch = ChatContentPolicy.Matches(Content, "forbidden word");

        Assert.AreEqual(expectedMatch, actualMatch);
    }

    [TestMethod]
    public void Matches_WordInsideAnotherWord_DoesNotMatch()
    {
        const string Content = "An unblockedword fragment";
        bool expectedMatch = false;

        bool actualMatch = ChatContentPolicy.Matches(Content, "blockedword");

        Assert.AreEqual(expectedMatch, actualMatch);
    }

    [TestMethod]
    public void Matches_EmptyPattern_DoesNotBlockEveryMessage()
    {
        const string Content = "ordinary message";
        bool expectedMatch = false;

        bool actualMatch = ChatContentPolicy.Matches(Content, " , ! ");

        Assert.AreEqual(expectedMatch, actualMatch);
    }

    [TestMethod]
    public void Matches_EmptyContent_DoesNotMatch()
    {
        const string Content = "";
        bool expectedMatch = false;

        bool actualMatch = ChatContentPolicy.Matches(Content, "forbidden");

        Assert.AreEqual(expectedMatch, actualMatch);
    }

    [TestMethod]
    public void Matches_MultipleSpacesAndSymbols_MatchesNormalizedPhrase()
    {
        const string Content = "hello   ---   WÓRLD!!!";
        bool expectedMatch = true;

        bool actualMatch = ChatContentPolicy.Matches(Content, "hello world");

        Assert.AreEqual(expectedMatch, actualMatch);
    }
}
