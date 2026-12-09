# TaskDash — Personal Task & Productivity Dashboard

Local-first, **fully offline** Windows desktop app for personal tasks, planning, reminders, and light productivity analytics. No accounts, no cloud, no telemetry.

---

## Technology stack

| Layer | Choice |
|--------|--------|
| Runtime | C# / **.NET 8** (LTS) |
| UI | **WPF** (`net8.0-windows`) |
| Data | **SQLite** via Entity Framework Core 8 |
| Architecture | Domain → Application → Infrastructure → UI (MVVM-friendly) |
| Testing | **xUnit** (`TaskDash.Tests`) |
| Charts | LiveChartsCore (Analytics view) |
| Notifications | Windows toast (optional; respects quiet hours) |

---

## Solution structure

```
TaskDash/
├── TaskDash.sln
├── TaskDash.Domain/           # Entities, enums, theme catalog (colour definitions)
├── TaskDash.Application/      # Interfaces + services (tasks, planning, recurrence, settings, backup…)
├── TaskDash.Infrastructure/   # EF Core DbContext, SQLite, migrations snapshot
├── TaskDash.UI/               # WPF app, views, themes, windows
├── TaskDash.Tests/            # Unit / service / contract tests
├── TaskDash.Core/             # Reserved for shared utilities
├── UI_THEME_NOTES.md          # Theme system implementation notes
└── README.md
```

---

## Features (current)

### Tasks & recurrence
- One-time, **daily**, and **custom recurring** tasks (weekdays, every N days/weeks, monthly)
- Categories, priorities, tags, notes, estimated duration, optional deadline + reminder offsets
- Task dependencies (“blocked until prerequisite is done”)
- Archive / restore / hard delete; recurring **edit/delete scopes** (this occurrence, this and future, entire series)
- Filtered task list (search, category, priority, type, tag, archived, overdue)

### Today & planning
- **Today** dashboard: due today, overdue, upcoming
- **Planning** week view
- **Calendar** month heatmap with time-aware colours:
  - **Past:** all done → soft green intensity; partial → diagonal red/green; none done → soft red; empty → quiet surface
  - **Today:** same rules + accent border
  - **Future:** faded theme accent if scheduled, deep gray if empty
- Recurring/daily instances are **scoped** so they do not flood overdue from before series start; dashboard materialises roughly the **current week**; calendar materialises the **visible month** (optional expand in Settings)

### Analytics & data
- Local completion / productivity views (Analytics)
- Automatic **JSON backups** (retain count configurable)
- Export paths via application services

### Settings
- Toast notifications on/off, quiet hours
- Auto-backup toggle + retain count
- **Calendar:** “Expand recurring beyond visible month”
- **Six live-switchable UI themes** (persisted in `AppSettings.ThemeId`)

### UI / theme system
- Modular **base / secondary / accent** themes with derived surfaces, text, borders, semantic colours — no hard-coded chrome colours
- Themes: Midnight Indigo (default), Ocean Depth, Forest Mist, Warm Earth, Arctic Glow, Soft Dawn
- Shared styles: cards, primary/secondary/ghost/danger buttons, circular checkboxes, themed inputs, ComboBox, DatePicker calendar popup, nav sidebar
- New/Edit task dialog, themed task table row actions (Edit / Archive / Delete)

---

## Prerequisites (Windows)

1. **.NET 8 SDK** — https://dotnet.microsoft.com/download/dotnet/8.0  
   ```bash
   dotnet --version   # expect 8.0.x
   ```
2. **Visual Studio 2022** (workload: *.NET desktop development*) **or** VS Code + C# Dev Kit  
3. SQLite — no separate install; managed provider creates the DB on first run  

> Build and run must be on **Windows** (WPF / `net8.0-windows`).

---

## Build & run

```bash
cd TaskDash          # folder that contains TaskDash.sln
dotnet restore
dotnet build
dotnet run --project TaskDash.UI
```

Or open `TaskDash.sln` in Visual Studio and press F5.

### Tests

```bash
dotnet test TaskDash.Tests/TaskDash.Tests.csproj --verbosity normal
```

Filter examples:

```bash
dotnet test --filter "FullyQualifiedName~TaskUpdateTests"
dotnet test --filter "FullyQualifiedName~RecurringDisplayScopeTests"
```

