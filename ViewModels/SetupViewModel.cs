using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Windows.Input;
using FightingTournament.Models;
using FightingTournament.Services;

namespace FightingTournament.ViewModels;

public class SetupViewModel : BaseViewModel, IDisposable
{
    // Raised when the user clicks START and validation passes.
    public event Action<Tournament>? TournamentStarted;

    // ── Game selection ───────────────────────────────────────────────

    public ObservableCollection<string> AvailableGames { get; } = new();

    private string _selectedGame = "Tekken 8";
    public string SelectedGame
    {
        get => _selectedGame;
        set
        {
            if (Set(ref _selectedGame, value))
            {
                UpdateDefaultSessionName();
            }
        }
    }

    private string _sessionName = string.Empty;
    public string SessionName
    {
        get => _sessionName;
        set => Set(ref _sessionName, value);
    }

    // ── Mode selection ───────────────────────────────────────────────

    private TournamentMode _selectedMode = TournamentMode.Endless;
    public TournamentMode SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (Set(ref _selectedMode, value))
            {
                OnPropertyChanged(nameof(IsEndlessModeSelected));
                OnPropertyChanged(nameof(IsChampionshipModeSelected));
                UpdateDefaultSessionName();
            }
        }
    }

    public bool IsEndlessModeSelected
    {
        get => SelectedMode == TournamentMode.Endless;
        set { if (value) SelectedMode = TournamentMode.Endless; }
    }

    public bool IsChampionshipModeSelected
    {
        get => SelectedMode == TournamentMode.Championship;
        set { if (value) SelectedMode = TournamentMode.Championship; }
    }

    // ── Default Rounds ───────────────────────────────────────────────

    public ObservableCollection<int> AvailableRoundsList { get; } = new() { 2, 3, 4, 5 };

    private int _selectedRounds = 3;
    public int SelectedRounds
    {
        get => _selectedRounds;
        set => Set(ref _selectedRounds, value);
    }

    // ── User Presets ──────────────────────────────────────────────────

    public ObservableCollection<UserPreset> UserPresets { get; } = new();

    private UserPreset? _selectedUserPreset;
    public UserPreset? SelectedUserPreset
    {
        get => _selectedUserPreset;
        set
        {
            if (Set(ref _selectedUserPreset, value))
            {
                if (value != null)
                {
                    // NOTE: Instantly loading the preset on selection is the intended UX flow 
                    // for rapid bracket/setup configuration.
                    LoadPreset(value);
                }
            }
        }
    }

    private string _newPresetName = string.Empty;
    public string NewPresetName
    {
        get => _newPresetName;
        set => Set(ref _newPresetName, value);
    }

    // ── Saved sessions ───────────────────────────────────────────────

    public ObservableCollection<string> SavedSessions { get; } = new();

    private string? _selectedSavedSession;
    public string? SelectedSavedSession
    {
        get => _selectedSavedSession;
        set => Set(ref _selectedSavedSession, value);
    }

    // ── Registered players ───────────────────────────────────────────

    public ObservableCollection<string> RegisteredUsers { get; } = new();



    public string? AssignedPlayerName => ProfileManager.GetAssignedPlayerName();



    // ── Player count ─────────────────────────────────────────────────

    private int _playerCount = 4;
    public int PlayerCount
    {
        get => _playerCount;
        set
        {
            int clamped = Math.Clamp(value, 2, 16);
            if (!Set(ref _playerCount, clamped)) return;
            SyncPlayerEntries();
        }
    }

    public ObservableCollection<PlayerNameEntry> PlayerEntries { get; } = new();

    // ── Validation message ───────────────────────────────────────────

    private string _validationMessage = string.Empty;
    public string ValidationMessage
    {
        get => _validationMessage;
        private set => Set(ref _validationMessage, value);
    }

    // ── Commands ─────────────────────────────────────────────────────

    public ICommand IncrementCommand { get; }
    public ICommand DecrementCommand { get; }
    public ICommand StartCommand { get; }
    public ICommand ResumeCommand { get; }
    public ICommand DeleteSessionCommand { get; }
    public ICommand AddPlayerCommand { get; }
    public ICommand SavePresetCommand { get; }
    public ICommand DeletePresetCommand { get; }
    public ICommand DeleteRegisteredPlayerCommand { get; }
    public ICommand ShowUserProfileCommand { get; }

    public SetupViewModel()
    {
        IncrementCommand = new RelayCommand(() => PlayerCount++);
        DecrementCommand = new RelayCommand(() => PlayerCount--);
        StartCommand = new RelayCommand(StartTournament);
        ResumeCommand = new RelayCommand(ResumeTournament);
        DeleteSessionCommand = new RelayCommand(DeleteSession);
        AddPlayerCommand = new RelayCommand(p =>
        {
            if (p is string nickname)
            {
                AddPlayer(nickname);
            }
        });
        SavePresetCommand = new RelayCommand(SavePreset);
        DeletePresetCommand = new RelayCommand(DeletePreset);
        DeleteRegisteredPlayerCommand = new RelayCommand(p =>
        {
            if (p is string nickname)
            {
                DeleteRegisteredPlayer(nickname);
            }
        });
        ShowUserProfileCommand = new RelayCommand(p =>
        {
            if (p is string nickname)
            {
                ShowUserProfile(nickname);
            }
        });

        SyncPlayerEntries();
        RefreshSavedSessions();
        RefreshRegisteredUsers();
        RefreshAvailableGames();
        RefreshUserPresets();
        UpdateDefaultSessionName();

        ProfileManager.ProfileChanged += OnProfileChanged;

    }



    private void OnProfileChanged()

    {

        OnPropertyChanged(nameof(AssignedPlayerName));

    }



    // ── Helpers ──────────────────────────────────────────────────────

    private void RefreshAvailableGames()
    {
        AvailableGames.Clear();

        // Build sorted list of games excluding the "Custom (Any/Blank)" option to prevent it from sorting mid-list
        var games = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in GameDatabase.Games.Keys)
        {
            if (!key.Equals("Custom (Any/Blank)", StringComparison.OrdinalIgnoreCase))
            {
                games.Add(key);
            }
        }

        try
        {
            var customGames = DatabaseRepository.GetCustomGames();
            foreach (var g in customGames)
            {
                if (!g.Equals("Custom (Any/Blank)", StringComparison.OrdinalIgnoreCase))
                {
                    games.Add(g);
                }
            }
        }
        catch { }

        foreach (var g in games)
        {
            AvailableGames.Add(g);
        }

        // Always place "Custom (Any/Blank)" at the very end of the list for clean UX
        AvailableGames.Add("Custom (Any/Blank)");
    }

    public void RefreshUserPresets()
    {
        UserPresets.Clear();
        try
        {
            var presets = DatabaseRepository.GetUserPresets();
            foreach (var p in presets)
            {
                UserPresets.Add(p);
            }
        }
        catch (Exception ex)
        {
            ValidationMessage = $"⚠  Could not query presets: {ex.Message}";
        }
    }

    private void SavePreset()
    {
        if (string.IsNullOrWhiteSpace(NewPresetName))
        {
            ValidationMessage = LocalizationManager.GetString("Loc_ValPresetNameEmpty");
            return;
        }

        var names = PlayerEntries.Select(e => e.Name.Trim()).ToList();
        if (!ValidatePlayerNames(names, out string validationError))
        {
            ValidationMessage = validationError;
            return;
        }

        var preset = new UserPreset
        {
            PresetName = NewPresetName.Trim(),
            DefaultGame = SelectedGame,
            DefaultMode = SelectedMode.ToString(),
            DefaultRounds = SelectedRounds,
            PlayerCount = PlayerCount,
            PlayerNames = JsonSerializer.Serialize(names)
        };

        try
        {
            DatabaseRepository.SaveUserPreset(preset);
            NewPresetName = string.Empty;
            RefreshUserPresets();
            ValidationMessage = string.Format(LocalizationManager.GetString("Loc_ValPresetSaved"), preset.PresetName);
        }
        catch (Exception ex)
        {
            ValidationMessage = $"⚠  Could not save preset: {ex.Message}";
        }
    }

    private void DeletePreset()
    {
        if (SelectedUserPreset == null) return;

        var result = System.Windows.MessageBox.Show(
            string.Format(LocalizationManager.GetString("Loc_ValPresetDeleteConfirm"), SelectedUserPreset.PresetName),
            LocalizationManager.GetString("Loc_SetupManagePresets"),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (result != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            DatabaseRepository.DeleteUserPreset(SelectedUserPreset.PresetName);
            RefreshUserPresets();
            SelectedUserPreset = null;
            ValidationMessage = "✓  " + LocalizationManager.GetString("Loc_ValPresetDeleted");
        }
        catch (Exception ex)
        {
            ValidationMessage = $"⚠  Could not delete preset: {ex.Message}";
        }
    }

    private void LoadPreset(UserPreset preset)
    {
        if (preset == null) return;

        // Set SelectedGame
        if (!string.IsNullOrWhiteSpace(preset.DefaultGame))
        {
            if (!AvailableGames.Contains(preset.DefaultGame))
            {
                AvailableGames.Add(preset.DefaultGame);
            }
            SelectedGame = preset.DefaultGame;
        }

        // Set SelectedMode
        if (!string.IsNullOrWhiteSpace(preset.DefaultMode) && Enum.TryParse<TournamentMode>(preset.DefaultMode, out var mode))
        {
            SelectedMode = mode;
        }

        // Set DefaultRounds
        SelectedRounds = preset.DefaultRounds;

        // Set PlayerCount and PlayerEntries
        if (preset.PlayerCount >= 2 && preset.PlayerCount <= 16)
        {
            PlayerCount = preset.PlayerCount;
        }

        if (!string.IsNullOrWhiteSpace(preset.PlayerNames))
        {
            var names = ParsePresetPlayerNames(preset.PlayerNames);
            for (int i = 0; i < PlayerEntries.Count; i++)
            {
                if (i < names.Count)
                {
                    PlayerEntries[i].Name = names[i].Trim();
                }
            }
        }
    }

    private static List<string> ParsePresetPlayerNames(string raw)
    {
        string trimmed = raw.TrimStart();
        if (trimmed.StartsWith('['))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<List<string>>(trimmed);
                if (parsed != null)
                {
                    return parsed;
                }
            }
            catch (JsonException)
            {
                // Fall back to legacy CSV format
            }
        }

        return raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    private static bool ValidatePlayerNames(List<string> names, out string errorMessage)
    {
        if (names.Any(string.IsNullOrWhiteSpace))
        {
            errorMessage = LocalizationManager.GetString("Loc_ValAllPlayerNamesFilled");
            return false;
        }

        if (names.Any(n => n.Equals("BYE", StringComparison.OrdinalIgnoreCase)))
        {
            errorMessage = LocalizationManager.GetString("Loc_TValReservedKeywordBye");
            return false;
        }

        if (names.Any(n => n.Contains(',', StringComparison.Ordinal)))
        {
            errorMessage = LocalizationManager.GetString("Loc_ValNoCommas");
            return false;
        }

        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
        {
            errorMessage = LocalizationManager.GetString("Loc_ValPlayersUnique");
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }

    private void UpdateDefaultSessionName()
    {
        string modeStr = SelectedMode == TournamentMode.Championship ? "Championship" : "Endless";
        string baseName = $"{DateTime.Now:dd.MM.yyyy} - {modeStr} - {SelectedGame}";
        string candidate = baseName;
        int suffix = 2;
        while (SavedSessions.Any(s => s.Equals(candidate, StringComparison.OrdinalIgnoreCase)))
        {
            candidate = $"{baseName} ({suffix++})";
        }
        SessionName = candidate;
    }

    /// Keeps PlayerEntries in sync with PlayerCount without losing typed names.
    private void SyncPlayerEntries()
    {
        while (PlayerEntries.Count < PlayerCount)
            PlayerEntries.Add(new PlayerNameEntry(
                PlayerEntries.Count + 1,
                $"Player {PlayerEntries.Count + 1}"));

        while (PlayerEntries.Count > PlayerCount)
            PlayerEntries.RemoveAt(PlayerEntries.Count - 1);

        // Re-number displayed indices
        for (int i = 0; i < PlayerEntries.Count; i++)
            PlayerEntries[i].Index = i + 1;
    }

    private void StartTournament()
    {
        ValidationMessage = string.Empty;

        var names = PlayerEntries.Select(e => e.Name.Trim()).ToList();

        if (!ValidatePlayerNames(names, out string validationError))
        {
            ValidationMessage = validationError;
            return;
        }

        string session = SessionName.Trim();
        if (string.IsNullOrWhiteSpace(session))
        {
            ValidationMessage = LocalizationManager.GetString("Loc_ValEnterSessionName");
            return;
        }

        if (SavedSessions.Any(s => s.Equals(session, StringComparison.OrdinalIgnoreCase)) &&
            System.Windows.Application.Current != null)
        {
            var overwriteResult = System.Windows.MessageBox.Show(
                string.Format(LocalizationManager.GetString("Loc_ValSessionOverwriteConfirm"), session),
                LocalizationManager.GetString("Loc_ValSessionOverwriteTitle"),
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning);

            if (overwriteResult != System.Windows.MessageBoxResult.Yes)
            {
                return;
            }
        }

        // Save typed game to CustomGames if it is new
        if (!string.IsNullOrWhiteSpace(SelectedGame))
        {
            try
            {
                DatabaseRepository.SaveCustomGame(SelectedGame);
            }
            catch { }
        }

        var tournament = TournamentEngine.Create(names, SelectedMode, SelectedRounds);
        tournament.SelectedGame = SelectedGame;
        tournament.SessionName = session;

        OnTournamentStarted(tournament);

    }

    public void RefreshSavedSessions()
    {
        SavedSessions.Clear();
        try
        {
            var list = DatabaseRepository.GetSavedSessions();
            foreach (var s in list)
            {
                SavedSessions.Add(s);
            }
            if (SavedSessions.Count > 0)
            {
                SelectedSavedSession = SavedSessions[0];
            }
            else
            {
                SelectedSavedSession = null;
            }
        }
        catch (Exception ex)
        {
            ValidationMessage = $"⚠  Could not query saved sessions: {ex.Message}";
        }
    }

    public void RefreshRegisteredUsers()
    {
        RegisteredUsers.Clear();
        try
        {
            var list = DatabaseRepository.GetRegisteredUsers();
            foreach (var u in list)
            {
                RegisteredUsers.Add(u);
            }
        }
        catch (Exception ex)
        {
            ValidationMessage = $"⚠  Could not query registered players: {ex.Message}";
        }
    }

    private void DeleteRegisteredPlayer(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname)) return;

        var result = System.Windows.MessageBox.Show(
            string.Format(LocalizationManager.GetString("Loc_ValConfirmDeleteRegistry"), nickname),
            LocalizationManager.GetString("Loc_Confirm"),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (result == System.Windows.MessageBoxResult.Yes)
        {
            try
            {
                DatabaseRepository.DeleteRegisteredUser(nickname);
                RefreshRegisteredUsers();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Could not delete player:\n{ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }
    }

    private void ShowUserProfile(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname) || nickname.Equals("BYE", StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            var profile = DatabaseRepository.GetUserProfile(nickname);
            var window = new Views.UserProfileWindow(profile, isTournamentActive: false, onDeleted: () =>
            {
                RefreshRegisteredUsers();
            });
            window.Owner = System.Windows.Application.Current.MainWindow;
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Could not load user profile:\n{ex.Message}", "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }

    private bool IsDefaultOrEmpty(string name)
    {
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return true;

        if (name.StartsWith("Player ", StringComparison.OrdinalIgnoreCase))
        {
            string suffix = name.Substring(7);
            if (int.TryParse(suffix, out _))
                return true;
        }
        return false;
    }

    private void AddPlayer(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname)) return;

        bool alreadyExists = PlayerEntries.Any(e => string.Equals(e.Name.Trim(), nickname.Trim(), StringComparison.OrdinalIgnoreCase));
        if (alreadyExists) return;

        var firstDefaultEntry = PlayerEntries.FirstOrDefault(e => IsDefaultOrEmpty(e.Name));
        if (firstDefaultEntry != null)
        {
            firstDefaultEntry.Name = nickname.Trim();
        }
        else
        {
            if (PlayerCount < 16)
            {
                PlayerCount++;
                var newEntry = PlayerEntries.LastOrDefault();
                if (newEntry != null)
                {
                    newEntry.Name = nickname.Trim();
                }
            }
        }
    }

    private void ResumeTournament()
    {
        ValidationMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(SelectedSavedSession))
        {
            ValidationMessage = "⚠  Please select a session to resume.";
            return;
        }

        try
        {
            var tournament = DatabaseRepository.LoadTournamentState(SelectedSavedSession);
            if (tournament is null)
            {
                ValidationMessage = "⚠  Could not load the selected tournament session.";
                return;
            }



            OnTournamentStarted(tournament);

        }
        catch (Exception ex)
        {
            ValidationMessage = $"⚠  Error loading session: {ex.Message}";
        }
    }

    private void DeleteSession()
    {
        ValidationMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(SelectedSavedSession)) return;

        var result = System.Windows.MessageBox.Show(
            string.Format(LocalizationManager.GetString("Loc_ValSessionDeleteConfirm"), SelectedSavedSession),
            LocalizationManager.GetString("Loc_ValSessionDeleteTitle"),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (result != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            DatabaseRepository.DeleteTournamentState(SelectedSavedSession);
            RefreshSavedSessions();
        }
        catch (Exception ex)
        {
            ValidationMessage = $"⚠  Error deleting session: {ex.Message}";
        }
    }



    private void OnTournamentStarted(Tournament tournament)
    {
        ProfileManager.ProfileChanged -= OnProfileChanged;
        TournamentStarted?.Invoke(tournament);
    }

    public void Dispose()
    {
        ProfileManager.ProfileChanged -= OnProfileChanged;
        GC.SuppressFinalize(this);
    }
}
