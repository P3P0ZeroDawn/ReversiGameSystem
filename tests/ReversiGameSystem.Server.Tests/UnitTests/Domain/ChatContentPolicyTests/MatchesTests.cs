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
        const string content = "A message: FÓRBIDDEN, WÓRD!";
        bool expectedMatch = true;

        bool actualMatch = ChatContentPolicy.Matches(content, "forbidden word");

        Assert.AreEqual(expectedMatch, actualMatch);
    }

    [TestMethod]
    public void Matches_WordInsideAnotherWord_DoesNotMatch()
    {
        const string content = "An unblockedword fragment";
        bool expectedMatch = false;

        bool actualMatch = ChatContentPolicy.Matches(content, "blockedword");

        Assert.AreEqual(expectedMatch, actualMatch);
    }

    [TestMethod]
    public void Matches_EmptyPattern_DoesNotBlockEveryMessage()
    {
        const string content = "ordinary message";
        bool expectedMatch = false;

        bool actualMatch = ChatContentPolicy.Matches(content, " , ! ");

        Assert.AreEqual(expectedMatch, actualMatch);
    }

    [TestMethod]
    public void Matches_EmptyContent_DoesNotMatch()
    {
        const string content = "";
        bool expectedMatch = false;

        bool actualMatch = ChatContentPolicy.Matches(content, "forbidden");

        Assert.AreEqual(expectedMatch, actualMatch);
    }

    [TestMethod]
    public void Matches_MultipleSpacesAndSymbols_MatchesNormalizedPhrase()
    {
        const string content = "hello   ---   WÓRLD!!!";
        bool expectedMatch = true;

        bool actualMatch = ChatContentPolicy.Matches(content, "hello world");

        Assert.AreEqual(expectedMatch, actualMatch);
    }
}
