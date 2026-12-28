# Accordo

An HR and contract management system for Italian companies: employees, contracts with approvals, leave, onboarding and personal data under the GDPR. Built with .NET 9, Angular 19 and SQL Server.

![Dashboard](./GeneralWebApi/Preview/dashboard.png)

All people and data in the screenshots are invented.

## What it does

**Contracts**
- Approval in several steps. The contract and its approval are saved together, and two people who decide at the same time cannot overwrite each other.
- Italian terms (CCNL, level, probation, reason of a fixed term) with checks of the legal limits. What the law forbids cannot be saved; what a collective agreement may allow is only a warning.
- PDF files, and reminders before a contract ends.

**Employees**
- History of job, salary and status with effective dates: what did this person earn in March?
- Checklists for people who start or leave, with items for HR and for the direct manager.
- Import from Excel with a check of every row and a preview before anything is saved.
- Employees ask for a new phone or address, HR approves.

**Leave**
- Requests, approval by the direct manager and yearly balances.
- Italian public holidays, company holidays and half days are counted.

**Pay and planning**
- Benefits besides the salary, one by one or for a whole department, with an estimate of the monthly meal vouchers.
- Yearly budgets of the departments and budgets of projects, compared with what the employees really cost.
- Statistics with a choice of metrics, charts and filters.

**Privacy and security**
- Export of a person's data as a ZIP, and removal of former employees' data in two confirmed steps.
- Optional two-factor authentication with recovery codes, limits on login attempts, and an audit log.
- Three fixed roles: Admin, Manager and User. Employees see only their own salary and contracts, plus the contracts they approve.

The interface is in English, Italian, Spanish and Chinese, has two styles (Modern and Classic) with light and dark mode, and works on phones.

## Screenshots

| | |
|---|---|
| **Contract with a legal warning**<br>![Contract](./GeneralWebApi/Preview/contract_detail.png) | **Contract approvals**<br>![Approvals](./GeneralWebApi/Preview/contract_approvals.png) |
| **Employee with job and salary history**<br>![Employee](./GeneralWebApi/Preview/Employee_detail.png) | **Employees**<br>![Employees](./GeneralWebApi/Preview/employees.png) |
| **Onboarding checklist**<br>![Onboarding](./GeneralWebApi/Preview/onboarding.png) | **Team leave**<br>![Team leave](./GeneralWebApi/Preview/team_leave.png) |
| **Employee reports**<br>![Reports](./GeneralWebApi/Preview/employee_reports.png) | **Data of former employees**<br>![Former employees](./GeneralWebApi/Preview/former_employees.png) |
| **Dark mode**<br>![Dark mode](./GeneralWebApi/Preview/dark_mode.png) | **On a phone**<br><img src="./GeneralWebApi/Preview/mobile_leave.png" alt="My leave on a phone" width="240"> |

## Try the demo

You need the .NET 9 SDK, Node.js 20 or later, and Docker. Run the commands from the root of the repository.

1. Start SQL Server and Redis:

   ```bash
   docker run -d --name accordo-sql -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD=Accordo_2026 -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest
   docker compose up -d redis
   ```

2. Start the backend. The first start creates the database and fills it with an invented company of 39 people:

   ```bash
   dotnet dev-certs https --trust
   dotnet run --project GeneralWebApi/Backend/src/1-Presentation/GeneralWebApi.WebApi/GeneralWebApi.csproj --launch-profile Accordo-Demo -- --Database:ConnectionString="Server=localhost,1433;Database=GeneralWebApiDemo;User Id=sa;Password=Accordo_2026;TrustServerCertificate=True"
   ```

3. Start the frontend in a second terminal and open http://localhost:4200:

   ```bash
   cd GeneralWebApi/Frontend/general-frontend
   npm install
   npm start
   ```

| Username | Password | Sees |
|---|---|---|
| `admin` | `Admin@123456` | everything |
| `manager` | `Manager@123456` | employees, contracts and the leave of the team |
| `user` | `User@123456` | own leave, details and contracts |

These accounts are for local use only. The API reference is at https://localhost:7297/scalar/v1. The demo runs without RabbitMQ and sends no emails.

## How it is built

- **Backend:** ASP.NET Core, Entity Framework Core, MediatR, FluentValidation, MassTransit with RabbitMQ, Redis, Serilog
- **Frontend:** Angular with its own set of base components, NgRx; every page is downloaded only when needed
- **Tests:** unit tests of both parts (xUnit and Vitest), integration tests on a real SQL Server started by Testcontainers, and end-to-end tests of the main workflows in a real browser with Playwright

```
GeneralWebApi/
├── Backend/src/
│   ├── 1-Presentation/     Controllers and middleware
│   ├── 2-Application/      Commands, queries and business rules
│   ├── 3-Domain/           Entities
│   ├── 4-Infrastructure/   Database, login, cache, email, messaging, files
│   ├── 5-Shared/           Common helpers
│   └── test/
└── Frontend/general-frontend/
docs/                       Documentation
```

A few decisions worth a look:

- **Concurrency:** version columns on contracts, approvals and leave requests turn a silent overwrite into a clear message.
- **Emails after the save:** emails about business changes are written to an outbox in the same save as the change, so none is lost or sent for a change that failed.
- **No automatic deletion:** personal data is removed only when an admin confirms it for each person.

```bash
cd GeneralWebApi/Backend
dotnet test src/test/GeneralWebApi.UnitTests
dotnet test src/test/GeneralWebApi.IntegrationTests --filter "FullyQualifiedName~TestContainer"   # needs Docker

cd ../Frontend/general-frontend
npm test                          # unit tests
npx playwright install chromium   # only the first time
npm run e2e                       # needs Docker, removes everything it starts
```

## Documentation

Partly in Chinese: [index](./docs/README.md), [API](./docs/backend/API_Documentation.md), [deployment](./docs/backend/Deployment_Guide.md), [roadmap](./docs/ROADMAP.md).

## License

Proprietary software. This is a personal project.
