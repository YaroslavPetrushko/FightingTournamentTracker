# Changelog

All notable changes to **Fighting Tournament Tracker** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [1.2.0] - 2026-12-11

### Added
- **Microsoft.Testing.Platform (MTP) & xUnit v3 Support**: Configured `"runner": "Microsoft.Testing.Platform"` in `global.json` and `<OutputType>Exe</OutputType>` in `FightingTournament.Tests.csproj` so `dotnet test --solution` runs natively on `.NET 10 SDK`.
- **Championship `BYE` Match Persistence (`ByeSlot`)**: Added `ByeSlot` column and backward-compatible SQLite migration in `Matches` so interrupted odd-player Championship brackets preserve auto-advanced winners across session resumes.
- **Session Overwrite Guard & Default Name Uniqueness**: Auto-increments duplicate default session names (`(2)`, `(3)`, ...) and prompts for confirmation before overwriting an existing saved session.
- **In-Memory Custom Game/Character Caching & DB Indexes**: Added thread-safe caching in `DatabaseRepository` with write/path-switch invalidation plus `idx_players_name` and `idx_tournaments_session` indexes.
- **Write-Safe `%LocalAppData%` Database Fallback**: Falls back to `%LocalAppData%\FightingTournament\FightingTournament.db` when the executable directory is read-only.
- **Window Close Guard & State Flush**: Wired `MainWindow.Closing` to `MainViewModel.HandleWindowClosing()` so closing via `✕` or `Alt+F4` confirms exit and flushes pending tournament state synchronously.
- **Regression Tests**: Expanded xUnit v3 test suite to 30 tests covering Championship `BYE` resume, historical cycle stat recalculation without double-counting, mid-tournament pairing reorder isolation, JSON/CSV preset loading, and user purge stat recalculation (`[Collection("Database")]`).

### Changed
- **Framework Migration (.NET 10)**: Upgraded `FightingTournament.csproj` and `FightingTournament.Tests.csproj` to `net10.0-windows`, bumped app version to `1.2.0`, upgraded `Microsoft.Data.Sqlite` to `10.0.12`, upgraded `xunit.v3` (`4.0.1`) / `Microsoft.NET.Test.Sdk` (`18.10.1`), and updated GitHub Actions CI/CD to `.NET 10.0.x` with compressed single-file publishing.
- **Non-Blocking Serialized Tournament Saves**: Replaced synchronous UI-thread DB saves in `TournamentViewModel` with deep snapshots (`Tournament.CreateSnapshot()`) serialized via `SemaphoreSlim` in `DatabaseRepository.SaveTournamentStateAsync`, plus `.ConfigureAwait(false)` across all repository `await` calls.
- **JSON Preset Serialization & Shared Validation**: Migrated `UserPreset.PlayerNames` to JSON (retaining legacy CSV fallback) and enforced unified player-name validation across Setup, Presets, and Mid-Tournament additions.
- **WPF List Virtualization & Localization**: Updated match `ItemsControl` template in `TournamentView.xaml` to own its `ScrollViewer` with `VirtualizingStackPanel` (`Recycling`), bound remaining `Loc_*` dictionary keys in `TournamentView.xaml`, and updated `Locales/Strings.*.xaml` to `assembly=System.Runtime`.
- **.NET 10 Idioms & Build Cleanliness**: Adopted `System.Threading.Lock`, `Random.Shared.Shuffle`, `Dispatcher`-marshaled `ProfileManager.ProfileChanged`, expanded `.gitignore`, and resolved all `CA1805`/`CA1859` compiler warnings.

### Fixed
- **Historical Cycle Edit Double-Counting**: Fixed `TournamentViewModel.CommitCycle()` loop boundary (`i < CurrentCycleIndex`) so uncommitted active-cycle results are not recorded prematurely before cycle commit.
- **Mid-Tournament Player Leak on Pairing Mode Switch**: Scoped `TournamentEngine.ReorderUnplayedMatches()` strictly to players participating in the active cycle.
- **User Purge Stat Integrity & Ghost Profile**: Recalculated remaining players' stats/picks transactionally inside `PurgeUserCompletelyAsync` (deleting tournaments left with `< 2` players) and unassigned `ProfileManager` when the active profile is purged.
- **PNG Export Offsets & Filenames**: Rendered `PngExporter` via zero-offset `VisualBrush` + `DrawingVisual` and sanitized export filenames with `Path.GetInvalidFileNameChars()`.

---

## [1.1.1] - 2026-09-29

### Added
- **Berger Circle Scheduling (`Mixed` Pairing Mode)**: Implemented fair round-robin rotation grouping matches into balanced sub-rounds so players do not play consecutive back-to-back matches.
- **Dynamic Endless Pairing Modes**: Added live mid-tournament switching between **Mixed (Fair)**, **Classic (Sequential)**, and **Random** pairing modes while preserving already-completed matches in the active cycle.
- **Continuous Sub-Round Headers**: Added visual `— Round # —` dividers in Endless mode with monotonic sub-round numbering accumulated across consecutive cycles.
- **Per-Cycle Pairing Mode Persistence**: Added `PairingMode` column migration to `Tournaments` and `Cycles` tables so historical cycles accurately retain and display the pairing mode used when they were played.
- **Historical Match Editing & Revert**: Added radio-button toggle revert (`WinnerId = null`) and retroactive editing of past cycles in Endless mode with full player stat recalculation.
- **Database Performance Indexes**: Added foreign key indexes (`idx_players_tournament`, `idx_cycles_tournament`, `idx_matches_cycle`, `idx_picks_player`) in `DatabaseConnector.InitializeDatabase()`.
- **Automated Persistence Tests**: Added `DatabaseRepositoryTests` suite covering async tournament state round-tripping, character pick hydration, `BYE` filtering, and session deletion (26 total tests).