---

## First-run behaviour

| Item | Location / behaviour |
|------|----------------------|
| Database | `%LOCALAPPDATA%\TaskDash\taskdash.db` |
| Schema | EF model + best-effort `ALTER TABLE` upgrades on startup (e.g. `ThemeId`, `EstimatedMinutes`, `CalendarExpandRecurring`) |
| Categories | Seeded: Fitness, Academics, Projects, Personal, Administrative, Other |
| Theme | Default **Midnight Indigo**; change anytime under Settings → Appearance |

---

## Theming (short)

- Definitions: `TaskDash.Domain` theme catalog + `TaskDash.UI/Themes/ThemeManager`
- Styles: `TaskDash.UI/Themes/SharedStyles.xaml` merged from `App.xaml`
- Switching is live; Save in Settings persists `ThemeId`
- Details: see **`UI_THEME_NOTES.md`**

---

## Design principles (in force)

- Local-first, offline-only product surface
- Content-first layout, consistent spacing/radii, readable contrast on all six themes
- Prefer `DynamicResource` theme tokens over hard-coded brushes
- Recurring tasks respect **series start**; avoid overdue “infinite past” on the dashboard
- Prefer service-layer logic + automated tests over logic trapped in code-behind

---

## Roadmap / backlog (milestones)

Tracked work combining the current product direction, an independent UI/architecture review, and internal suggestions.  
**Check items off as you complete them.** Prefer finishing a milestone’s *core* before deep-diving optional polish in a later one.

Design north star (from review): *minimal, structured, responsive, tactile, unobtrusive, consistent* — closer to Linear / Raycast / Fluent than to a flashy demo. Offline stays non-negotiable.

---

### Milestone 1 — Visual foundation
**Priority: High** · Cohesive product look; one design language everywhere.

**Outcome:** The app no longer feels like mixed default WPF + custom islands.

- [ ] Lock semantic colour tokens (surfaces, text, border, accent, danger/success) and audit remaining hard-coded brushes
- [ ] Finalize typography scale (page / section / body / meta); optionally bundle Inter or Manrope, else standardize on Segoe UI Variable
- [ ] Spacing system (4 / 8 / 12 / 16 / 24 / 32) and corner radii (controls 8–10, cards 12) as shared resources
- [ ] Consistent icon set (e.g. Lucide or Material Symbols), local assets only
- [ ] Custom window chrome (title bar + accent mark); drop stock “generic window” feel
- [ ] Navigation polish: icons, active indicator, hover, optional collapsible sidebar
- [ ] Split theme resources for maintainability (`Colors`, `Typography`, `Spacing`, control dictionaries) without breaking `ThemeManager`
- [ ] Density toggle (Comfortable / Compact) via shared metrics
- [ ] High-contrast theme preset for accessibility

---

### Milestone 2 — Screens & components
**Priority: High** · Every main screen intentional; reusable patterns.

**Outcome:** Today, Tasks, Calendar, Planning, Analytics, and dialogs feel designed—not only functional.

- [ ] **Today:** compact progress header; less nested cards; task list as primary focus; clearer overdue / today / upcoming hierarchy
- [ ] **Tasks:** custom row template (or carefully styled grid)—priority marks, category/tag chips, status; contextual actions instead of always-visible Edit/Archive/Delete
- [ ] **Tasks:** stronger empty states; flexible columns; search/filter polish
- [ ] **Calendar:** fully theme-aware heatmap (no palette that fights the active theme); clearer today vs selected; subtler task marks
- [ ] **Planning:** stronger week timeline / daily grouping; today highlight; clearer scheduled vs unscheduled
- [ ] **Analytics:** 2–3 meaningful charts only (trends, consistency, categories / streak if reliable)—not a chart dump
- [ ] Reusable dialogs / flyouts; inline validation on New/Edit Task (not only MessageBox)
- [ ] Standardize control states: default / hover / pressed / focus / disabled / selected / loading
- [ ] Empty states with a single primary action on each major view

---

### Milestone 3 — Interaction, motion & accessibility
**Priority: Medium** · Feels responsive and calm; usable without a mouse.

**Outcome:** Keyboard-first paths work; motion communicates state, never distracts.

