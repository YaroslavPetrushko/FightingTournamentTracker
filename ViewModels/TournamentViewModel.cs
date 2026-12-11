using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using FightingTournament.Models;
using FightingTournament.Services;

namespace FightingTournament.ViewModels;

public class TournamentViewModel : BaseViewModel, IDisposable
{
    private readonly Tournament _tournament;
    private readonly Action _onNewTournament;

    // ── Collections ──────────────────────────────────────────────────

    public ObservableCollection<CycleInfoViewModel> CycleSchedule { get; } = new();
    public ObservableCollection<MatchRowViewModel> CurrentMatches { get; } = new();
    public ObservableCollection<PlayerStatsViewModel> Standings { get; } = new();

    // ── Bracket View tracking ────────────────────────────────────────

    private bool _showBracket;
    public bool ShowBracket
    {
        get => _showBracket;
        set => Set(ref _showBracket, value);
    }

    public bool ShowBracketToggleVisible => _tournament.Mode == TournamentMode.Championship;

    public bool IsPairingSelectorVisible => _tournament.Mode == TournamentMode.Endless && !_tournament.IsFinished;

    public bool IsPairingSelectorEnabled =>
        _tournament.Mode == TournamentMode.Endless &&
        !_tournament.IsFinished &&
        SelectedCycleIndex == _tournament.CurrentCycleIndex;

    public EndlessPairingMode ActivePairingMode =>
        (SelectedCycleIndex >= 0 && SelectedCycleIndex < _tournament.Cycles.Count)
            ? _tournament.Cycles[SelectedCycleIndex].PairingMode
            : _tournament.PairingMode;

    public EndlessPairingMode PairingMode
    {
        get => ActivePairingMode;
        set
        {
            if (_tournament.PairingMode != value && IsPairingSelectorEnabled)
            {
                _tournament.PairingMode = value;
                if (_tournament.CurrentCycle != null)
                {
                    _tournament.CurrentCycle.PairingMode = value;
                    TournamentEngine.ReorderUnplayedMatches(_tournament, _tournament.CurrentCycle, value);
                    LoadCurrentCycleMatches();
                }

                OnPropertyChanged();
                OnPropertyChanged(nameof(ActivePairingMode));
                OnPropertyChanged(nameof(IsPairingMixed));
                OnPropertyChanged(nameof(IsPairingClassic));
                OnPropertyChanged(nameof(IsPairingRandom));

                QueueSaveTournamentState();
            }
        }
    }

    public bool IsPairingMixed
    {
        get => ActivePairingMode == EndlessPairingMode.Mixed;
        set { if (value) PairingMode = EndlessPairingMode.Mixed; }
    }

    public bool IsPairingClassic
    {
        get => ActivePairingMode == EndlessPairingMode.Sequential;
        set { if (value) PairingMode = EndlessPairingMode.Sequential; }
    }

    public bool IsPairingRandom
    {
        get => ActivePairingMode == EndlessPairingMode.Random;
        set { if (value) PairingMode = EndlessPairingMode.Random; }
    }

    public string? AssignedPlayerName => ProfileManager.GetAssignedPlayerName();

    public bool IsFinished => _tournament.IsFinished;

