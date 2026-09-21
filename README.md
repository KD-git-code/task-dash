# TaskDash — Personal Task & Productivity Dashboard

Local-first Windows desktop application for personal task management, planning, reminders, and productivity analytics.

## Technology Stack

- C# / .NET 8 (LTS)
- WPF
- SQLite via Entity Framework Core
- MVVM-ready structure
- LiveChartsCore for charts (Phase 2+)
- Windows Toast Notifications (Phase 2+)

## Project Structure

```
TaskDash/
├── TaskDash.sln
├── TaskDash.Domain/          # Entities, enums
├── TaskDash.Infrastructure/  # EF Core DbContext, SQLite
├── TaskDash.Application/     # Services, interfaces
├── TaskDash.Core/            # Shared utilities (future)
└── TaskDash.UI/              # WPF application
```

## Prerequisites (Windows)

1. **.NET 8 SDK**  
   Download and install from: https://dotnet.microsoft.com/download/dotnet/8.0  
   Choose the SDK (not just runtime). Verify with:
   ```
   dotnet --version
   ```
   Should show 8.0.x

2. **Visual Studio 2022** (recommended) or VS Code + C# Dev Kit  
   - For Visual Studio: Install the ".NET desktop development" workload.
   - This includes WPF tooling.

3. **SQLite**  
   No separate install needed. EF Core uses the managed SQLite provider (Microsoft.Data.Sqlite). The database file is created automatically on first run.

## Setup Steps Before First Launch

1. Clone or copy the `TaskDash` folder to your Windows machine.

2. Open a terminal in the `TaskDash` directory (the one containing `TaskDash.sln`).

3. Restore packages:
   ```
   dotnet restore
   ```

4. (Optional but recommended) Create the database migration if you want versioned schema:
   ```
   cd TaskDash.Infrastructure
   dotnet ef migrations add InitialCreate --startup-project ../TaskDash.UI
   cd ..
   ```
   If `dotnet ef` is missing:
   ```
   dotnet tool install --global dotnet-ef
   ```

5. Build the solution:
   ```
   dotnet build
   ```
   **Note**: Building must be done on Windows because the UI project targets `net8.0-windows` and uses WPF.

6. Run:
   ```
   cd TaskDash.UI
   dotnet run
   ```
   Or open `TaskDash.sln` in Visual Studio and press F5.

## First Run Behavior

- Database is created at:  
  `%LOCALAPPDATA%\TaskDash\taskdash.db`
- Default categories are seeded: Fitness, Academics, Projects, Personal, Administrative, Other.
- The Today view loads and can generate task instances for the current day.
- Use the "+ Quick Add Task" button (currently uses a simple title placeholder; replace with a proper dialog for production).

## Current MVP Status (built in this tree)

Implemented foundation:

- Domain entities: TaskItem, TaskInstance, Category, Tag, RecurrenceRule, Reminder
- EF Core DbContext with relationships and seed data
- TaskService with basic CRUD, instance generation for daily/one-time, completion toggle
- WPF shell with sidebar navigation
- Today view showing progress bar, task list with checkboxes, quick-add
- Local SQLite, fully offline, no accounts/cloud

Not yet fully implemented (Phase 2+ as per specification):

- Full recurrence engine (weekly/monthly/custom intervals with proper rules)
- Analytics charts and streaks
- Calendar / Planning views
- System tray
- Toast notifications with actions
- Search, tags UI, advanced filtering
- Backup/export UI
- Dark/Light theme switcher
- Proper dialogs for task creation/editing

The architecture is ready for these extensions. Business logic stays out of views; services are injectable.

## Development Notes

- Always develop and run on Windows.
- Prefer keeping historical TaskInstances immutable for analytics accuracy.
- When editing recurring tasks later, implement "this instance / this and future / entire series" carefully.
- Unit-test the recurrence engine thoroughly before relying on analytics.

## License / Intent

Personal use, local-first, private. No telemetry, no cloud, no subscriptions.
