using System;
using System.Collections.Generic;
using System.Linq;

namespace FightingTournament.Models;

public enum TournamentMode
{
    Endless,
    Championship
}

public enum EndlessPairingMode
{
    Mixed,      // Fair Berger Circle Scheduling (Interleaved rest)
    Sequential, // Classic P1 vs all, P2 vs all
    Random      // Shuffled match order
}

public class Tournament
{
    public List<Player> Players { get; } = new();
    public List<Cycle> Cycles { get; } = new();

    public string SelectedGame { get; set; } = "Tekken 8";
    public string SessionName { get; set; } = string.Empty;

    public int CurrentCycleIndex { get; set; }
    public TournamentMode Mode { get; set; } = TournamentMode.Endless;
    public EndlessPairingMode PairingMode { get; set; } = EndlessPairingMode.Mixed;
    public int DefaultRounds { get; set; } = 3;

    public Cycle? CurrentCycle =>
        CurrentCycleIndex < Cycles.Count ? Cycles[CurrentCycleIndex] : null;

    public bool IsFinished
    {
        get
        {
            if (Mode == TournamentMode.Championship)
            {
                int realActiveCount = Players.Count(p => !p.IsEliminated
                    && !p.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase));

                return realActiveCount <= 1
                    && Cycles.Count > 0
                    && CurrentCycleIndex >= Cycles.Count;
            }
            return Cycles.Count == 0;
        }
    }

    /// <summary>
    /// Creates a deep copy of the tournament state safe for concurrent background persistence.
    /// </summary>
    public Tournament CreateSnapshot()
    {
        var snapshot = new Tournament
        {
            SelectedGame = SelectedGame,
            SessionName = SessionName,
            CurrentCycleIndex = CurrentCycleIndex,
            Mode = Mode,
            PairingMode = PairingMode,
            DefaultRounds = DefaultRounds
        };

        var playerMap = new Dictionary<Player, Player>();
        foreach (var p in Players)
        {
            var clone = new Player
            {
                Name = p.Name,
                IsEliminated = p.IsEliminated
            };
            clone.LoadPersistedStats(
                p.TotalWins,
                p.TotalLosses,
                p.TotalMatches,
                new Dictionary<string, int>(p.CharacterPicks, StringComparer.OrdinalIgnoreCase));
            playerMap[p] = clone;
            snapshot.Players.Add(clone);
        }

        foreach (var c in Cycles)
        {
            var cycleClone = new Cycle(c.Number)
            {
                PairingMode = c.PairingMode
            };
            foreach (var m in c.Matches)
            {
                if (!playerMap.TryGetValue(m.Player1, out var p1Clone))
                {
                    p1Clone = new Player { Name = m.Player1.Name, IsEliminated = m.Player1.IsEliminated };
                    playerMap[m.Player1] = p1Clone;
                }
                if (!playerMap.TryGetValue(m.Player2, out var p2Clone))
                {
                    p2Clone = new Player { Name = m.Player2.Name, IsEliminated = m.Player2.IsEliminated };
                    playerMap[m.Player2] = p2Clone;
                }

                cycleClone.Matches.Add(new Match(p1Clone, p2Clone)
                {
                    WinnerId = m.WinnerId,
                    Character1 = m.Character1,
                    Character2 = m.Character2,
                    Rounds = m.Rounds,
                    SubRound = m.SubRound
                });
            }
            snapshot.Cycles.Add(cycleClone);
        }

        return snapshot;
    }
}
