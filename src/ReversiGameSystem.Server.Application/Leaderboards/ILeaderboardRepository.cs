namespace ReversiGameSystem.Server.Application.Leaderboards;

public interface ILeaderboardRepository
{
    public LeaderboardPlayersResult GetLeaderboardPlayers();
}
