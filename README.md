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

## Quick Install

1. Go to the **[Latest Release (v1.0.0)](https://github.com/KD-git-code/task-dash/releases/latest)**.
2. Download and run **`TaskDash-Setup-1.0.0.exe`**.
   - **Self-contained:** Bundles the .NET 8 runtime and native SQLite/Skia libraries — no prerequisites to install.
   - **Per-user install:** No administrator prompt required; installs cleanly with Start Menu/Desktop shortcuts and optional launch-at-startup.
   - **Upgrade-ready:** Future versions install directly over your existing installation while keeping your local database and settings intact.

---

## What's Inside

### Today & Quick Capture
- **Natural Quick-Add:** Type `Workout tomorrow 7am #fitness !high ~30m` right at the top of Today View to parse dates, times, categories/tags, priority, and time estimates inline.
- **Single ↔ Split Layout:** Switch smoothly between a classic vertical stream and a two-column split view (Today on the left, Overdue & Upcoming on the right) with an auto-sizing divider and collapsible sections.
- **Upcoming Horizon:** Filter Upcoming tasks to Tomorrow, 3 days, or Week without cluttering your screen.

### Tasks & Routine Packs
- **List ↔ Card Grid:** Toggle between a compact list and a rich card grid showing notes, deadlines, time estimates, category/type chips, and one-click Focus.
- **Smart Filtering & Sorting:** Filter by search text, category, priority, recurrence type, tag, overdue, or archived — and sort ascending/descending by Created, Deadline, Priority, Title, Category, or Status.
- **Task Inspector Drawer:** Click any task (or press `Enter`) to inspect, reschedule, log actual minutes, edit notes, save as a reusable template, or start a focus session.
- **Routine Packs & Templates:** Built-in and custom routine packs to instantiate recurring habits or multi-step checklists in one click.

### Immersive Focus Mode
- **Distraction-Free Timer:** Starting focus from any page dims the rest of the app and brings a centered timer card into view with Pause (`Space`), Complete, and Stop controls.
- **Inspector Focus Mode:** Starting focus from the Task Inspector keeps the drawer in focus, locks editing while the timer runs, and displays the live countdown right above the Start Focus button.
- **Auto-Logging & OS Notifications:** Elapsed focus minutes are automatically logged to the task instance, with a native Windows toast notification when your session finishes.

### Planning & Calendar
- **Weekly Planning:** Drag and drop tasks across days of the week, manage unscheduled items, smoothly step between weeks, and **Print / Export to PDF**.
- **Monthly Calendar:** Color-coded completion heatmap (past completion ratio vs. upcoming schedule), smooth month transitions, and per-day detail panel with deadline badges.
- **Offline `.ics` Import:** Import events/tasks from standard `.ics` calendar files without any cloud sync.

### Analytics & Streaks
- **Dynamic Completion Trend:** Switch between `7d`, `14d`, `30d`, `60d`, and `90d` windows, step backward/forward through history, drag-resize chart heights, or open the **Fullscreen Historical View** (`30d`–`365d`).
- **Honest KPIs:** Track total completions, completion rate vs. previous period, daily average, busiest weekday, and overall streak.
- **Recurring Task Streaks:** Dedicated KPI table tracking current streak, best streak, and 30-day completion rate per recurring routine — with search and up to 5 pinned favorites.

### Keyboard-First & Polished UX
- **Command Palette (`Ctrl+K`):** Jump to any view, create tasks, open templates, switch themes, or launch the App Guide from anywhere.
- **Full Keyboard Navigation:** Directional arrow navigation (`↑`/`↓` in lists, `←`/`→` in Today Split View, 4-way navigation in Tasks Card View), `Space` to complete, `E` to edit, `N` for new task, `F` to search, `1–6` to switch views, and `Ctrl+Shift+T` global hotkey to summon from the system tray.
- **Themes & Motion:** Multiple curated dark & light themes with smooth theme fade transitions, Windows 11 Mica backdrop support, smooth scrolling, UI scaling (`100%`/`125%`/`150%`), and full reduced-motion support.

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

# Run all unit & integration tests (144 tests)
dotnet test TaskDash.Tests/TaskDash.Tests.csproj

# Launch the desktop app
dotnet run --project TaskDash.UI/TaskDash.UI.csproj
```

### Build the Windows Installer
```powershell
powershell -ExecutionPolicy Bypass -File .\installer\publish.ps1 -Version "1.0.0"
```
This publishes a self-contained `win-x64` build and compiles `dist/TaskDash-Setup-1.0.0.exe`.

---

## Architecture

| Project | Responsibility |
| --- | --- |
| `TaskDash.Domain` | Core entities (`TaskItem`, `TaskInstance`, `RecurrenceRule`, `Category`, `AppSettings`), enums, and theme catalog |
| `TaskDash.Application` | Business services (`TaskService`, `PlanningService`, `AnalyticsService`, `BackupService`, `TemplateService`, `IcsImportService`, `QuickAddParser`), validation, and interfaces |
| `TaskDash.Infrastructure` | EF Core 8 + SQLite/SQLCipher persistence, migrations, DPAPI encryption manager, and startup schema/integrity guards |
| `TaskDash.Core` | Plugin SDK contracts for future extensibility |
| `TaskDash.UI` | WPF desktop client, custom chromeless shell, themes, motion/smooth-scroll engine, LiveChartsCore analytics, native Win32 tray icon, and onboarding wizard |
| `TaskDash.Tests` | 144 xUnit automated tests covering recurrence, planning, analytics, backups, security, templates, quick-add, and `.ics` import |

---

## Roadmap Status

All six core development milestones (M1 Foundation → M2 Productivity Loop → M3 Polish & UX → M4 Architecture & Motion → M5 Security & Reliability → M6 Product Depth & Distribution) are **complete** and shipped in **`v1.0.0`**.