### Changed
- **N+1 Query Elimination**: Updated `TournamentViewModel` and `MatchRowViewModel` to pre-fetch custom learned characters once per cycle load rather than querying SQLite per match row.
- **Async Repository API**: Added `async Task` / `async Task<T>` methods across `DatabaseRepository` using `Microsoft.Data.Sqlite` async operations.
- **Historical Mode Selector Lock**: Locked the Endless pairing mode selector when inspecting completed historical cycles to protect historical match ordering.
- **Code Quality & Analyzer Compliance**: Aligned `ICommand` and `IValueConverter` parameter names in `RelayCommand`, `BoolToVisibilityConverter`, and `StringToVisibilityConverter` to resolve `CA1725` analyzer warnings.

### Fixed
- **SQLite Nested DataReader Crash**: Refactored `DatabaseRepository.LoadTournamentStateAsync` to materialize parent `Players` and `Cycles` rows before querying `PlayerCharacterPicks` and `Matches`, eliminating `InvalidOperationException` crashes on load.
- **Transient `BYE` Accumulation**: Filtered virtual `BYE` players and matches out of SQLite persistence and prevented `BuildChampionshipCycle` from appending duplicate `BYE` records to `Tournament.Players`.
- **Championship Odd-Winner & `IsFinished` Logic**: Fixed orphaned odd-winner advancement in Single-Elimination brackets and prevented premature `IsFinished` evaluation before committing the final cycle.
- **Mid-Tournament Elimination Round Numbering**: Added `TournamentEngine.NormalizeSubRounds` so remaining unplayed matches re-index into contiguous `1..K` sub-rounds when a player is eliminated.
- **Preset CSV Name Validation**: Added comma validation on tournament startup to prevent CSV splitting issues in `UserPreset.PlayerNames`.
- **ViewModel Memory Leak Prevention**: Implemented `IDisposable` event unsubscription (`ProfileManager.ProfileChanged`) on `SetupViewModel` and `TournamentViewModel` tied to `UserControl.Unloaded`.

---

## [1.1.0] - 2026-07-11

### Added
- **Dynamic Runtime Localization (EN / UA)**: Added instant English (`Strings.en.xaml`) and Ukrainian (`Strings.ua.xaml`) UI language switching persisted in SQLite `UserSettings`.
- **Local User Profiles & Player Highlighting**: Added `ProfileManager`, `AssignProfileWindow`, and `UserProfileWindow` (global matches, wins, win rate, favorite character, favorite game, last played date, and full user purge) plus `★` accent highlighting across setup lists, match rows, standings, and brackets.
- **Geometric Championship Bracket Tree**: Added `CycleToMatchMarginConverter` to render Single-Elimination rounds with exponential vertical tree spacing.
- **CI Code Formatting Check**: Updated GitHub Actions workflow and `.editorconfig` to enforce `dotnet format --verify-no-changes` on pushes and pull requests.

### Changed
- Upgraded `Microsoft.Data.Sqlite` package to `8.0.10` (on `.NET 8`).
- Centered Championship winner celebration card and updated About dialog to v1.1.

---

## [1.0.4] - 2026-05-29

### Added
- **GitHub Actions Desktop CI/CD**: Added automated build, test, and portable single-file `win-x64` ZIP packaging workflow on pushes to `main` and `develop`.
- **Unit Test Suite**: Added xUnit test project (`FightingTournament.Tests`) covering `Player` statistics/team parsing and `TournamentEngine` scheduling/elimination logic.
- **Multi-Character Team Support**: Added delimiter parsing (`;`, `/`, `\`) in `Player.RecordResult` and character learning for team fighting games (e.g., *UMvC3*, *DBFZ*).
- **Dynamic Theme Engine**: Added 6 swappable visual themes (*Default Black & Red*, *Volt Green*, *Electric Blue*, *Deep Dark Purple*, *Minimalist*, *White Light*) persisted in `UserSettings`.
- **Cropped PNG Visual Exporter**: Added one-click PNG export (`PngExporter`) for tournament standings tables and Championship bracket trees.
- **Database Management Menu**: Added top menu bar supporting live `.db` file switching, database backup copy export, and empty legacy session cleanup.
- **Setup Presets & Match Rounds**: Added `UserPresets` CRUD, per-match/default `Rounds` configuration, automatic custom character learning on cycle commit, mid-tournament player additions, right-click registered user deletion, and expanded built-in `GameDatabase` rosters.

### Changed
- Refined borderless custom `WindowChrome` with rounded corners, active crimson outline glow, top gradient accent bar, and adaptive 2K layout panels.

---

## [1.0.0] - 2026-05-26

### Added
- Initial release of **Fighting Tournament Tracker** on `.NET 8` + WPF (MVVM).
- **Endless Round-Robin** and **Championship Single-Elimination** tournament engines.
- Local **SQLite** persistence (`DatabaseConnector`, `DatabaseRepository`) for sessions, players, character picks, cycles, matches, and global registered user catalog.
- Session management on Setup screen (create, resume, delete saved sessions) and historical cycle inspection.
- Custom dark-themed WPF control templates, title bar chrome, and smooth view entry animations.
