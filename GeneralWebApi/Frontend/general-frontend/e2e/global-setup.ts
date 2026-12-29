import { execFileSync, spawn } from 'node:child_process';
import { closeSync, openSync } from 'node:fs';
import { join, resolve } from 'node:path';

const CONTAINER = 'accordo-e2e-sql';
const PASSWORD = 'E2e_only_2026'; // Of a database that lives as long as the tests
const PROJECT =
  '../../Backend/src/1-Presentation/GeneralWebApi.WebApi/GeneralWebApi.csproj';

/**
 * Starts the application like in production, one program with the built site, on an empty
 * SQL Server in Docker filled with the demo company. Returns the function that removes it.
 */
export default async function globalSetup(): Promise<() => void> {
  const api = resolve('dist/e2e-api');
  execFileSync(
    'dotnet',
    ['publish', PROJECT, '-c', 'Release', '-o', api, '-v', 'quiet', '-nologo'],
    { stdio: ['ignore', 'ignore', 'inherit'] }
  );

  removeDatabase(); // Left over if the last run was killed
  docker(
    ...['run', '-d', '--rm', '--name', CONTAINER, '-p', '127.0.0.1::1433'],
    ...['-e', 'ACCEPT_EULA=Y', '-e', `MSSQL_SA_PASSWORD=${PASSWORD}`],
    'mcr.microsoft.com/mssql/server:2022-latest'
  );

  const log = openSync(join(api, 'e2e.log'), 'w');
  let app: ReturnType<typeof spawn> | undefined;
  const stop = () => {
    app?.kill();
    closeSync(log);
    removeDatabase();
  };

  try {
    await waitFor('SQL Server', () => {
      docker(
        ...['exec', CONTAINER, '/opt/mssql-tools18/bin/sqlcmd', '-C'],
        ...['-S', 'localhost', '-U', 'sa', '-P', PASSWORD, '-Q', 'SELECT 1']
      );
      return true;
    });
    const address = docker('port', CONTAINER, '1433').trim().replace(':', ',');

    app = spawn('dotnet', ['GeneralWebApi.dll'], {
      cwd: api,
      stdio: ['ignore', log, log],
      env: {
        ...process.env,
        ASPNETCORE_ENVIRONMENT: 'Development', // For the default accounts
        ASPNETCORE_URLS: 'http://localhost:7399',
        ASPNETCORE_WEBROOT: resolve('dist/general-frontend/browser'),
        JWT_SECRET: 'only-for-the-end-to-end-tests-000000',
        Database__ConnectionString: `Server=${address};Database=E2e;User Id=sa;Password=${PASSWORD};TrustServerCertificate=True`,
        Database__SeedDemoData: 'true',
        Redis__ConnectionString: '127.0.0.1:1', // Without Redis
        Redis__ConnectTimeout: '200',
        RabbitMq__Enabled: 'false',
        Email__Enabled: 'false',
        // The published API is not beside these folders; Keywords needs no model
        Assistant__Search: 'Keywords',
        // Also when this computer uses a real model
        Assistant__Answers__Provider: 'Simulated',
        Assistant__DocumentsFolder: resolve(
          '../../Backend/src/test/GeneralWebApi.RagEvaluation/Data/policies'
        ),
        Assistant__ModelFolder: resolve(
          '../../Backend/models/multilingual-e5-small'
        ),
      },
    });
    await waitFor(`the application (see ${api}/e2e.log)`, async () => {
      if (app?.exitCode != null) throw new Error('The application stopped');
      return (await fetch('http://localhost:7399/app-config')).ok;
    });
  } catch (error) {
    stop();
    throw error;
  }
  return stop;
}

function docker(...args: string[]): string {
  return execFileSync('docker', args, { encoding: 'utf8', stdio: 'pipe' });
}

function removeDatabase(): void {
  try {
    docker('rm', '-f', CONTAINER);
  } catch {
    // It does not exist
  }
}

async function waitFor(
  what: string,
  isReady: () => boolean | Promise<boolean>
): Promise<void> {
  const end = Date.now() + 90_000;
  while (Date.now() < end) {
    try {
      if (await isReady()) return;
    } catch {
      // Not yet
    }
    await new Promise(done => setTimeout(done, 1000));
  }
  throw new Error(`No answer from ${what}`);
}
