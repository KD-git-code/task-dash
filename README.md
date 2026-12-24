<p align="center">
  <img src="docs/banner.svg" alt="TaskDash Banner" width="100%" />
</p>

<p align="center">
  <a href="https://github.com/KD-git-code/task-dash/releases/latest">
    <img src="https://img.shields.io/github/v/release/KD-git-code/task-dash?style=flat-square&color=F43F5E&label=Download" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64)-0F172A?style=flat-square&logo=windows" alt="Windows 10/11" />
  <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat-square&logo=dotnet" alt=".NET 8 WPF" />
  <img src="https://img.shields.io/badge/Storage-Local%20SQLite%20%2B%20SQLCipher-1E293B?style=flat-square" alt="Local SQLite" />
</p>

---

**TaskDash** is a lightweight, local-first desktop task manager built for people who want a calm, responsive workspace without cloud accounts, subscriptions, or browser bloat. Everything lives on your machine in SQLite, opens instantaneously, and stays out of your way until you need it.

---

## Quick Install & Upgrade

1. Go to the **[Latest Release (v1.1.0)](https://github.com/KD-git-code/task-dash/releases/latest)**.
2. Download and run **`TaskDash-Setup-1.1.0.exe`**.
   - **Self-contained:** Bundles the .NET 8 runtime and native SQLite/Skia libraries — no prerequisites to install.
   - **Per-user install:** No administrator prompt required; installs cleanly with Start Menu/Desktop shortcuts and optional launch-at-startup.
   - **Seamless in-place upgrades:** Already on `v1.0.0`? Just run the `v1.1.0` installer — it upgrades directly over your existing installation and migrates your local database automatically while keeping all tasks, themes, and settings intact.

---

## What's Inside

### Today & Global Quick Capture
- **Natural Quick-Add:** Type `Workout tomorrow 7am #fitness !high ~30m` right at the top of Today View to parse dates, times, categories/tags, priority, and time estimates inline.
- **Global Quick-Capture Spotlight (`Win+Ctrl++`):** Summon a lightweight Raycast-style capture bar from anywhere on Windows without opening the main window.
- **Single ↔ Split Layout:** Switch smoothly between a classic vertical stream and a two-column split view (Today on the left, Overdue & Upcoming on the right) with an auto-sizing divider and collapsible sections.
- **Upcoming Horizon:** Filter Upcoming tasks to Tomorrow, 3 days, or Week without cluttering your screen.

### Tasks, Checklists & Smart Views
- **List ↔ Card Grid:** Toggle between a compact list and a rich card grid showing notes, deadlines, subtask progress (`☑ 2/5`), aging badges, time estimates, category/type chips, and one-click Focus.
- **Inline Checklists / Subtasks:** Break larger tasks into trackable steps with a live progress bar right inside the Task Inspector.
- **Actionable Dependencies:** Click **"Blocked by"** or **"Unblocks"** chips inside the Inspector to jump directly between linked prerequisite and dependent tasks.
- **Saved Smart Views:** Pin custom filter + sort + display combinations as one-click pills at the top of Tasks View.
- **Task Aging Indicator:** Calm nudges (`Deferred 3×`, `Aging · 7d`) on tasks that have been repeatedly pushed back or sitting overdue.
- **Routine Packs & Templates:** Built-in and custom routine packs to instantiate recurring habits or multi-step checklists in one click.

### Immersive Focus Mode 2.0
- **Distraction-Free Timer & Pomodoro Cadence:** Starting focus from any page dims the rest of the app and brings a centered timer card into view with optional **Pomodoro Work → Break** cycles, block counters, and Pause (`Space`) / Skip Break / Complete / Stop controls.
- **Inspector Focus Mode:** Starting focus from the Task Inspector keeps the drawer in focus, locks editing while the timer runs, and displays the live countdown right above the Start Focus button.
- **Windows Taskbar Progress & Auto-Logging:** Active focus progress mirrors directly on the Windows taskbar icon, elapsed minutes are logged automatically to SQLite, and a native Windows toast notifies you when your block finishes.

### Planning & Calendar
- **Weekly Planning:** Drag and drop tasks across days of the week, manage unscheduled items, smoothly step between weeks, and **Print / Export to PDF**.
- **Monthly Calendar:** Color-coded completion heatmap (past completion ratio vs. upcoming schedule), smooth month transitions, and per-day detail panel with deadline badges.
- **Offline `.ics` Import:** Import events/tasks from standard `.ics` calendar files without any cloud sync.

### Analytics & Streaks
- **Dynamic Completion Trend:** Switch between `7d`, `14d`, `30d`, `60d`, and `90d` windows, step backward/forward through history, drag-resize chart heights, or open the **Fullscreen Historical View** (`30d`–`365d`).
- **Honest KPIs + Focus Time:** Track total completions, completion rate vs. previous period, daily average, busiest weekday, overall streak, and **Focus Time** (total minutes logged + estimated vs. actual calibration).
- **Recurring Task Streaks:** Dedicated KPI table tracking current streak, best streak, and 30-day completion rate per recurring routine — with search and up to 5 pinned favorites.

### Keyboard-First, Theme Studio & Polish
- **Command Palette (`Ctrl+K`):** Jump to any view, create tasks, open templates, switch themes, or launch the App Guide from anywhere.
- **Full Keyboard Navigation:** Directional arrow navigation (`↑`/`↓` in lists, `←`/`→` in Today Split View, 4-way navigation in Tasks Card View), `Space` to complete/pause, `E` to edit, `N` for new task, `F` to search, `1–6` to switch views, **`Win+Ctrl+T`** to summon from the tray, and **`Win+Ctrl++`** for global quick capture.
- **Theme Studio & Motion:** 11 curated dark & light themes plus a built-in **Theme Studio** to design, live-preview, import, and export custom `.tdtheme.json` palettes — paired with smooth theme fades, Windows 11 Mica backdrop support, smooth scrolling, UI scaling (`100%`/`125%`/`150%`), and reduced-motion support.

### Security, Privacy & Reliability
- **Optional Encryption at Rest:** Protect your local SQLite database with **SQLCipher** using a key wrapped by **Windows DPAPI** (current user).
- **Atomic Backups & Validated Restore:** Configurable backup folder with path validation, schema/format guards on restore, and clear notices that JSON exports are unencrypted.
- **Resilient Local Storage:** WAL mode, startup integrity checks (`PRAGMA quick_check`), pre-migration database snapshots, single-instance mutex (focuses existing window instead of spawning duplicates), and type-to-confirm guards for destructive bulk actions.
- **Plugin Foundation:** Includes `TaskDash.Core` plugin contracts and `PluginHost` to support safe future extensions.

---

## Building from Source

### Prerequisites
- Windows 10/11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- *(Optional, for building the installer)* [Inno Setup 6](https://jrsoftware.org/isinfo.php)

### Run & Test
```powershell
git clone https://github.com/KD-git-code/task-dash.git
cd task-dash

# Build solution
dotnet build TaskDash.sln

# Run all unit & integration tests (148 tests)
dotnet test TaskDash.Tests/TaskDash.Tests.csproj

# Launch the desktop app
dotnet run --project TaskDash.UI/TaskDash.UI.csproj
```

### Build the Windows Installer
```powershell
powershell -ExecutionPolicy Bypass -File .\installer\publish.ps1 -Version "1.1.0"
```
This publishes a self-contained `win-x64` build and compiles `dist/TaskDash-Setup-1.1.0.exe`.

---

## Architecture

| Project | Responsibility |
| --- | --- |
| `TaskDash.Domain` | Core entities (`TaskItem`, `TaskSubtask`, `TaskInstance`, `RecurrenceRule`, `Category`, `AppSettings`), enums, and theme catalog |
| `TaskDash.Application` | Business services (`TaskService`, `PlanningService`, `AnalyticsService`, `BackupService`, `TemplateService`, `IcsImportService`, `QuickAddParser`), validation, and interfaces |
| `TaskDash.Infrastructure` | EF Core 8 + SQLite/SQLCipher persistence, migrations, DPAPI encryption manager, and startup schema/integrity guards |
| `TaskDash.Core` | Plugin SDK contracts for future extensibility |
| `TaskDash.UI` | WPF desktop client, custom chromeless shell, Theme Studio, Quick-Capture spotlight, motion/smooth-scroll engine, LiveChartsCore analytics, native Win32 tray icon, and onboarding wizard |
| `TaskDash.Tests` | 148 xUnit automated tests covering recurrence, subtasks, dependencies, planning, analytics, backups, security, templates, quick-add, and `.ics` import |
