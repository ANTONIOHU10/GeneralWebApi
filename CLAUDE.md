# GeneralWebApi

HR / contract management system, shown to users as **Accordo** (`AppName` in `appsettings.json`); code, folders and database keep the name GeneralWebApi: .NET 9 Web API + Angular 19 SPA, SQL Server, Redis, RabbitMQ.
The code lives in the nested `GeneralWebApi/` folder; all paths below are relative to the repo root.

## Commands

Backend (`GeneralWebApi/Backend`):

```bash
dotnet build GeneralWebApi.sln
dotnet test src/test/GeneralWebApi.UnitTests
dotnet run --project src/1-Presentation/GeneralWebApi.WebApi/GeneralWebApi.csproj --launch-profile Accordo-Test
dotnet ef migrations add <Name> --project src/4-Infrastructure/GeneralWebApi.Integration --startup-project src/1-Presentation/GeneralWebApi.WebApi
```

- Use the `Accordo-Test` profile (development database, https://localhost:7297, Scalar UI at `/scalar/v1`). Unlike `http` it sets `JWT_SECRET`, and the frontend proxy targets it.
- For demonstrations and screenshots use the `Accordo-Demo` profile: it fills a database of its own (`GeneralWebApiDemo`) with an invented company (`DemoDataSeeder`) and leaves the development database alone. It runs without RabbitMQ and emails. Delete that database to start again.
- To measure the speed use the `Accordo-Perf` profile with `-c Release`, on port 5299: it fills `GeneralWebApiPerf` (`PerformanceDataSeeder`, about a minute at the first start) with 10,000 employees and the rest in proportion (`Database:SeedPerformanceEmployees`), always the same, and runs without Redis, so that the database is measured. Then `node perf/measure.mjs` in `Backend` shows median and P95 of the main requests; `--save before.json` and later `--compare before.json` show what a change did. A new list with many rows belongs in its `ENDPOINTS`. `npm run start:perf` shows the same data in the site, on port 4201.
- `dotnet run --project src/test/GeneralWebApi.RagEvaluation` measures the search in documents for the AI assistant: 18 invented policies, 30 questions, and correct, recall and MRR for each `IRetriever` in `Program.cs`. Run it once with `-- download` to get the embedding model (475 MB, to `Backend/models`, not in git; `GeneralWebApi.Embeddings` runs it on this computer); without it only the simplest search is measured. What the API uses too (`IRetriever`, reading and splitting) is in `Services/Assistant` of Application, which never refers to the evaluation. A question names the words of the document that answer it (`quote`), never a passage number, so it stays valid when the splitting changes; whoever changes a policy must keep the quotes. The best so far is `VectorRetriever` with the title of the document in every passage; keywords (BM25) and the fusion of both (RRF) are not better, so do not tune them on these few questions. Access and replaced versions are checked before the search (`Policy.CanBeFound`). The similarity of vectors does not show that there is no answer: wrong passages often score higher than right ones. Never put real documents there. The next steps are in `docs/ROADMAP.md`.
- Needs SQL Server on `localhost:1433`, which is NOT in `docker-compose.yml` (that only has Redis and RabbitMQ).
- `appsettings.json` deliberately keeps the development credentials (local SQL Server, Mailtrap sandbox); do not remove them. Production values come from environment variables.
- Startup applies EF migrations. If the Users table is empty it seeds `admin` / `manager` / `user` only when `Database:SeedDefaultUsers` is true (Development); elsewhere set `Database:InitialAdminPassword` to create the first admin.
- `GeneralWebApi.IntegrationTests` needs external services: `TestContainer/` needs Docker, `LocalTests/` boots the real app with the Development config and writes to the local database, except `EndpointAuthorizationTests`, which needs nothing.

Frontend (`GeneralWebApi/Frontend/general-frontend`):

```bash
npm start          # http://localhost:4200, proxies /api and /app-config to :7297
npm run build
npm run lint
npm run format
npm test           # unit tests, a few seconds
npm run e2e        # end-to-end tests, needs Docker
```

Unit tests (Vitest) are `*.spec.ts` beside the code, for logic that is easy to get wrong: days, sessions, forms, translations. They run in the time zone of Rome; `src/testing/translation.ts` shows keys instead of texts. All four languages must have the same keys, and every key in the code must exist.

End-to-end tests are in `e2e/` (Playwright; first run `npx playwright install chromium`). They build the site and the API, start them on port 7399 with a temporary SQL Server and the demo company, and remove everything afterwards. After a build, `npx playwright test` is enough. The tests share that company, so each uses its own employee; more than 10 logins a minute make them wait for the next one.

Git hooks (husky, enabled by `npm install` in this folder) run on every commit: ESLint and Prettier on the staged frontend files, commitlint on the message.

## Backend layout (`GeneralWebApi/Backend/src`)

- `1-Presentation`: `GeneralWebApi.WebApi` (controllers, middleware, `Program.cs`), `GeneralWebApi.Contracts` (auth requests/responses, validators, `ApiResponse<T>`)
- `2-Application`: `Features/<Entity>` (MediatR commands, queries, handlers), `Services`, DTOs, AutoMapper mappings
- `3-Domain`: entities, enums, constants
- `4-Infrastructure`: `Integration` (EF Core DbContext, configurations, repositories, migrations, seeds), `Identity` (JWT, API key), `Caching` (Redis), `Email`, `GeneralWebApiMessaging` (MassTransit), `FileOperation`, `HttpClient`, `Logging` (Serilog)
- `5-Shared`: common helpers

Typical request flow: controller -> MediatR handler -> application service -> repository -> `ApplicationDbContext`.

Things to know:

- Application references Integration directly, so this is not strict Clean Architecture.
- There are two `UserService` classes: `GeneralWebApi.Identity` (login, tokens, passwords) and `GeneralWebApi.Application` (user CRUD).
- Deletes are soft (`IsDeleted`), with no global query filter. In repositories, query through `GetActiveEntities()` / `GetActiveAndEnabledEntities()`. The base `GetAllAsync` and `GetByIdAsync` include deleted rows unless overridden.
- Every repository write calls `SaveChangesAsync` itself; there is no unit of work. To save two entities together, set the navigation property (e.g. `user.Employee = new Employee`) and save once.
- The exception middleware turns `KeyNotFoundException` into 404, `InvalidOperationException` into 400 and `UnauthorizedAccessException` into 401 with their message, anything else into 500 without details. Controllers catch only to answer 403. Never return `ex.Message` of an unknown exception.
- The role and permission tables (`/roles`, `/permissions`) are only stored and checked by no endpoint; their pages are not in the menu.
- Role policies: `AdminOnly`, `ManagerOrAdmin`, `UserOrAdmin` (excludes Manager), `AllRoles`.
- Salaries, addresses, contracts and their approvals: Admin and Manager see all, others only their own (and contracts they approve), through `IPersonalDataService`. A new endpoint that returns them must use it.
- A contract becomes `Active` only through its approval or an admin. A manager who changes the terms of an active one sets it back to `Pending` (`ContractService.UpdateAsync`). `Contract.Version` and `ContractApproval.Version` are concurrency tokens: save an approval only through `SaveWithContractAsync`, in one `SaveChangesAsync` with its contract, and create notifications after it.
- Limits of Italian law for fixed terms and probation are in `ContractTermRules`. Errors cannot be saved, warnings only inform because the collective agreement can say otherwise. Saved terms are checked again only when they change. A new issue code needs its text in `contracts.issues` of all four languages. `FixedTermReason` (own needs) has a legal deadline that is often moved: `CompanySettings.OwnReasonsUntil`.
- Requests are limited for each user or address (`RateLimiterExtension`): `Default`, and `Login` for endpoints where a password or code can be guessed.
- `GET /document/files/download/{id}` gives users only images (the photos of the others); other files are for managers and admins.
- `/health` is for managers and admins (`cleanup` only for admins). Without a login it answers 401, which is enough for the frontend to see that the server is there.
- Controllers require login by default (`MapControllers().RequireAuthorization()`); public endpoints need `[AllowAnonymous]`, test-only ones `[DevelopmentOnly]`.
- Contract PDFs are `ContractFile` rows, read through `/contracts/{id}/files`. Never store them as `FileDocument`: every manager can download those. Their folder `Files/contracts` is not in git.
- Export of personal data (`GET /employees/{id}/personal-data`, GDPR): a ZIP for admins and the employee, not for managers; each one is written to the audit log. A new table or column with data of a person must be added to `PersonalDataExportRepository`, without secrets and without data of others.
- Data of former employees (`/data-retention`, admins only): deleted for good in two steps, `CleanUp` and `Anonymize`, after the periods in the company settings. Only an admin who confirms starts them, never a job, and `Employee.DataHoldReason` stops them. A new table or column with data of a person, also a copy in a log or a notification, must be added to `DataRetentionRepository`; it uses `ExecuteUpdate`/`ExecuteDelete` on purpose, so that the history and the audit log get no new copies.
- `ContractReminderWorker` looks every hour for active contracts whose `RenewalReminderDate` has come and tells admins and managers once (`RenewalReminderSentAt`). Code that changes the end or reminder day must set it back to null.
- Responses are wrapped in `ApiResponse<T>`.
- `RequestLoggingBehavior` logs the duration of every MediatR request (Debug, or Warning from 1 s) and never its content.
- Leave requests (`Features/Leave`): the direct manager (`Employee.ManagerId`) or an admin decides, whatever the manager's role is. `LeaveRequest.Version` is a concurrency token, checked on every update. Approving or cancelling annual leave changes `LeaveBalance` (one row per employee and year, created by the first approval, days from the company settings) in the same `SaveChangesAsync`. Working days leave out weekends, national holidays (`ItalianHolidays`) and the company holidays (patron saint, closures), and are stored with the request; half a day is `DayPart` on a request of one day and counts 0.5. The frontend counts the same way in `leave-period.ts`. The search (`SearchAsync`) projects straight to a DTO; follow it for new read-only lists.
- Job, pay and status history (`EmploymentChange`): `EmployeeRepository.UpdateAsync` adds a row in the same save when one of these fields changes, so change them only through it (never `ExecuteUpdate`). The first change also stores the previous values with `EffectiveDate` null. Rows are never edited; dates in the future or before the latest change are refused.
- Checklists for people who start or leave (`Features/Onboarding`): `EmployeeRepository` creates and moves them in the same save as the hire or termination date, so change these dates only through it. An account created by registration gets none. The items are in `ChecklistTemplates`; a new key needs its text in `onboarding.items` of all four languages. Admin and Manager see all; the direct manager, whatever the role, sees the direct reports and completes only the `Manager` items. `ChecklistReminderWorker` tells them once per item.
- Employees ask for a new phone or address (`Features/SelfService`, `/contact-changes`); an admin or manager decides, never on their own request. `ContactChangeRequest` stores only the changed fields (null means unchanged), one open request per employee (unique index), and is approved in the same save as the employee. The answers of the write endpoints and the notifications contain no address or number, so that no extra copies are kept.
- Import of new employees from Excel (`EmployeeImportService`, `/employees/import`): nothing is stored between the preview and the confirmation, the file is sent and checked twice, and only the rows confirmed by the user are saved, all in one save. Rules of the fields come from `CreateEmployeeDtoValidator`. A new column goes in `EmployeeImportFile` (names in four languages); a new issue code needs its text in `employees.import.issues`. The preview is left out of the audit log because it is full of personal data.
- Emails about business changes go through the outbox: `IOutboxRepository.Enqueue` before the save of the change, then `OutboxWorker` sends them (RabbitMQ, or SMTP directly when it is disabled). A new message type needs a case in `OutboxDispatcher`. A message can arrive twice, so its email is sent through `IEmailDeduplicator.SendOnceAsync` with a key that every copy shares.
- Two-factor authentication (`TwoFactorService` in Identity, `/auth/two-factor`): codes of an authenticator app, optional for each user. `LoginAsync` then returns only a token for the second step; every new way to sign in must ask `ITwoFactorService` too. The keys are encrypted with `TWO_FACTOR_SECRET` (or `JWT_SECRET`), the recovery codes are hashed, and attempts and codes are counted by conditional updates in `UserTwoFactorRepository`. A wrong code is 400, never 401, which the frontend takes for an expired session. Requests under this path are audited without content, and only admins see who uses it.
- An employee whose `TerminationDate` is over cannot sign in or renew a session (`IUserRepository.HasLeftAsync`, asked by `LoginAsync`, `CompleteTwoFactorLoginAsync` and `RefreshTokenAsync`; a new way to sign in must ask it too). The last day still works, the status does not matter, and who comes back needs the date cleared. The account is not deleted, and an access token already given lasts until it expires (60 minutes).
- Cached in Redis: the first page of the department and position selects and the unfiltered employee count (`CacheKeys`). Code that writes these tables must remove the key.
- Rules that a company changes itself (`/company-settings`, admins only): read them through `ICompanySettingsService`, never from `IOptions`. `SystemSettings` has only the values that differ from the default (`Leave` and `DataRetention` in `appsettings.json`, `ContractTermRules`), company holidays have their own table. Every setting is registered in `CompanySettingsService.Settings` with its limits, which the settings page repeats. Not cached, so that a change applies at once; the service writes the audit log with the old values. Secrets, connections and technical parameters stay in the configuration.
- Benefits besides the salary (`Features/Benefits`, `/benefits`, `/employees/{id}/benefits`): admins define the types (`BenefitType`), managers and admins give them to employees (`EmployeeBenefit`), but managers never to themselves; everybody sees only the own ones. `BenefitType.Kind` says what an amount means (once, every month, or for one piece) and never changes. `Key` is only for the four types of the migration, whose names are in `benefits.names`; a new name removes it. A type in use can only be deactivated. Gross amounts, no taxes or payslips. `/benefits/batch` gives one benefit to many employees (at most 2,000, all in one save): the preview says who has it already in the month or period, and `TrySaveBatchAsync` locks the type and refuses the save when somebody else has got it since then. The number of meal vouchers is only an estimate, because there is no attendance: working days without days of approved leave, half days too.
- Budgets of the departments (`Features/Budgets`, `/budgets/{year}`): one `Budget` a year with amounts by department and month (`DepartmentBudget`); admins change it, managers only see it, because a small department shows a salary. For the same reason the answer of the save has no costs. Costs are never stored: `BudgetRepository.GetWithCostsAsync` calculates them for the days of work, with the past from `EmploymentChange` and benefits in the present department, only in the currency of the budget. Months to come are the same calculation with what is known today. Contributions are an estimated percentage of the salaries (`CompanySettings.ContributionPercent`, 0 until an admin enters it). A department counts only its direct employees.
- Projects (`Features/Projects`, `/projects`, `/project-assignments`): a budget for the whole time, and employees with a percentage of their working time (`ProjectAssignment`). Admins change projects, managers also assign employees, users see nothing. On no day more than 100 % for all projects of an employee: save an assignment only through `ProjectRepository.TrySaveAsync`, which locks the employee while it checks. Costs are never stored: the part of the days and of the percentage of what the employee costs, by the rules in `EmploymentCosts`, shared with the budgets of the departments, which do not depend on projects. The answers of changes have no costs.
- Assistant (`Services/Assistant`, `POST /assistant/questions`, page `features/assistant`): answers from the policies in `Assistant:DocumentsFolder`. `Assistant:Answers:Provider` chooses who writes them: `Simulated` (default, free), `Claude` or `OpenAiCompatible` (OpenAI, or Ollama on this computer), all behind `IAnswerWriter` in `GeneralWebApi.AnswerModels`. A new provider needs its value in `AnswerProvider`, its settings and check in `AnswerSettings`, its case in `AddAnswerModels` and its line in the comment of `appsettings.json`. All get the same `AnswerInstructions`, and an answer that names no passage counts as no answer (`GroundedAnswer`). Keys come only from the environment (`ANTHROPIC_API_KEY`, `ASSISTANT_API_KEY`). Tests use a fake service and never a paid one; the comparison of searches sends `onlySearch`, so that no model is asked. The page keeps the questions only until it is left, and admins can compare all searches there. `Assistant:Search` in `appsettings.json` is `Vectors`, `Keywords` or `Hybrid`; only an admin can choose another one for a single question and sees all the passages found. A new strategy needs its value in `SearchStrategy`, its case in `AssistantSearch`, its line in the comment of `appsettings.json`, and `SEARCHES` and `assistant.searches` in the frontend. Without the model in `Assistant:ModelFolder` only `Keywords` works; there is no silent change to another search. Admins and managers read the documents with the access `manager`, every other role only those for all. Questions are left out of the audit log.
- Employee reports (`GET /employees/statistics`): grouped in SQL by `EmployeeRepository.GetStatisticsAsync`, kept in Redis for 10 minutes and not removed by changes. Never add up salaries of different currencies.
- Statistics page (`GET /employees/statistics/trend`, `features/statistics`): the API sends sums for each of 36 months and group (`WorkforceTrendRepository`), so periods, quarters, ratios and the year before are calculated in `workforce-metrics.ts` without new requests. Department, type and salary of the past come from `EmploymentChange`; city, leave, benefits and contracts use the present group. Who left without a termination date or a known day is not counted. Leave, salaries, benefits, contracts and cities are only for managers and admins. The split `BenefitType` has only the benefits, no other metric (`isSplitAllowed`). A new metric needs its sums there, an entry in `METRICS` and its texts; ratios and averages must not be stacked. The chart colors are in the light and dark theme.

## Frontend layout (`GeneralWebApi/Frontend/general-frontend/src/app`)

- `core` (HTTP services, interceptors, guards, runtime config), `Shared/components/base` (in-house `app-base-*` UI kit), `features/<entity>`, `layout`, `contracts` (API models)
- Every page is a file of its own: a new route in `private.routes.ts` needs `loadComponent`, never `component`. After a new version is published, an open old page cannot find its files: `handlePageLoadError` then loads the address again.
- NgRx (`store/`) covers only employee, department and position, through facades; its state is registered in `private.routes.ts`. Other features call services directly.
- Education, certifications and identity documents share one page (`features/employee-documents`). What differs is in `document-kinds.ts`: a field added there appears in the form and in the details.
- Services extend `BaseHttpService`, which unwraps `ApiResponse<T>` to `T`.
- The API base URL and the application name are loaded at startup from `/app-config`, falling back to `environments/*`.
- Look and light/dark mode are switched only through `ThemeService`. In SCSS, `$primary-500`, `$spacing-4` etc. are CSS variables: use `with-alpha($color, 0.3)`, not `rgba()`, and no hard-coded colors, sizes or radii (see `docs/frontend/STYLE_ARCHITECTURE.md`).
- Path aliases (`@core`, `@features`, ...) are in `tsconfig.json`. UI strings are in `src/assets/i18n`.

## Conventions

- Commit messages: `Feat: ...`, `Fix: ...`
- Code comments are in English.
- All documentation lives in the root `docs/` (index: `docs/README.md`). Keep it small: update an existing doc instead of adding one, and do not write per-change, migration or debugging docs.
- `docs/ROADMAP.md` lists unfinished features. Overview docs may overstate what exists; check the code.
