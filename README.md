# StepInDev Tests

Cross-platform school knowledge-testing application.

- Product: **StepInDev Tests**
- Online application: `tests.stepindev.com` (future)
- Local application: **StepInDev Tests Desktop**

This repository currently contains the empty solution and project structure. Local classroom mode is the first target. Online mode comes later.

## Modes

**Classroom mode:** The teacher starts a local server through a desktop GUI. Students connect from their browsers over the local network using a URL or QR code.

**Online mode:** Teachers create and publish tests online, then share assignment links with students for remote completion.

The same test editor and student interface are used in both modes.

## Core features

- Visual test editor
- Published, immutable test versions
- Classroom testing sessions
- Online assignments with expiration settings
- Automatic answer recovery after disconnections
- Attempt collection and results
- Optional synchronization between local and cloud storage

## Technologies

| Layer | Stack |
| --- | --- |
| Frontend | Angular 22, Reactive Forms, CDK, IndexedDB, optional PWA, OpenAPI-generated API client |
| Backend | ASP.NET Core Web API (.NET 10), OpenAPI. Serves the compiled Angular SPA in production. Shared domain and application logic for local and cloud. |
| Desktop | Avalonia 12 launcher: starts/stops the local ASP.NET Core server, shows status, LAN address, session code, and QR code, opens the teacher UI in the system browser |
| Persistence | SQLite locally, PostgreSQL when hosted. Repository abstractions keep application logic independent of storage. |

## Architecture

```text
Local classroom
────────────────
Avalonia launcher
        │
        ▼
ASP.NET Core + Angular SPA
        │
        ▼
      SQLite

Teacher and students connect through browsers over the LAN.


Online
──────
Browser
   │
   ▼
Hosted ASP.NET Core + Angular SPA
   │
   ▼
PostgreSQL
```

## Repository layout

```text
/
├── backend/
│   ├── StepInDev.Tests.Api/
│   ├── StepInDev.Tests.Application/
│   ├── StepInDev.Tests.Domain/
│   └── StepInDev.Tests.Infrastructure/
│
├── frontend/
│   └── stepindev-tests-web/
│
├── desktop/
│   └── StepInDev.Tests.Launcher/
│
├── tests/
│   ├── StepInDev.Tests.UnitTests/
│   └── StepInDev.Tests.IntegrationTests/
│
├── StepInDev.Tests.sln
└── README.md
```

| Project | Role |
| --- | --- |
| `StepInDev.Tests.Domain` | Entities and domain rules |
| `StepInDev.Tests.Application` | Use cases, independent of storage and UI |
| `StepInDev.Tests.Infrastructure` | SQLite / PostgreSQL, repositories |
| `StepInDev.Tests.Api` | HTTP API and OpenAPI; serves the SPA in production |
| `stepindev-tests-web` | Teacher editor and student UI |
| `StepInDev.Tests.Launcher` | Desktop host for classroom mode |

## Prerequisites

- .NET 10 SDK
- Node.js 24+ (for the Angular app)

## Commands

Restore and build .NET:

```bash
dotnet restore StepInDev.Tests.sln
dotnet build StepInDev.Tests.sln
dotnet test StepInDev.Tests.sln
```

Angular:

```bash
cd frontend/stepindev-tests-web
npm start
```

Desktop launcher:

```bash
dotnet run --project desktop/StepInDev.Tests.Launcher
```
