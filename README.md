<p align="center">
  <img src="docs/images/banner.jpg" alt="Rafiq: a companion for the first six years" width="100%">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-0f5b52" alt=".NET 10">
  <img src="https://img.shields.io/badge/ASP.NET%20Core-MVC-0f5b52" alt="ASP.NET Core MVC">
  <img src="https://img.shields.io/badge/SQL%20Server-EF%20Core%2010-0b7a75" alt="SQL Server with EF Core 10">
  <img src="https://img.shields.io/badge/languages-Arabic%20%7C%20English-ff9f84" alt="Arabic and English">
</p>

<p align="center">
  <a href="docs/RAFIQ_Presentation.pdf"><b>Presentation</b></a> ·
  <a href="docs/RAFIQ_Project_Documentation.pdf"><b>Documentation</b></a> ·
  <a href="#getting-started"><b>Getting started</b></a> ·
  <a href="docs/TECHNICAL-NOTES-AR.md"><b>ملاحظات تقنية بالعربي</b></a>
</p>

**Rafiq** (رفيق, Arabic for “companion”) is a web platform for families in Jordan with children from birth to six years, with **a dedicated space for families of autistic children**. Parents keep one record for each child, play games and activities that suit the child’s age, and turn a worry into a small, calm plan. When they need more help, they book an approved specialist.

It is a graduation project from Orange Coding Academy.

## Support for autistic children

Every autistic child is different, so the family chooses the tools that fit. When parents record an autism diagnosis made by a professional, Rafiq opens a support space for their child:

| Tool | How it helps |
|---|---|
| **First steps after a diagnosis** | Small steps for the first weeks, who can help, and questions to ask |
| **First-then boards** | Two pictures or words, or a whole day in up to six steps, to make changes easier to follow |
| **“Get to know my child” card** | What the child loves, how they communicate, their senses and what calms them, to print or share |
| **Hard and happy moments** | Private notes in the family’s own words |
| **Before and after a visit** | Questions for the specialist and what was agreed |
| **Finding a specialist** | A filter for specialists who mention autism in their profile |

Rafiq is learning support. It does not diagnose or replace specialists.

## Project documents

| Document | What is inside | Open |
|---|---|---|
| Presentation | 7 slides: the problem, the roles, how it works, the features, the technologies and the Business Model Canvas | [PDF](docs/RAFIQ_Presentation.pdf) |
| Project documentation | Requirements, diagrams, database design, testing and results | [PDF](docs/RAFIQ_Project_Documentation.pdf) · [Word](docs/RAFIQ_Project_Documentation.docx) |
| Technical notes (Arabic) | Detailed notes on AI, payments, e-mails and checks | [Markdown](docs/TECHNICAL-NOTES-AR.md) |

## Contents

