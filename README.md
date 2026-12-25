# Work Tracker

A lightweight, native Windows 11 desktop time-tracking application built with **.NET 8**, **WPF**, **WPF-UI**, **LiveCharts2**, and local **SQLite** storage.

Made for **Nippon Koei** · Created by **Subhodeep Dey (デイ シュボディープ)**

---

## Features

- **Single-Active Stopwatch**: Start, pause, and switch between tasks with one click—starting a new task automatically pauses the previous one.
- **Flexible Task Entry**: Add a task when any one of Category, Job / Task, or Project is filled in.
- **Inline Planned Time & Overtime Alert**: Adjust planned minutes inline via `−` / `+` (±5 min) or direct input; elapsed time turns red when it exceeds the planned duration.
- **Editable Elapsed Time**: Click a row's elapsed time and type the correct value (e.g. `1:30:00`, `1:30` or `45` minutes) to change today's elapsed time manually.
- **Linked Categories & Projects**: Register a work category and project as a pair (one side alone is also OK). Selecting either one in the timer entry bar fills the linked one automatically.
- **Continuous Tracking**: Time keeps counting while a timer runs, even when the PC is idle. Long-running timers are recovered safely via SQLite heartbeats.
- **Accumulated & Daily Views**: Switch between today's accumulated task totals and a per-day screen with a week day strip, day totals, and week totals.
- **History & Manual Sessions**: Filter sessions by Today, Yesterday, This Week, This Month, All Time, or Custom Range, search by keyword, and add, edit, or delete entries.
- **Interactive Analytics Graphs**:
  - Daily Working Time (bar chart)
  - Working Time by Category (pie chart with legend & hover highlight)
  - Planned vs Actual Hours (grouped bar chart)
  - Working Time by Project (pie chart with legend & hover highlight)
- **Mini Mode**: Always-on-top compact floating stopwatch window.
- **Bilingual UI & Theming**: Instant **English / 日本語** language switching (without altering user data) and **Light / Dark** Fluent themes.
- **Data Portability**: Export logs to UTF-8 CSV, plus one-click SQLite database backup and restore.

---

## Keyboard Shortcuts

- `Space` — Start / pause the active or selected task timer
- `↑` / `↓` — Move task selection up or down
- `Delete` — Archive the selected task (preserves historical records)
- `Enter` — Add task (in entry bar) or commit edited planned minutes
- `Esc` — Clear task selection or close dialogs

---

## Project Structure

```text
TimeWatcher/
├── WorkTracker.sln
├── start.bat                  # Stops running app & builds Release executable
├── run.bat                    # Launches built Release executable
└── src/
    ├── WorkTracker.App/       # WPF + WPF-UI + LiveCharts2 desktop UI
    │   ├── Assets/            # Application icon
    │   ├── Resources/         # strings.en.json & strings.ja.json
    │   └── ViewModels/        # MainViewModel, TaskRowVm, HistoryRowVm
    ├── WorkTracker.Core/      # Domain models, localization & core services
    ├── WorkTracker.Data/      # SQLite schema, migrations & repositories
    └── WorkTracker.Tests/     # xUnit unit tests
```

---

## Requirements

- Windows 10 (19041+) or Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

---

## Getting Started

### Build & Run (Scripts)

1. Build the Release executable:

```bat
start.bat
```

2. Launch the application:

```bat
run.bat
```

### Build, Run & Test (CLI)

```powershell
# Build entire solution
dotnet build WorkTracker.sln

# Run the desktop app
dotnet run --project src/WorkTracker.App/WorkTracker.App.csproj

# Run unit tests
dotnet test WorkTracker.sln
```

---

## Author

- **Subhodeep Dey** (デイ シュボディープ)
- Made for **Nippon Koei**
