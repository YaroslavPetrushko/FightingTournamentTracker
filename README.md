# ⚔ Fighting Tournament Tracker

A WPF desktop application for running and scoring local fighting game tournaments.  
Built with **.NET 10 + WPF**, using pure MVVM architecture and dynamic theme design system.

---

## 🚀 Key Features (v1.2.0)

| Core Module               | Key Features & Capabilities                                                                                                                                         | Status |
|---------------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------------------|:------:|
| **Engine & Formats**      | Endless **Round-Robin** (Mixed Berger Circle, Classic, Random) with sub-round headers & visual **Championship Single Elimination** Bracket Trees (auto BYE handling).|   ✅    |
| **Active Analytics**      | Live leaderboard sorting (W/L ratio, win rate %, top characters), dynamic **mid-tournament pruning / additions**, and retro-active **historical editing & match reverts**.|   ✅    |
| **Team & Character Play** | Predefined rosters for major titles with **auto-learning autocompletes** and **multi-character pick inputs** (e.g., UMvC3 team support via delimiters `;` or `/`).  |   ✅    |
| **User Profiles**         | Assign local profile nickname to **highlight yourself** throughout the application (standings, matches, brackets) and view stats instantly from the menu bar.       |   ✅    |
| **Dynamic Localization**  | Fully dynamic, runtime language switching supporting **English (En)** and **Ukrainian (Ua)** resources preserved in SQLite settings database.                      |   ✅    |
| **Custom Theme Engine**   | 6 swappable visual themes (Default Black/Red, Volt Green, Retro Electric Blue, Deep Dark Purple, Minimalist, White Light Mode) stored dynamically in user settings. |   ✅    |
| **Visual Media Exporter** | One-click **cropped PNG screenshot export** of bracket trees and standings tables without margins or empty canvas spaces.                                           |   ✅    |
| **Robust Persistence**    | SQLite database storage for global player registries, setups, active sessions, per-cycle pairing modes, allowing **resuming and mid-match state editing**.        |   ✅    |
| **UX Styling**            | Adaptive **scaling up to 2K**, soft entry transitions, transparent borderless window chrome with a customized corner glow, and stylized dark tooltips.              |   ✅    |

---

## 🛠 What's New & Resolved Issues (v1.2.0 Update)

### ⚙ .NET 10 Migration, Performance & Reliability
- **.NET 10 & xUnit v3 / Microsoft.Testing.Platform**: Migrated target framework to `net10.0-windows`, `Microsoft.Data.Sqlite` `10.0.12`, and `Microsoft.Testing.Platform` with zero analyzer warnings.
- **Championship `BYE` Recovery & Stat Integrity**: Persists `ByeSlot` in SQLite so interrupted odd-player Championship brackets resume cleanly, eliminates historical-edit active-cycle stat double-counting, and recalculates affected tournament stats when purging users.
- **JSON Presets, Overwrite Guard & Safe Storage**: Migrated `UserPresets` to JSON (with legacy CSV fallback), added duplicate `SessionName` protection, guarded window closing with state flush, and added `%LocalAppData%` SQLite path fallback.
- **UI Responsiveness, Virtualization & Localization**: Enabled `VirtualizingStackPanel` scroll virtualization for match rows, queued non-blocking background DB saves with deep state snapshots, cached custom games/characters, fixed zero-offset PNG exports, and localized remaining tournament views.

### 🔄 Round-Robin & Endless Mode Improvements (v1.1.1)
- **Berger Circle Algorithm (Mixed Pairing)**: Prevents player fatigue by interleaving pairings into structured sub-rounds so players do not play back-to-back matches.
- **Dynamic Pairing Modes**: Switch on-the-fly between **Mixed**, **Classic (Sequential)**, and **Random** pairing strategies mid-tournament.
- **Monotonic Sub-Round Numbering**: Sub-round numbering (`— Round # —`) accumulates continuously across consecutive cycles (e.g. `Round 1-3`, `Round 4-6`, etc.).
- **Sub-Round Re-indexing on Elimination**: When players are eliminated, unplayed matches are automatically re-indexed into contiguous sub-round headers.
- **Mode Selector Locking**: Mode selection is locked when inspecting historical cycles to preserve played cycle integrity.
- **Per-Cycle Mode Persistence**: `PairingMode` is stored per cycle in SQLite database and correctly restored when navigating historical results.