- [ ] Page transitions ~120–180ms fade (optional); no elaborate choreography
- [ ] Task completion feedback (checkbox + brief strike/fade); progress update
- [ ] In-app toast stack (save / archive / backup) with short slide-fade; offline only
- [ ] Undo complete/archive via short-lived toast action
- [ ] Dialog open/close: light fade/scale
- [ ] Reduced-motion setting; respect OS “show animations” preference
- [ ] Documented keyboard map (e.g. `N` new, `F` search, `1–5` nav, `Space` complete, `Esc` dismiss)
- [ ] Visible focus rings; `AutomationProperties.Name` on icon-only controls and calendar cells
- [ ] Text scale (system DPI and/or 100 / 125 / 150% in Settings)
- [ ] Command palette (`Ctrl+K`) — jump to views, new task, settings, theme
- [ ] Optional global hotkey → quick-capture (title only)
- [ ] Persist UI state (last view, filters, window size) in `AppSettings`

---

### Milestone 4 — Architecture & maintainability
**Priority: High** · Safer data access; thinner UI; testable boundaries.

**Outcome:** Easier to change features without hunting code-behind or fighting EF tracking.

- [ ] `IDbContextFactory` or per-operation scopes (stop long-lived scoped services from the root provider)
- [ ] Navigation service + view state preservation / optional view cache (stop full recreate losing filters)
- [ ] Move form → `TaskItem` mapping and validation into application services; Views stay presentation-first
- [ ] CommunityToolkit.Mvvm commands consistently on major screens
- [ ] `Result` / validation returns from save paths instead of throw-only + MessageBox
- [ ] EF migrations + `Database.Migrate()` for shipped schema (phase out ad-hoc `ALTER` where possible)
- [ ] Background worker lifecycle: reminders, auto-backup, light maintenance — cancellable, non-blocking, logged
- [ ] Expand contract tests on `ITaskService` / `IPlanningService`; keep domain rules in tests
- [ ] `ILogger` → AppData rolling file; no task titles/notes at default Info level
- [ ] Nullable / analyzer warnings-as-errors on Domain + Application

---

### Milestone 5 — Security, data & reliability
**Priority: High** · Local-first still needs a real threat model (other users, copied files, botched upgrades).

**Outcome:** Safe backups, integrity, single instance, recoverable failures.

- [ ] Single-instance mutex (friendly “already running” dialog)
- [ ] Optional DB at-rest protection (Windows DPAPI, current user)
- [ ] Atomic backups + validated restore; label that JSON may contain private task text
- [ ] Path allowlists / user-picked folders for export and backup
- [ ] Stronger confirmations for wipe-all / bulk destructive ops (e.g. type-to-confirm)
- [ ] DB integrity checks on startup; recovery from interrupted writes where practical
- [ ] Safe migration path for existing user databases
- [ ] If attachments are ever added: AppData, size limits, never execute

---

### Milestone 6 — Product depth & distribution
**Priority: Medium** · Features that deepen the loop; ship as a real desktop app.

**Outcome:** Worth daily use; installable build with identity and supportability.

- [ ] Local quick-add syntax (e.g. `Workout tomorrow 7am #fitness !high`)
- [ ] Task templates / routine packs
- [ ] Optional “carry incomplete daily into today” policy (alongside week-scoped overdue)
- [ ] Analytics depth: streak, busiest day, period compare — only if definitions stay honest
- [ ] Print or PDF current week plan
- [ ] Optional offline `.ics` **file** import (no live cloud sync)
- [ ] App icon, assembly metadata, sensible startup
- [ ] System tray option (quiet background + reminders) if it stays simple
- [ ] Installer / packaged distribution (e.g. MSIX or simple setup)
- [ ] Accessibility pass + light performance profiling on large task histories

---

### Parking lot (explicitly later / maybe never)

- [ ] Cloud sync, accounts, or multi-device realtime collaboration  
- [ ] Competing UI frameworks stacked on WPF without a ThemeManager compatibility plan  
- [ ] Heavy glassmorphism, constant motion, or decoration that fights “interface disappears while working”  
- [ ] Network-bound AI features (local models only if cost/size is justified later)

---

## License / intent

Personal use, local-first, private. **No telemetry, no cloud, no subscriptions.**