    public string WinnerName
    {
        get
        {
            if (!_tournament.IsFinished) return string.Empty;
            var winner = _tournament.Players.FirstOrDefault(p => !p.IsEliminated && !p.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase));
            return winner?.Name ?? string.Empty;
        }
    }

    // ── Selected Cycle tracking ──────────────────────────────────────

    private int _selectedCycleIndex;
    public int SelectedCycleIndex
    {
        get => _selectedCycleIndex;
        set
        {
            if (Set(ref _selectedCycleIndex, value))
            {
                OnPropertyChanged(nameof(CycleHeader));
                OnPropertyChanged(nameof(SaveButtonText));
                OnPropertyChanged(nameof(IsFinished));
                OnPropertyChanged(nameof(WinnerName));
                OnPropertyChanged(nameof(CanAddPlayerMidTournament));
                OnPropertyChanged(nameof(IsPairingSelectorVisible));
                OnPropertyChanged(nameof(IsPairingSelectorEnabled));
                OnPropertyChanged(nameof(ActivePairingMode));
                OnPropertyChanged(nameof(IsPairingMixed));
                OnPropertyChanged(nameof(IsPairingClassic));
                OnPropertyChanged(nameof(IsPairingRandom));
                RefreshScheduleSidebar();
                LoadCurrentCycleMatches();
            }
        }
    }

    public string SaveButtonText =>
        SelectedCycleIndex == _tournament.CurrentCycleIndex

            ? LocalizationManager.GetString("Loc_TviewSaveNextBtn")

            : LocalizationManager.GetString("Loc_TviewSaveChangesBtn");

    // ── Header ───────────────────────────────────────────────────────

    public string CycleHeader
    {
        get
        {
            if (SelectedCycleIndex != _tournament.CurrentCycleIndex)
            {
                return string.Format(LocalizationManager.GetString("Loc_TviewEditingCycle"), SelectedCycleIndex + 1);
            }
            return string.Format(LocalizationManager.GetString("Loc_TviewCycleHeader"),

                _tournament.CurrentCycleIndex + 1,

                ActiveCount(),

                _tournament.CurrentCycle?.Matches.Count ?? 0);
        }
    }

    private int ActiveCount() =>
        _tournament.Players.Count(p => !p.IsEliminated &&
            !p.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase));

    // ── Status ───────────────────────────────────────────────────────

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    // ── Mid-Tournament Add Player ──────────────────────────────────────

    private bool _isAddingPlayer;
    public bool IsAddingPlayer
    {
        get => _isAddingPlayer;
        set => Set(ref _isAddingPlayer, value);
    }

    private string _newPlayerName = string.Empty;
    public string NewPlayerName
    {
        get => _newPlayerName;
        set => Set(ref _newPlayerName, value);
    }

    public bool CanAddPlayerMidTournament => _tournament.Mode == TournamentMode.Endless && !_tournament.IsFinished;

    // ── Commands ─────────────────────────────────────────────────────

    public ICommand CommitCycleCommand { get; }
    public ICommand NewTournamentCommand { get; }
    public ICommand SelectCycleCommand { get; }
    public ICommand ShowAddPlayerCommand { get; }
    public ICommand ShowUserProfileCommand { get; }
    public ICommand SaveNewPlayerCommand { get; }
    public ICommand CancelAddPlayerCommand { get; }
    public ICommand ExportStandingsPngCommand { get; }
    public ICommand ExportBracketPngCommand { get; }

    // ── Constructor ──────────────────────────────────────────────────

    public TournamentViewModel(Tournament tournament, Action onNewTournament)
    {
        _tournament = tournament;
        _onNewTournament = onNewTournament;
        _selectedCycleIndex = tournament.CurrentCycleIndex;

        CommitCycleCommand = new RelayCommand(CommitCycle);
        NewTournamentCommand = new RelayCommand(() =>
        {
            try
            {
                FlushPendingSave();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Save on navigation error: {ex.Message}");
            }

            ProfileManager.ProfileChanged -= OnProfileChanged;
            onNewTournament();
        });
        SelectCycleCommand = new RelayCommand(p =>
        {
            if (p is CycleInfoViewModel vm) SelectCycle(vm);
        });
        ShowAddPlayerCommand = new RelayCommand(ShowAddPlayer);
        ShowUserProfileCommand = new RelayCommand(p =>
        {
            if (p is string nickname)
            {
                ShowUserProfile(nickname);
            }
        });
        SaveNewPlayerCommand = new RelayCommand(SaveNewPlayer);
        CancelAddPlayerCommand = new RelayCommand(CancelAddPlayer);
        ExportStandingsPngCommand = new RelayCommand(ExportStandingsPng);
        ExportBracketPngCommand = new RelayCommand(ExportBracketPng);

        BuildStandings();
        RefreshScheduleSidebar();
        LoadCurrentCycleMatches();

        ProfileManager.ProfileChanged += OnProfileChanged;

        QueueSaveTournamentState();
    }

    private void OnProfileChanged()
    {
        OnPropertyChanged(nameof(AssignedPlayerName));
        foreach (var vm in Standings)
        {
            vm.NotifyIsMeChanged();
        }
        foreach (var vm in CurrentMatches)
        {
            vm.NotifyIsMeChanged();
        }
    }

    // ── Build helpers ─────────────────────────────────────────────────

    private int GetEliminationCycle(Player player)
    {
        if (player.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase)) return 0;
        if (!player.IsEliminated) return int.MaxValue; // Still active!

        // Find the cycle index where they lost
        for (int i = _tournament.Cycles.Count - 1; i >= 0; i--)
        {
            var cycle = _tournament.Cycles[i];
            var lostMatch = cycle.Matches.FirstOrDefault(m => m.IsCompleted && m.WinnerId.HasValue &&

                ((m.WinnerId == 1 && m.Player2 == player) || (m.WinnerId == 2 && m.Player1 == player)));
            if (lostMatch != null)
            {
                return i + 1; // 1-based cycle index
            }
        }
        return 0; // Pre-eliminated or BYE
    }

    private List<PlayerStatsViewModel> SortStandingsList(List<PlayerStatsViewModel> list)
    {
        if (_tournament.Mode == TournamentMode.Championship)
        {
            return list
                .OrderBy(s => s.PlayerModel.IsEliminated ? 1 : 0) // Active first
                .ThenByDescending(s => GetEliminationCycle(s.PlayerModel)) // Eliminated later = higher rank
                .ThenByDescending(s => s.Wins)
                .ThenByDescending(s => s.Matches)
                .ThenBy(s => s.Name)
                .ToList();
        }
        else
        {
            return list
                .OrderByDescending(s => s.Wins)
                .ThenByDescending(s => s.Matches)
                .ThenBy(s => s.Name)
                .ToList();
        }
    }

    private void BuildStandings()
    {
        Standings.Clear();
        var list = new List<PlayerStatsViewModel>();
        foreach (var p in _tournament.Players)
        {
            if (p.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(new PlayerStatsViewModel(p, 1, OnEliminatePlayer));
        }

        var sorted = SortStandingsList(list);
        int rank = 1;
        foreach (var s in sorted)
        {
            s.Rank = rank++;
            Standings.Add(s);
        }
    }

    private void RefreshScheduleSidebar()
    {
        CycleSchedule.Clear();
        int currentActive = _tournament.CurrentCycleIndex;

        for (int i = 0; i < _tournament.Cycles.Count; i++)
        {
            CycleSchedule.Add(new CycleInfoViewModel(
                _tournament.Cycles[i],
                isCurrent: i == SelectedCycleIndex,
                isCompleted: i < currentActive));
        }
    }

    private void LoadCurrentCycleMatches()
    {
        CurrentMatches.Clear();

        if (SelectedCycleIndex >= 0 && SelectedCycleIndex < _tournament.Cycles.Count)
        {
            var cycle = _tournament.Cycles[SelectedCycleIndex];

            // Pre-fetch custom characters once for all matches in cycle to prevent N+1 DB calls
            List<string> customChars;
            try
            {
                customChars = DatabaseRepository.GetCustomCharacters(_tournament.SelectedGame);
            }
            catch
            {
                customChars = new List<string>();
            }

            // Calculate accumulated sub-rounds from all preceding cycles for continuous round numbering
            int accumulatedSubRounds = 0;
            if (_tournament.Mode == TournamentMode.Endless)
            {
                for (int i = 0; i < SelectedCycleIndex; i++)
                {
                    var prevCycle = _tournament.Cycles[i];
                    int maxSubRound = prevCycle.Matches.Select(m => m.SubRound).DefaultIfEmpty(1).Max();
                    accumulatedSubRounds += maxSubRound;
                }
            }

            int lastSubRound = -1;
            foreach (var m in cycle.Matches)
            {
                // Skip matches where either player is a virtual BYE player
                if (m.Player1.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase) ||
                    m.Player2.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var matchVm = new MatchRowViewModel(m, _tournament.SelectedGame, _tournament.Mode, customChars);
                if (_tournament.Mode == TournamentMode.Endless && m.SubRound != lastSubRound)
                {
                    matchVm.ShowSubRoundHeader = true;
                    matchVm.DisplaySubRoundNumber = accumulatedSubRounds + m.SubRound;
                    lastSubRound = m.SubRound;
                }
                CurrentMatches.Add(matchVm);
            }
        }
    }


    // ── Commit ───────────────────────────────────────────────────────

    private void LearnCharactersFromCycle(Cycle cycle)
    {
        if (cycle == null) return;
        string game = _tournament.SelectedGame;
        var predefined = GameDatabase.Games.TryGetValue(game, out var list)
            ? new HashSet<string>(list, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        char[] separators = new char[] { ';', '/', '\\' };

        foreach (var m in cycle.Matches)
        {
            if (!string.IsNullOrWhiteSpace(m.Character1))
            {
                string[] parts = m.Character1.Split(separators, StringSplitOptions.RemoveEmptyEntries);
                foreach (var part in parts)
                {
                    string c = part.Trim();
                    if (!string.IsNullOrWhiteSpace(c) && !predefined.Contains(c))
                    {
                        try { DatabaseRepository.SaveCustomCharacter(game, c); } catch { }
                    }
                }
            }
            if (!string.IsNullOrWhiteSpace(m.Character2))
            {
                string[] parts = m.Character2.Split(separators, StringSplitOptions.RemoveEmptyEntries);
                foreach (var part in parts)
                {
                    string c = part.Trim();
                    if (!string.IsNullOrWhiteSpace(c) && !predefined.Contains(c))
                    {
                        try { DatabaseRepository.SaveCustomCharacter(game, c); } catch { }
                    }
                }
            }
        }
    }

    private void CommitCycle()
    {
        if (CurrentMatches.Any(m => !m.IsCompleted))
        {
            StatusMessage = LocalizationManager.GetString("Loc_TValCycleIncomplete");
            return;
        }

        // Check if we are editing a past cycle
        if (SelectedCycleIndex < _tournament.CurrentCycleIndex)
        {
            int editedNumber = SelectedCycleIndex + 1;

            // 1. Recalculate all players' statistics from scratch
            var eliminationStates = _tournament.Players.ToDictionary(p => p.Name, p => p.IsEliminated, StringComparer.OrdinalIgnoreCase);

            foreach (var p in _tournament.Players)
            {
                p.Reset();
                if (eliminationStates.TryGetValue(p.Name, out bool isElim))
                {
                    p.IsEliminated = isElim;
                }
            }

            // Re-record matches for all committed cycles (exclude uncommitted active cycle)
            for (int i = 0; i < _tournament.CurrentCycleIndex && i < _tournament.Cycles.Count; i++)
            {
                var cycle = _tournament.Cycles[i];
                foreach (var m in cycle.Matches)
                {
                    if (m.IsCompleted &&
                        !m.Player1.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase) &&
                        !m.Player2.Name.Equals("BYE", StringComparison.OrdinalIgnoreCase))
                    {
                        bool p1Won = m.WinnerId == 1;
                        m.Player1.RecordResult(p1Won, m.Character1);
                        m.Player2.RecordResult(!p1Won, m.Character2);
                    }
                }
            }

            // Learn custom characters from the edited cycle
            LearnCharactersFromCycle(_tournament.Cycles[SelectedCycleIndex]);

            // 2. Refresh Standings view models + re-sort
            foreach (var s in Standings) s.Refresh();

            var sorted = SortStandingsList(Standings.ToList());

            Standings.Clear();
            int rank = 1;
            foreach (var s in sorted) { s.Rank = rank++; Standings.Add(s); }

            QueueSaveTournamentState();
            StatusMessage = string.Format(LocalizationManager.GetString("Loc_TValHistoricalCycleSavedDb"), editedNumber);

            // Return to active cycle
            SelectedCycleIndex = _tournament.CurrentCycleIndex;
            RefreshScheduleSidebar();
            return;
        }

        // Standard active cycle commit flow
        int savedNumber = _tournament.CurrentCycleIndex + 1;

        // Learn custom characters from the active cycle before committing it
        var activeCycle = _tournament.CurrentCycle;
        if (activeCycle != null)
        {
            LearnCharactersFromCycle(activeCycle);
        }

        if (!TournamentEngine.CommitCurrentCycle(_tournament))
        {
            StatusMessage = "⚠  Could not save cycle — check results.";
            return;
        }

        // Refresh standings + re-sort
        foreach (var s in Standings) s.Refresh();

        var sortedActive = SortStandingsList(Standings.ToList());

        Standings.Clear();
        int rankActive = 1;
        foreach (var s in sortedActive) { s.Rank = rankActive++; Standings.Add(s); }

        SelectedCycleIndex = _tournament.CurrentCycleIndex; // Keep synced

        QueueSaveTournamentState();
        StatusMessage = string.Format(LocalizationManager.GetString("Loc_TValCycleSavedSuccessDb"), savedNumber, _tournament.CurrentCycleIndex + 1);
    }

    private void SelectCycle(CycleInfoViewModel cycleVm)
    {
        if (cycleVm is null) return;

        int index = _tournament.Cycles.IndexOf(cycleVm.CycleModel);

        // Championship bracket cannot be safely re-edited — structure depends on prior winners
        if (_tournament.Mode == TournamentMode.Championship && index < _tournament.CurrentCycleIndex)
        {
            StatusMessage = LocalizationManager.GetString("Loc_TValNoHistoricalEditChampionship");
            return;
        }

        if (index >= 0 && index <= _tournament.CurrentCycleIndex)
        {
            QueueSaveTournamentState();

            SelectedCycleIndex = index;
            StatusMessage = string.Format(LocalizationManager.GetString("Loc_TValEditingStatus"), index + 1, SaveButtonText);
        }
    }

    // ── Eliminate ────────────────────────────────────────────────────

    private void OnEliminatePlayer(Player player)
    {
        if (ActiveCount() <= 2)
        {
            StatusMessage = LocalizationManager.GetString("Loc_TValCannotEliminateLimit");
            return;
        }

        var result = MessageBox.Show(
            string.Format(LocalizationManager.GetString("Loc_TValEliminatePlayerConfirm"), player.Name),
            LocalizationManager.GetString("Loc_TValEliminatePlayerTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes) return;

        TournamentEngine.EliminatePlayer(_tournament, player);

        // Refresh match list (unplayed matches removed)
        LoadCurrentCycleMatches();

        // Mark row as eliminated in standings
        var statsVm = Standings.FirstOrDefault(s => s.PlayerModel == player);
        if (statsVm is not null) statsVm.IsEliminated = true;

        QueueSaveTournamentState();
        StatusMessage = string.Format(LocalizationManager.GetString("Loc_TValEliminateSuccessDb"), player.Name, ActiveCount());

        OnPropertyChanged(nameof(CycleHeader));
        OnPropertyChanged(nameof(IsFinished));
        OnPropertyChanged(nameof(WinnerName));
        OnPropertyChanged(nameof(CanAddPlayerMidTournament));
    }

    // ── Add Player Mid-Tournament Handlers ───────────────────────────

    private void ShowAddPlayer()
    {
        NewPlayerName = string.Empty;
        IsAddingPlayer = true;
    }

    private void CancelAddPlayer()
    {
        NewPlayerName = string.Empty;
        IsAddingPlayer = false;
    }

    private void SaveNewPlayer()
    {
        string name = NewPlayerName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            StatusMessage = LocalizationManager.GetString("Loc_ValPlayerNameEmpty");
            return;
        }

        if (name.Equals("BYE", StringComparison.OrdinalIgnoreCase))
        {
            StatusMessage = LocalizationManager.GetString("Loc_TValReservedKeywordBye");
            return;
        }

        if (name.Contains(',', StringComparison.Ordinal))
        {
            StatusMessage = LocalizationManager.GetString("Loc_ValNoCommas");
            return;
        }

        // Check if player with the same name already exists
        if (_tournament.Players.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            StatusMessage = string.Format(LocalizationManager.GetString("Loc_TValActiveAddAlreadyInTournament"), name);
            return;
        }

        // Add player to the tournament
        var newPlayer = new Player { Name = name };
        _tournament.Players.Add(newPlayer);

        // Rebuild standings and refresh notifications
        BuildStandings();
        OnPropertyChanged(nameof(CycleHeader));
        OnPropertyChanged(nameof(IsFinished));
        OnPropertyChanged(nameof(WinnerName));

        QueueSaveTournamentState();
        StatusMessage = string.Format(LocalizationManager.GetString("Loc_TValActiveAddSuccess"), name);

        IsAddingPlayer = false;
        NewPlayerName = string.Empty;
    }

    private void ExportStandingsPng(object? parameter)
    {
        if (parameter is FrameworkElement element)
        {
            var saveFileDialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PNG Image (*.png)|*.png",
                Title = "Export Standings Leaderboard as PNG",
                FileName = $"Standings_{SanitizeFileName(_tournament.SessionName)}.png"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                try
                {
                    PngExporter.Export(element, saveFileDialog.FileName);
                    MessageBox.Show($"Standings successfully exported to:\n{saveFileDialog.FileName}", "Export Succeeded", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Could not export standings:\n{ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        else
        {
            MessageBox.Show("Could not locate the standings component to export.", "Export Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExportBracketPng(object? parameter)
    {
        if (parameter is FrameworkElement element)
        {
            var saveFileDialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PNG Image (*.png)|*.png",
                Title = "Export Tournament Bracket as PNG",
                FileName = $"Bracket_{SanitizeFileName(_tournament.SessionName)}.png"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                try
                {
                    PngExporter.Export(element, saveFileDialog.FileName);
                    MessageBox.Show($"Bracket successfully exported to:\n{saveFileDialog.FileName}", "Export Succeeded", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Could not export bracket:\n{ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        else
        {
            MessageBox.Show("Could not locate the bracket component to export.", "Export Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Tournament";

        string sanitized = name.Replace(' ', '_').Replace('-', '_').Replace('.', '_');
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            sanitized = sanitized.Replace(invalid, '_');
        }
        return sanitized;
    }

    private void QueueSaveTournamentState()
    {
        if (string.IsNullOrWhiteSpace(_tournament.SessionName)) return;

        var snapshot = _tournament.CreateSnapshot();
        _ = Task.Run(async () =>
        {
            try
            {
                await DatabaseRepository.SaveTournamentStateAsync(snapshot).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Background save error: {ex.Message}");
                if (Application.Current?.Dispatcher is { } dispatcher)
                {
                    _ = dispatcher.InvokeAsync(() =>
                        StatusMessage = $"⚠  Database save failed: {ex.Message}");
                }
            }
        });
    }

    public void FlushPendingSave()
    {
        if (string.IsNullOrWhiteSpace(_tournament.SessionName)) return;
        DatabaseRepository.SaveTournamentState(_tournament);
    }

    private void ShowUserProfile(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname) || nickname.Equals("BYE", StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            var profile = DatabaseRepository.GetUserProfile(nickname);
            var window = new Views.UserProfileWindow(profile, isTournamentActive: true);
            window.Owner = System.Windows.Application.Current.MainWindow;
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not load user profile:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void Dispose()
    {
        ProfileManager.ProfileChanged -= OnProfileChanged;
        GC.SuppressFinalize(this);
    }
}
