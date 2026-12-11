using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FightingTournament.Models;
using FightingTournament.Services;
using Xunit;

namespace FightingTournament.Tests;

[Collection("Database")]
public class DatabaseRepositoryTests : IDisposable
{
    private readonly string _tempDbPath;

    public DatabaseRepositoryTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"TestDb_{Guid.NewGuid():N}.db");
        DatabaseConnector.Instance.ChangeDatabasePath(_tempDbPath);
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(_tempDbPath))
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                File.Delete(_tempDbPath);
            }
        }
        catch
        {
            // Ignore cleanup errors for temp file
        }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task SaveAndLoadTournamentStateAsync_RoundTripsDataCorrectly()
    {
        // Arrange
        var playerNames = new List<string> { "Alice", "Bob" };
        var tournament = TournamentEngine.Create(playerNames, TournamentMode.Endless, defaultRounds: 3);
        tournament.SessionName = $"TestSession_{Guid.NewGuid():N}";

        // Complete match 1
        var match = tournament.Cycles[0].Matches[0];
        match.WinnerId = 1; // Alice wins
        match.Character1 = "Jin";
        match.Character2 = "Kazuya";

        // Commit cycle
        TournamentEngine.CommitCurrentCycle(tournament);

        // Act: Save asynchronously
        await DatabaseRepository.SaveTournamentStateAsync(tournament);

        // Act: Load asynchronously
        var loaded = await DatabaseRepository.LoadTournamentStateAsync(tournament.SessionName);

        // Assert
        Assert.NotNull(loaded);
        Assert.Equal(tournament.SessionName, loaded.SessionName);
        Assert.Equal(TournamentMode.Endless, loaded.Mode);
        Assert.Equal(2, loaded.Players.Count);
        Assert.Equal(1, loaded.CurrentCycleIndex);

        var alice = loaded.Players.Find(p => p.Name == "Alice");
        Assert.NotNull(alice);
        Assert.Equal(1, alice.TotalWins);
        Assert.Equal(1, alice.TotalMatches);

        var sessions = await DatabaseRepository.GetSavedSessionsAsync();
        Assert.Contains(tournament.SessionName, sessions);

        var users = await DatabaseRepository.GetRegisteredUsersAsync();
        Assert.Contains("Alice", users);
        Assert.Contains("Bob", users);
    }

    [Fact]
    public async Task SaveAndLoadTournamentState_WithCharacterPicksAndBYE_SucceedsWithoutReaderCollision()
    {
        // Arrange: Charlie, David, Eve (Championship mode with BYE for 4th slot)
        var playerNames = new List<string> { "Charlie", "David", "Eve" };
        var tournament = TournamentEngine.Create(playerNames, TournamentMode.Championship, defaultRounds: 3);
        tournament.SessionName = $"ChampionshipSession_{Guid.NewGuid():N}";

        // Matches[0] is Charlie vs BYE (auto-resolved). Matches[1] is David vs Eve.
        var realMatch = tournament.Cycles[0].Matches[1];
        realMatch.WinnerId = 1; // David wins
        realMatch.Character1 = "Kazuya";
        realMatch.Character2 = "Paul";

        TournamentEngine.CommitCurrentCycle(tournament);

        // Act
        await DatabaseRepository.SaveTournamentStateAsync(tournament);
        var loaded = await DatabaseRepository.LoadTournamentStateAsync(tournament.SessionName);

        // Assert
        Assert.NotNull(loaded);
        Assert.DoesNotContain(loaded.Players, p => p.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase));
        var david = loaded.Players.Find(p => p.Name == "David");
        Assert.NotNull(david);
        Assert.True(david.CharacterPicks.ContainsKey("Kazuya"));
    }



    [Fact]
    public async Task DeleteTournamentStateAsync_RemovesSessionFromDatabase()
    {
        // Arrange
        var playerNames = new List<string> { "Player1", "Player2" };
        var tournament = TournamentEngine.Create(playerNames, TournamentMode.Championship);
        tournament.SessionName = $"DeleteTest_{Guid.NewGuid():N}";
        await DatabaseRepository.SaveTournamentStateAsync(tournament);

        // Act
        await DatabaseRepository.DeleteTournamentStateAsync(tournament.SessionName);
        var loaded = await DatabaseRepository.LoadTournamentStateAsync(tournament.SessionName);
        var sessions = await DatabaseRepository.GetSavedSessionsAsync();

        // Assert
        Assert.Null(loaded);
        Assert.DoesNotContain(tournament.SessionName, sessions);
    }

    [Fact]
    public async Task ChampionshipWithOddPlayers_SavedMidRound1_ResumesAndAdvancesByeWinnerToFinals()
    {
        // Arrange: 3 players -> Charlie vs BYE (auto-resolved), David vs Eve (pending)
        var playerNames = new List<string> { "Charlie", "David", "Eve" };
        var tournament = TournamentEngine.Create(playerNames, TournamentMode.Championship, defaultRounds: 3);
        tournament.SessionName = $"ResumeChampBye_{Guid.NewGuid():N}";

        // Save mid-Round 1 before David vs Eve is played
        await DatabaseRepository.SaveTournamentStateAsync(tournament);

        // Act: Resume session from DB, finish Round 1, commit, and advance to Finals
        var loaded = await DatabaseRepository.LoadTournamentStateAsync(tournament.SessionName);
        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.Cycles[0].Matches.Count);

        var davidVsEve = loaded.Cycles[0].Matches[1];
        davidVsEve.WinnerId = 1; // David wins
        bool round1Committed = TournamentEngine.CommitCurrentCycle(loaded);

        // Assert Round 2 (Finals): Charlie vs David
        Assert.True(round1Committed);
        Assert.False(loaded.IsFinished);
        Assert.Equal(2, loaded.Cycles.Count);
        Assert.Single(loaded.Cycles[1].Matches);

        var finals = loaded.Cycles[1].Matches[0];
        var finalNames = new List<string> { finals.Player1.Name, finals.Player2.Name };
        Assert.Contains("Charlie", finalNames);
        Assert.Contains("David", finalNames);

        // Finish Finals and commit
        finals.WinnerId = 1;
        TournamentEngine.CommitCurrentCycle(loaded);
        Assert.True(loaded.IsFinished);
    }

    [Fact]
    public async Task PurgeUserCompletelyAsync_RecalculatesOpponentStats_AndUnassignsProfile()
    {
        // Arrange: 3 players Endless session with 1 completed cycle
        string suffix = Guid.NewGuid().ToString("N")[..6];
        string aliceName = $"Alice_{suffix}";
        string bobName = $"Bob_{suffix}";
        string charlieName = $"Charlie_{suffix}";

        var tournament = TournamentEngine.Create(new List<string> { aliceName, bobName, charlieName }, TournamentMode.Endless);
        tournament.SessionName = $"PurgeRecalc_{suffix}";

        foreach (var m in tournament.Cycles[0].Matches)
        {
            // Alice beats Bob, Alice beats Charlie, Bob beats Charlie
            if (m.Player1.Name == aliceName || m.Player2.Name == aliceName)
            {
                m.WinnerId = m.Player1.Name == aliceName ? 1 : 2;
            }
            else
            {
                m.WinnerId = m.Player1.Name == bobName ? 1 : 2;
            }
            m.Character1 = "Jin";
            m.Character2 = "Kazuya";
        }

        TournamentEngine.CommitCurrentCycle(tournament);
        await DatabaseRepository.SaveTournamentStateAsync(tournament);

        ProfileManager.AssignPlayer(aliceName);
        Assert.Equal(aliceName, ProfileManager.GetAssignedPlayerName());

        // Act: Purge Alice completely
        await DatabaseRepository.PurgeUserCompletelyAsync(aliceName);

        // Assert: Profile unassigned, Bob & Charlie stats reflect only their match (Bob beat Charlie)
        Assert.Null(ProfileManager.GetAssignedPlayerName());

        var reloaded = await DatabaseRepository.LoadTournamentStateAsync(tournament.SessionName);
        Assert.NotNull(reloaded);
        Assert.Equal(2, reloaded.Players.Count);

        var bob = reloaded.Players.Find(p => p.Name == bobName);
        var charlie = reloaded.Players.Find(p => p.Name == charlieName);
        Assert.NotNull(bob);
        Assert.NotNull(charlie);

        Assert.Equal(1, bob.TotalMatches);
        Assert.Equal(1, bob.TotalWins);
        Assert.Equal(0, bob.TotalLosses);

        Assert.Equal(1, charlie.TotalMatches);
        Assert.Equal(1, charlie.TotalLosses);
        Assert.Equal(0, charlie.TotalWins);
    }
}