### 🛠 Bug Fixes & Tech Debt Cleanup
- **Historical Cycle Editing & Match Revert**: Allows reverting completed match winners (`WinnerId = null`) and editing past cycle results while preserving active cycle mid-match progress and global player stats.
- **Championship Mode 1-Player & Odd-Winner Fix**: Fixed orphaned winner bug by auto-pairing odd winners with virtual `BYE` slots.
- **Premature `IsFinished` Fix**: Corrected tournament status evaluation so tournaments remain active until all cycles are explicitly committed.
- **Async SQLite Repository**: Refactored `DatabaseRepository` to async methods to eliminate UI thread blocking.
- **Memory Leak Prevention**: Implemented `IDisposable` and `Unloaded` event handlers on view models and windows.
- **Localization & Culture Warnings Cleanup**: Replaced culture-sensitive string operations with invariant/explicit culture calls.

---

## 📁 Project Structure

```
FightingTournament/
├── Converters/
│   ├── BoolToVisibilityConverter.cs  — WPF boolean to visibility converter
│   ├── CycleToMatchMarginConverter.cs — Bracket tree spacing margin converter
│   ├── InverseBooleanConverter.cs     — WPF boolean negation converter
│   ├── PlayerMatchToBoolConverter.cs  — Equality converter for player names matching
│   └── StringToVisibilityConverter.cs — WPF string presence to visibility converter
├── Locales/
│   ├── Strings.en.xaml                — English language dictionary asset
│   └── Strings.ua.xaml                — Ukrainian language dictionary asset
├── Models/
│   ├── Cycle.cs                  — Represent a tournament round & per-cycle pairing mode
│   ├── GameDatabase.cs           — Roster definitions & default autocompletes
│   ├── Match.cs                  — Individual matchup with scoring, rounds & sub-round tags
│   ├── Player.cs                 — Player record, statistics & global info
│   ├── Tournament.cs             — State machine tracking active sessions & pairing mode
│   └── UserPreset.cs             — Saved game-mode setup presets
├── Services/
│   ├── DatabaseConnector.cs      — SQLite database initializer, migrations & connection helper
│   ├── DatabaseRepository.cs     — Async persistence CRUD operations (sessions, setups, settings)
│   ├── LocalizationManager.cs    — Dynamic runtime localization manager
│   ├── PngExporter.cs            — Visual WPF component to cropped PNG renderer
│   ├── ProfileManager.cs         — Local profile manager and persistence
│   ├── ThemeManager.cs           — Swappable UI color palettes controller
│   └── TournamentEngine.cs       — Pairings scheduler & brackets layout planner
├── ViewModels/
│   ├── BaseViewModel.cs          — MVVM property changed base notifier
│   ├── CycleInfoViewModel.cs     — Timeline cycle navigation sidebar
│   ├── MainViewModel.cs          — Application root & page-router
│   ├── MatchRowViewModel.cs      — Per-match interactive scoring row with revert toggle
│   ├── PlayerNameEntry.cs        — Setup form player list node
│   ├── PlayerStatsViewModel.cs   — Leaderboard analytics entry
│   ├── RelayCommand.cs           — WPF action executor framework
│   ├── SetupViewModel.cs         — Setup view logic, presets & registries
│   └── TournamentViewModel.cs    — Main scoreboard, brackets & visual grid controller
├── Views/
│   ├── AboutWindow.xaml          — Details, system version & credit popup
│   ├── AssignProfileWindow.xaml  — Setup local profile selection dialog
│   ├── SetupView.xaml            — Configuration & tournament initializer screen
│   ├── TournamentView.xaml       — Dashboard, bracket canvas & control panel screen
│   └── UserProfileWindow.xaml    — User profile stats dashboard popup
├── FightingTournament.Tests/     — xUnit v3 test suite (30 automated tests)
├── App.xaml                      — Custom dark/theme XAML resources, control styles & triggers
└── MainWindow.xaml               — Frame-less main application shell container
```

---

## 🔮 Future Extensions

- **Global Roster & Autocomplete Editor**: A specialized management dashboard to edit base rosters and learned character names without entering active tournament sessions.
- **Detailed Player Profiles & Analytics**: View performance graphs, head-to-head match histories, and favorite game trends across all sessions.

---

## 🚀 Build & Run

### Prerequisites
* Windows OS
* [.NET 10.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

### Run from Command Line
```bash
# Clone the repository and navigate to root
cd FightingTournament

# Build and run the project
dotnet run
```

### Run Unit Tests
```bash
dotnet test --solution FightingTournament.sln
```

Alternatively, open `FightingTournament.sln` inside Visual Studio 2022+ or JetBrains Rider for full IDE support.

---

## 🧮 Circle Algorithm (Round-Robin)

The round-robin pairings are generated using the **Berger Circle Method**:
* `N` players → `N - 1` cycles (if `N` is even) or `N` cycles with one player receiving a `BYE` per round (if `N` is odd).
* Each cycle contains `⌊N / 2⌋` active matchups interleaved into sub-rounds to ensure fair player rest.
* `BYE` matches are automatically skipped and pruned from the visual schedule dashboard.

---

#### Developed using Google Antigravity.
