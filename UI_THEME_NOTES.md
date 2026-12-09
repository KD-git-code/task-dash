# TaskDash UI & Theme System — Implementation Notes

## What was added

### Modular theme system (no hard-coded colours for chrome)
- `TaskDash.Domain/Themes/ThemeCatalog.cs` — single source of truth for the 6 named sets
- `TaskDash.UI/Themes/ThemeManager.cs` — facade that builds a full palette (surfaces, text, borders, semantic) and pushes `DynamicResource` brushes into `Application.Current.Resources`
- `TaskDash.UI/Themes/ThemePalette.cs` / `ThemeDefinition.cs`
- `TaskDash.UI/Themes/SharedStyles.xaml` — shared control styles (cards, buttons, inputs, nav, typography)

### Named themes (from your colour patterns, typos fixed)
| Id              | Display name     | Character                                      |
|-----------------|------------------|------------------------------------------------|
| midnight-indigo | Midnight Indigo  | Charcoal + indigo + rose (default)             |
| ocean-depth     | Ocean Depth      | Navy + cyan + orange                           |
| forest-mist     | Forest Mist      | Deep green + mint + emerald                    |
| warm-earth      | Warm Earth       | Brown + cream + olive                          |
| arctic-glow     | Arctic Glow      | Teal dark + teal + gold                        |
| soft-dawn       | Soft Dawn        | Light cool grey + soft orange + deep slate     |

### Persistence
- `AppSettings.ThemeId` (string, default `midnight-indigo`)
- Schema upgrade via best-effort `ALTER TABLE` in `App.xaml.cs` (same pattern as existing columns)
- Settings view applies theme **live** on click; Save persists it

### UI polish (aligned with UI_Principles.md)
- Content-first layout, 8px-ish spacing, consistent 8–10px corner radii
- Sidebar with brand mark, accent bar, active-nav highlighting, keyboard hints
- Shared button variants: Primary / Secondary / Ghost / Subtle / Danger / Nav
- Cards use surface + subtle border instead of pure white boxes
- Typography scale via `PageTitle`, `SectionTitle`, `SectionHeader`
- Today view rewritten with theme tokens + clearer empty states
- Settings view fully themed + theme picker cards with live swatches
- Remaining views/windows had hard-coded light greys / `#0078D4` swapped for DynamicResource tokens where practical
- In-app toast popup now respects theme surface/accent/text

### Tests
- `TaskDash.Tests/Services/ThemeManagerTests.cs` → `ThemeCatalogTests` covering all 6 definitions, light/dark flag, hex validity

## How to switch themes
1. Open **Settings**
2. Click any theme card under **Appearance** — UI updates immediately
3. Click **Save settings** so the choice survives restart

## Notes / follow-ups you may want
1. **Existing DBs**: first launch after update runs `ALTER TABLE AppSettings ADD COLUMN ThemeId …`. If something goes wrong, delete `%LOCALAPPDATA%\TaskDash\taskdash.db` or run a proper EF migration.
2. **Calendar heatmap colours** were left as fixed intensity scales (data visualisation, not chrome).
3. **Tasks / Planning / Calendar / Analytics** still have some layout debt (ListView chrome, filter bars). The colour tokens are wired; a second pass can restyle those controls to the same card/button language.
4. **Icons**: principles recommend Lucide/Phosphor/Tabler. Adding a consistent icon set next to nav labels would make the sidebar more memorable without clutter.
5. **Reduced motion**: respect `SystemParameters.ClientAreaAnimation` / accessibility settings if you add micro-animations later.
6. **Font**: currently Segoe UI (excellent on Windows). If you want Inter/Geist, embed a font resource and set `AppFont`.

## Build / run
Same as before — must be on Windows with .NET 8 SDK + WPF workload:

```bash
dotnet restore
dotnet build
cd TaskDash.UI && dotnet run
```

## Review pass (self-check) fixes

1. **Theme selection now auto-persists** — clicking a theme card applies *and* saves `ThemeId` immediately (no need to hit Save for appearance only).
2. **Null-safe ThemeId** — `SettingsService.GetAsync` coerces blank/null ThemeId to `midnight-indigo` for older DBs.
3. **Frozen brushes** — ThemeManager freezes all SolidColorBrush instances it injects (safer for resource sharing).
4. **Removed `Typography.Capitals`** — avoided OpenType-dependent styling that some fonts ignore or mishandle.
5. **CalendarView** — today highlight and outside-month cells now read `Theme.Accent` / `Theme.SurfaceSunken` instead of fixed `#0078D4` / `#F5F5F5`.
6. **TasksView** “+ Add Task” uses `BtnPrimary` style.

Heatmap greens remain fixed (data visualisation intensity scale, not chrome).
