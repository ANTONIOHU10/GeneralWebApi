# Deployment Guide

How Accordo runs in production and what must be set. For local development see [CLAUDE.md](../../CLAUDE.md), for the demo see the [README](../../README.md).

## What runs

One .NET application. It serves the API under `/api/v1`, the Angular site from `wwwroot`, and runs the background work (emails, reminders) in the same process.

| Service | Needed | Without it |
|---|---|---|
| SQL Server | Yes | The application does not work |
| SMTP server | For emails | Notifications appear only in the application, and passwords cannot be reset by email |
| Redis | No | The data is read from SQL Server every time |
| RabbitMQ | No (off by default) | The application sends the emails itself |

`docker-compose.yml` starts only Redis and RabbitMQ for development. There is no Dockerfile: the application is not deployed as a container.

## Settings

`appsettings.json` contains development values. Set these environment variables in production; two underscores separate the levels of the file. In Azure App Service they are the application settings.

### Required

| Variable | Purpose |
|---|---|
| `Database__ConnectionString` | SQL Server connection string |
| `JWT_SECRET` | Key that signs the logins, at least 32 random characters. Without it every request to the API fails. Never use the one in `launchSettings.json`: it is public. `Authentication__Jwt__SecretKey` is read when this one is not set |
| `TWO_FACTOR_SECRET` | Key that encrypts the data of two-factor authentication, at least 32 random characters. Without it `JWT_SECRET` is used. Never change the one in use: all users with two-factor authentication would be locked out until an admin resets them (for the only admin: delete the row in `UserTwoFactors`) |
| `ANTHROPIC_API_KEY`, `ASSISTANT_API_KEY` | Only when a model writes the answers of the assistant (`Assistant:Answers:Provider`): the first for `Claude`, the second for `OpenAiCompatible` |
| `Email__FrontendBaseUrl` | Address of the site, for example `https://hr.example.com`. The links in the emails start with it; the default is `http://localhost:4200` |
| `Email__SmtpHost`, `Email__SmtpPort`, `Email__SmtpUsername`, `Email__SmtpPassword`, `Email__FromEmail` | Mail server and sender. The default is a Mailtrap sandbox, which delivers nothing to real people. `Email__Enabled=false` turns emails off |

### Only for an empty database

| Variable | Purpose |
|---|---|
| `Database__InitialAdminPassword` | Password of the first `admin` user. Remove it after the first start |

Keep `Database__SeedDefaultUsers`, `Database__SeedDemoData` and `Database__SeedPerformanceEmployees` unset: they create accounts with public passwords.

### Depending on the environment

| Variable | Purpose |
|---|---|
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` behind a proxy (also Azure App Service on Linux). Otherwise all users share the address of the proxy, and with it the limit of 10 logins a minute |
| `FileStorage__BasePath` | Folder of the uploaded files and contract PDFs, see [Files](#files) |
| `Redis__ConnectionString` | Redis server |
| `RabbitMq__Enabled`, `RabbitMq__Host`, `RabbitMq__Username`, `RabbitMq__Password` | Send the emails through RabbitMQ, with more attempts when the mail server fails |
| `Authentication__EnableApiKey`, `Authentication__ApiKey__ValidApiKeys__<Client>` | `true`, and a long random key for each client. A key counts as a login without a role |
| `Cors__Production__AllowedOrigins__0` | Only if a site at another address calls the API |
| `AppName` | Name shown in the pages and the emails (default `Accordo`) |

`ASPNETCORE_ENVIRONMENT` must not be `Development`: that opens the API reference and creates the default users. When it is not set, the application runs as `Production`.

## Build the package

`azure-pipelines.yml` runs on every push to `main`: it checks and tests the code and produces `deploy.zip`. It does not deploy.

By hand, from the `GeneralWebApi` folder:

```bash
cd Frontend/general-frontend
npm ci
npm run build
cd ../../Backend
mkdir -p src/1-Presentation/GeneralWebApi.WebApi/wwwroot
cp -r ../Frontend/general-frontend/dist/general-frontend/browser/. src/1-Presentation/GeneralWebApi.WebApi/wwwroot/
dotnet publish src/1-Presentation/GeneralWebApi.WebApi/GeneralWebApi.csproj -c Release -o ./publish
```

Copy the content of `browser`, not the folder itself, or every page answers 404. For the same reason a ZIP must have `web.config`, `GeneralWebApi.dll` and `wwwroot/index.html` at its root.

## Deploy

1. Back up the database and the files.
2. Publish the package.
   - Azure App Service: `az webapp deploy --resource-group <group> --name <app> --src-path deploy.zip`
   - IIS: install the .NET 9 Hosting Bundle, stop the site, copy the files, start it. The application pool uses "No Managed Code".
3. The first start updates the database by itself (`Database__RunMigrationsOnStartup`). The database user needs `db_datareader`, `db_datawriter` and `db_ddladmin`.
4. Check that you can sign in, then read the log. When the update of the database fails, the application starts anyway and the log says `Database migration on startup failed`.

To go back to an earlier version, restore the database backup too: an older version does not know the newer tables.

On Azure App Service turn on **Always On**. Otherwise the application sleeps when nobody uses it, and reminders and emails wait until the next visit.

## Files

Uploaded files and contract PDFs are on the disk, not in the database. By default they are in `Files`, inside the folder of the application, where a deployment may delete them. Set `FileStorage__BasePath` to a folder outside it that is kept and backed up, and that the application can write to.

Do this before the first upload. The database stores the full path of each file, so files saved earlier are still looked for in the old folder.

## Backup

Back up both, at the same time:

- the SQL Server database
- the folder of the files

Store the secrets separately. A restored database is of no use for two-factor authentication without its `TWO_FACTOR_SECRET`. Backups also contain the data of former employees that was deleted later, so do not keep them longer than necessary.

## Logs and health

The log goes only to the console: read it in the log stream of App Service, or turn on `stdoutLogEnabled` in `web.config` on IIS.

`GET /api/v1/health` shows the state of the database, Redis and RabbitMQ. Redis is shown as unhealthy when it is not used, which is fine. Only managers and admins can read it, so an external monitor cannot call it; `GET /app-config` is public and shows only that the application answers.

## Problems

| What happens | Look at |
|---|---|
| Every page answers 404 | `wwwroot/index.html` is missing or one folder too deep |
| Error 400 "key length is zero", also at `/app-config` | `JWT_SECRET` is missing |
| Nobody can sign in, error 500 | The database cannot be reached, or its update failed (see the log) |
| "Too many requests" for everybody | `ASPNETCORE_FORWARDEDHEADERS_ENABLED` behind a proxy |
| Links in emails open `localhost` | `Email__FrontendBaseUrl` |
| No emails arrive | The SMTP settings (default: Mailtrap), then `Failed to send` in the log |
| Reminders come late | Always On is off |
| Contract PDFs are missing after a deployment | `FileStorage__BasePath` was inside the folder of the application |