- [Support for autistic children](#support-for-autistic-children)
- [Features](#features)
- [Games](#games)
- [Screenshots](#screenshots)
- [How it is built](#how-it-is-built)
- [Getting started](#getting-started)
- [Optional services](#optional-services)
- [Automated checks](#automated-checks)
- [Security](#security)
- [Current limits](#current-limits)

## Features

| Parents | Specialists | Administrators |
|---|---|---|
| Child profile, growth, vaccinations and memories | Requests, calendar and working hours | Specialist approvals |
| Three screen games, 49 activities and 95 milestones | Video sessions | Accounts and content |
| “I have a concern”: a short plan for the week | Reports, with an AI draft to review | Payments, refunds and transfers |
| Booking, payment, reports and home practice | Messages and follow-up with families | Support requests and AI settings |
| Notes to Rafiq, answered with small steps to try | Earnings and transfers | Site colours, play ideas and the words of the milestones |

Each role also has its own assistant. The site works in Arabic and English, on phones and computers, in light and dark mode.

## Games

Rafiq has three short games that a parent and child play side by side. The child taps, and the parent reads the words and talks about them.

<p align="center">
  <img src="docs/images/games.jpg" alt="Three games on phones: Shape match, Feelings faces, and Big and small" width="100%">
</p>

| Game | How it is played | Ages |
|---|---|---|
| Shape match | Find the shape that fits the dotted outline | 2 to under 7 |
| Feelings faces | Find the face that matches the feeling, then talk about it | 3 to under 7 |
| Big and small | Tap the big star, then the small one | 2 to under 5 |

- Each game has four rounds and takes about three minutes.
- There is no timer and no score. A wrong tap gets a gentle “let’s try another one”.
- Rafiq saves that the family played, not which answers were right.

For time away from the screen, there are 49 activities to try at home.

## Screenshots

The people in these pictures are demo data.

### On a phone

A bottom bar keeps the main pages close. The colours follow the child, and one button switches between light and dark.

<p align="center">
  <img src="docs/images/phone-light-dark.jpg" alt="Rafiq on four phones: Adam’s activities and Yara’s home page, each in light and dark mode" width="100%">
</p>

### On a computer

| Parent dashboard | A plan from a concern |
|---|---|
| ![Parent dashboard with the next step and the journey](docs/images/parent-dashboard.jpg) | ![This week’s plan with three small steps](docs/images/concern-plan.jpg) |
| **Activities** | **Appointments** |
| ![Activities for the child](docs/images/activities.jpg) | ![Appointments and their steps](docs/images/appointments.jpg) |
| **Games to play on screen** | **Specialist’s report** |
| ![The three games and their ages](docs/images/play-on-screen.jpg) | ![Report with ideas to try at home](docs/images/report.jpg) |
| **Specialist dashboard** | **Admin dashboard** |
| ![Specialist dashboard](docs/images/specialist-dashboard.jpg) | ![Admin dashboard](docs/images/admin-dashboard.jpg) |

<details>
<summary><b>Arabic, on a phone</b></summary>
<br>
<img src="docs/images/arabic-phone.jpg" alt="Three Arabic pages on a phone" width="700">
</details>

## How it is built

```mermaid
flowchart LR
    B["Browser<br>HTML, CSS, JavaScript"] <--> M["ASP.NET Core MVC<br>Controllers and Razor views"]
    M <--> S["Services<br>Business rules"]
    S <--> D[("SQL Server<br>EF Core, Code First")]
    S <--> A["AI<br>Groq, then Ollama"]
    S <--> P["CliQ payments<br>JoPACC sandbox"]
    S --> E["E-mail<br>Gmail SMTP"]
    B <--> V["Video sessions<br>Jitsi"]
```

| Part | Technology |
|---|---|
| Backend | C#, ASP.NET Core MVC, .NET 10 |
| Database | SQL Server, Entity Framework Core 10, migrations |
| Accounts | ASP.NET Core Identity with three roles |
| Frontend | Razor views, HTML, CSS and JavaScript |
| AI | Groq first, with Ollama on the same computer as the backup |
| Checks | Node.js scripts |

<details>
<summary><b>Folder structure</b></summary>

```text
MasterpieceMVC.sln
├── MasterpieceMVC/
│   ├── Controllers/       Pages and form actions for each role
│   ├── Services/          Business rules, AI, payments and e-mails
│   ├── Models/            Database entities and view models
│   ├── Data/              DbContext, migrations and starting data
│   ├── Views/             Razor pages
│   └── wwwroot/           Styles, scripts and pictures
├── tests/                 Automated checks
└── docs/                  Presentation, documentation and pictures
```

</details>

## Getting started

**You need:** the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and SQL Server on Windows. Visual Studio is optional.

**1. Get the code**

```powershell
git clone https://github.com/fatimaT2023/masterpice.git
cd masterpice
```

**2. Create your local settings**

```powershell
Copy-Item MasterpieceMVC/appsettings.Development.example.json MasterpieceMVC/appsettings.Development.json
```

Open the new file and choose the e-mails and passwords of the first three accounts: administrator, parent and specialist. Git ignores this file, so your passwords stay on your computer.

**3. Check the database address**

The default in `MasterpieceMVC/appsettings.json` is `Server=.`, the main SQL Server on your computer. For SQL Server Express, change it to `Server=.\\SQLEXPRESS`.

**4. Run the site**

```powershell
dotnet run --project MasterpieceMVC --launch-profile http
```

Then open <http://localhost:5291>. The first start creates the `RafiqDB` database, its tables and the starting data.

In Visual Studio, open `MasterpieceMVC.sln` and press <kbd>Ctrl</kbd> + <kbd>F5</kbd>.

## Optional services

The site runs without these settings. Keep keys in **user secrets**, never in a file inside the project.

| Service | What it adds | Setup |
|---|---|---|
| Groq | Fast AI answers | `Ai:Groq:ApiKey` |
| Ollama | AI on your own computer | `ollama pull qwen3.5:4b` and `ollama pull gemma3:4b` |
| Gmail | Password reset, invitations and appointment e-mails | `Email:Address` and `Email:AppPassword` (a Google App Password) |
| CliQ sandbox | Trial payments | No key; it needs the internet |

For example:

```powershell
dotnet user-secrets set "Ai:Groq:ApiKey" "your-key" --project MasterpieceMVC
```

With Groq, the text of a request leaves the computer, including the child’s first name and age. With Ollama, it stays on the computer.

## Automated checks

The scripts need Node.js 18 or later, `sqlcmd` and the local `RafiqDB`. They create temporary accounts and delete them at the end.

Start the site, then run from the main folder:

```powershell
node tests/rafiq-check.js http://localhost:5291
node tests/assistant-check.js http://localhost:5291
```

| Script | What it covers | Last result (24 December 2026) |
|---|---|---|
| `rafiq-check.js` | Pages, permissions, booking, payments and AI tools | 114 of 114 passed |
| `assistant-check.js` | Specialist and administrator assistants | 38 of 38 passed |
| `email-check.js` | E-mails, against a fake mail server | 19 of 19 passed |

`email-check.js` needs the site to start with test settings, written at the top of the file.

## Security

- Passwords are hashed, and each role opens only its own pages.
- Every form is protected with an anti-forgery token.
- Prices, dates and permissions are checked on the server. The browser never sends the amount to pay.
- The AI chooses only from actions the site allows, and people confirm changes before they are saved.

## Current limits

- Rafiq runs on a local computer and is not hosted yet.
- Payments use the JoPACC sandbox, so no real money moves.
- New messages appear when the page is opened or refreshed.

## Author and coaches

Built by **Fatima Ehab Tawalbeh** ([@fatimaT2023](https://github.com/fatimaT2023)) as a graduation project at Orange Coding Academy, Irbid, December 2026.

**Coaches:** Mohammed Frehat, Batool Walid and Anfal Dehart.
