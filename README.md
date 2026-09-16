# StepInDev Tests

Cross-platform school knowledge-testing application.

- Product: **StepInDev Tests**
- Code token: `StepInDev.Quiz`
- Online application: `tests.stepindev.com` (future)
- Local application: **StepInDev Tests Desktop**

This repository currently contains the solution structure for local classroom mode. Online mode comes later.

## Modes

**Classroom mode:** The teacher runs the Avalonia desktop app, which hosts a local HTTP server in-process. Students connect from their browsers over the LAN using the URL shown in the desktop window.

**Online mode:** Teachers create and publish tests in the Angular web editor, then share assignment links with students for remote completion.

Teacher editors are separate implementations (Avalonia on desktop, Angular on the web). The student interface is the Angular app in both modes.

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
| Frontend | Angular 22, Reactive Forms, CDK, IndexedDB, optional PWA, OpenAPI-generated API client. Vitest for unit tests. |
| Backend | ASP.NET Core Web API (.NET 10), OpenAPI. Shared domain and application logic for local and cloud. |
| Desktop | Avalonia 12 app with the teacher editor (later) and an in-process Kestrel host for students. |
| Persistence | EF Core 10. SQLite locally, PostgreSQL when hosted. |
| .NET tests | NUnit 4.6 |

## Architecture

```text
Local classroom (one process)
────────────────────────────
Avalonia desktop
  teacher UI → Application services (in-process)
Kestrel
  student API + student SPA (later)
        │
        ▼
      SQLite


Online
──────
Angular teacher editor + student UI
   │
   ▼
Hosted ASP.NET Core (StepInDev.Quiz.Api)
   │
   ▼
PostgreSQL
```

## Repository layout

```text
/
├── backend/
│   ├── StepInDev.Quiz.Api/
│   ├── StepInDev.Quiz.Application/
│   ├── StepInDev.Quiz.Domain/
│   ├── StepInDev.Quiz.Hosting/
│   └── StepInDev.Quiz.Infrastructure/
│
├── frontend/
│   └── stepindev-quiz-web/
│
├── desktop/
│   └── StepInDev.Quiz.Desktop/
│
├── tests/
│   ├── StepInDev.Quiz.Application.Tests/
│   └── StepInDev.Quiz.Api.Tests/
│
├── StepInDev.Quiz.sln
└── README.md
```

| Project | Role |
| --- | --- |
| `StepInDev.Quiz.Domain` | Entities and domain rules |
| `StepInDev.Quiz.Application` | Use cases, independent of storage and UI |
| `StepInDev.Quiz.Infrastructure` | EF Core, SQLite / PostgreSQL |
| `StepInDev.Quiz.Hosting` | Shared Kestrel composition (desktop and cloud) |
| `StepInDev.Quiz.Api` | Cloud HTTP entry point; serves the SPA in production |
| `stepindev-quiz-web` | Student UI and the online teacher editor |
| `StepInDev.Quiz.Desktop` | Classroom teacher app; hosts Kestrel in-process |
| `StepInDev.Quiz.Application.Tests` | NUnit tests for Domain and Application |
| `StepInDev.Quiz.Api.Tests` | NUnit HTTP/host integration tests |

## Prerequisites

- .NET 10 SDK
- Node.js 24+ (for the Angular app)

## Commands

Restore and build .NET:

```bash
dotnet restore StepInDev.Quiz.sln
dotnet build StepInDev.Quiz.sln
dotnet test StepInDev.Quiz.sln
```

Angular:

```bash
cd frontend/stepindev-quiz-web
npm start
```

Desktop (classroom host):

```bash
dotnet run --project desktop/StepInDev.Quiz.Desktop
```

The window shows the listen URL. Students can call `GET /health` on that host.

API (cloud / local HTTP):

```bash
dotnet run --project backend/StepInDev.Quiz.Api
```
