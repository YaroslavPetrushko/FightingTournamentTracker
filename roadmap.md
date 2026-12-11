# 🗺 Fighting Tournament Tracker — Project Roadmap

This roadmap tracks completed engineering milestones (including items from the August 2026 architecture & performance audit), immediate stabilization tasks required after the **.NET 10 (`net10.0-windows`)** migration, newly discovered correctness/performance fixes, and upcoming product features.

---

## 📊 Status of Previous Audit Findings (August 2026 Baseline)

| ID | Issue from Previous Audit | Current Status on `develop` | Notes |
|----|---------------------------|:---------------------------:|-------|
| **1.1** | `SqliteDataReader` nested reader crash in `LoadTournamentStateAsync` | ✅ **Resolved** (`99b3a09`) | Parent & child reads separated into memory; covered by integration test (`e5758e5`). |
| **1.2** | Championship seeding accumulates duplicate `BYE` players in DB | ✅ **Resolved** (`40b223d` + `v1.2.0`) | `BYE` rows stay excluded from `Players`, while `ByeSlot` metadata preserves odd-seeded Round 1 winners on resume. |
| **1.3** | CSV splitting vulnerability in `UserPreset.PlayerNames` | ✅ **Resolved** (`b372940` + `v1.2.0`) | Shared name validation across Setup, Presets, and Mid-Tournament entry; presets serialized as JSON with CSV fallback. |
| **2.1** | N+1 synchronous SQLite queries in `MatchRowViewModel` | ✅ **Resolved** (`b0d5d2d` + `v1.2.0`) | Custom characters pre-fetched once per cycle load and cached in `DatabaseRepository` with write/path-switch invalidation. |
| **2.2** | Unvirtualized match list UI (`ItemsControl` inside `ScrollViewer`) | ✅ **Resolved** (`v1.2.0`) | Converted match `ItemsControl` template to own its `ScrollViewer` with `VirtualizingStackPanel` recycling. |
| **2.3** | Missing foreign key indexes in SQLite schema | ✅ **Resolved** (`9ec9045` + `v1.2.0`) | Added FK indexes plus `idx_players_name` and `idx_tournaments_session`. |
| **3.1** | Sync-over-async blocking calls (`.GetAwaiter().GetResult()`) on UI thread | ⚠️ **Partially Resolved** (`v1.2.0`) | Added `.ConfigureAwait(false)` across `DatabaseRepository` and serialized non-blocking background snapshots in `TournamentViewModel`; remaining Setup/Dialog commands planned for full `AsyncRelayCommand` refactor (**P2-1**). |
| **3.2** | Thread-unsafe `ProfileManager.ProfileChanged` event invocation | ✅ **Resolved** (`v1.2.0`) | Marshaled `ProfileChanged` onto `Application.Current.Dispatcher` when invoked off the UI thread. |
| **4.1** | `CA1725` interface parameter mismatch warnings | ✅ **Resolved** (`facc9f8`) | Aligned parameter names in `RelayCommand`, `BoolToVisibilityConverter`, and `StringToVisibilityConverter`. |

---

## ✅ Phase 1 — .NET 10 Migration Stabilization & CI/CD Alignment (`v1.2.0` — Completed)

Completed tasks finalizing the `.NET 10` (`net10.0-windows`) + `xUnit v3` (`4.0.1`) upgrade so local CLI testing, GitHub Actions CI/CD, and metadata work cleanly.

- [x] **P0-1: Enable Microsoft.Testing.Platform (MTP) in `global.json` & Test Project**
  - Added `"test": { "runner": "Microsoft.Testing.Platform" }` to `global.json` and `<OutputType>Exe</OutputType>` to `FightingTournament.Tests/FightingTournament.Tests.csproj`.
- [x] **P0-2: Upgrade GitHub Actions Workflow (`.github/workflows/dotnet-desktop.yml`) to .NET 10**
  - Updated `actions/setup-dotnet` to `10.0.x`, updated `dotnet test --solution` MTP syntax, and added `-p:EnableCompressionInSingleFile=true` to publish.
- [x] **P0-3: Eliminate .NET 10 Analyzer Warnings (`CA1805`)**
  - Removed redundant default initializers in `Models/Tournament.cs` and `ViewModels/TournamentViewModel.cs` for a 0-warning Release build.
- [x] **P0-4: Synchronize Version Metadata, Documentation & XAML Namespaces**
  - Bumped `<Version>` to `1.2.0`, updated `.NET 10` references in `README.md` and `Locales/Strings.*.xaml`, and updated `xmlns:system` to `assembly=System.Runtime`.
- [x] **P0-5: Expand `.gitignore` for .NET 10 / Multi-IDE Development**
  - Added `.idea/`, `.vs/`, `TestResults/`, `publish/`, `*.zip`, and `*.db*` artifacts to `.gitignore`.

---

## ✅ Phase 2 — Critical Correctness & Data Integrity Fixes (`v1.2.0` — Completed)

High-priority bug fixes discovered during the post-.NET 10 codebase audit.

