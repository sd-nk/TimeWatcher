# Work Tracker

A lightweight, native Windows 11 desktop time-tracking application built with **.NET 8**, **WPF**, **WPF-UI**, **LiveCharts2**, and local **SQLite** storage.

Made for **Nippon Koei** · Created by **Subhodeep Dey (デイ シュボディープ)**

---

## Features

- **Single-Active Stopwatch**: Start, pause, and switch between tasks with one click—starting a new task automatically pauses the previous one.
- **Inline Planned Time & Overtime Alert**: Adjust planned minutes inline via `−` / `+` (±5 min) or direct input; elapsed time turns red when it exceeds the planned duration.
- **Categories & Projects**: Organize work by color-coded categories and projects with clean management dialogs.
- **Idle Time & Forgotten Timer Detection**: Detects inactivity (configurable threshold) and lets you classify intervals as *Break*, *Meeting / Outside*, or *Was working*. Recovers long-running or interrupted timers safely via SQLite heartbeats.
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