- [x] **P1-1: Fix Championship `BYE` Match Persistence on Session Resume**
  - Persisted `ByeSlot` column in `Matches` (with automatic schema migration in `DatabaseConnector.InitializeDatabase()`) so interrupted odd-player Championship brackets preserve auto-advanced winners across saves/loads.
- [x] **P1-2: Fix Active-Cycle Double-Counting Bug When Editing Historical Cycles**
  - Fixed historical recalculation loop bound in `TournamentViewModel.CommitCycle()` (`i < _tournament.CurrentCycleIndex`) so uncommitted active-cycle results are not recorded prematurely.
- [x] **P1-3: Prevent Silent Session Overwrite on Duplicate `SessionName`**
  - Auto-suffixed colliding default session names (`(2)`, `(3)`, ...) and added overwrite confirmation in `SetupViewModel.StartTournament()`.
- [x] **P1-4: Fix `PurgeUserCompletely` Cascading Match Corruption & Ghost Profile State**
  - Transactional recalculation of remaining players' stats and `PlayerCharacterPicks` (or removal of `< 2` player tournaments) plus automatic `ProfileManager` unassignment.
- [x] **P1-5: Replace CSV `UserPreset.PlayerNames` with JSON & Unify Mid-Tournament Validation**
  - Serialized `UserPreset.PlayerNames` as JSON (with legacy CSV fallback), unified player-name validation across Setup/Presets/Mid-Tournament additions, and scoped `TournamentEngine.ReorderUnplayedMatches()` to current-cycle participants.
- [x] **P1-6: Window Close Guard & Write-Safe Database Path Fallback**
  - Added `MainWindow.Closing` confirmation + synchronous `FlushPendingSave()` and added `%LocalAppData%\FightingTournament\FightingTournament.db` fallback when `BaseDirectory` is read-only.

---

## ⚡ Phase 3 — Performance, Async Architecture & UI Modernization (`v1.2.x` – `v1.3.0`)

- [ ] **P2-1: End-to-End Async DB Pipeline & Deadlock Elimination** *(Partially Done)*
  - ✅ Added `.ConfigureAwait(false)` across `DatabaseRepository`, serialized non-blocking `CreateSnapshot()` background saves in `TournamentViewModel`, and dispatched `ProfileChanged` on the UI `Dispatcher`.
  - [ ] Convert remaining SetupViewModel/MainViewModel/dialog commands to `AsyncRelayCommand` (`async Task`) and remove sync wrappers.
- [x] **P2-2: True WPF Match List Virtualization**
  - Replaced outer `<ScrollViewer>` wrapping `ItemsControl` in `Views/TournamentView.xaml` with an internal `ScrollViewer` control template + `VirtualizingStackPanel` (`VirtualizationMode="Recycling"`).
- [ ] **P2-3: Batch Queries & Additional SQLite Lookup Indexes** *(Partially Done)*
  - ✅ Added `idx_players_name` and `idx_tournaments_session` indexes plus `ConcurrentDictionary`/locked in-memory caching for custom games/characters.
  - [ ] Batch `LoadTournamentStateAsync` child queries (`PlayerCharacterPicks` and `Matches`) from `O(P + C)` to fixed queries.
- [ ] **P2-4: Port & Verify Acrylic / Mica Theme on .NET 10**
  - Port DWM Acrylic/Mica backdrop styling (or native .NET 10 WPF Fluent theming) without touching the experimental `feat/acryllic-theme` test branch.
- [ ] **P2-5: Complete Localization Coverage & Robust PNG Exporter** *(Partially Done)*
  - ✅ Bound existing `Loc_*` keys in `Views/TournamentView.xaml`, rendered `PngExporter` via zero-offset `VisualBrush` + `DrawingVisual`, and sanitized filenames via `Path.GetInvalidFileNameChars()`.
  - [ ] Localize remaining hardcoded C# `MessageBox` and `SubRoundHeaderText` / `MatchCount` strings.
- [ ] **P2-6: MVVM Decoupling, C# 14 Modernization & Parallel-Safe Test Isolation** *(Partially Done)*
  - ✅ Adopted `System.Threading.Lock`, `Random.Shared.Shuffle`, and `[Collection("Database")]` xUnit test isolation.
  - [ ] Introduce `IDatabaseRepository` and `IDialogService` interfaces for full ViewModel decoupling.

---

## 🔮 Phase 4 — Future Feature Extensions (`v1.4.0+`)

- [ ] **Global Roster & Autocomplete Editor**: Dedicated management screen to add, rename, or delete custom games and learned character names outside active tournament sessions.
- [ ] **Detailed Player Profiles & Head-to-Head Analytics**: Historical win-rate charts, player-vs-player rivalry matrices, per-character win rates, and match history logs.
- [ ] **Expanded Tournament Formats**:
  - **Double Elimination** (Winners & Losers brackets with Grand Finals reset).
  - **Swiss System** pairing engine for medium/large lobbies.
  - Optional exact game/set score tracking (e.g., `2–1`, `3–0`) alongside match winner selection.
- [ ] **Import / Export & Streaming Overlay Support**:
  - Export/import tournament results as JSON/CSV/Markdown.
  - Live local JSON/text file output for OBS Studio stream overlays (current match players, scores, and top-8 ticker).
