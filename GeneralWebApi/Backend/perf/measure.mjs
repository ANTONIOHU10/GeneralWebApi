// Measures how fast the API answers with a lot of data. Start the application with the "Accordo-Perf" profile first:
//   dotnet run -c Release --project src/1-Presentation/GeneralWebApi.WebApi/GeneralWebApi.csproj --launch-profile Accordo-Perf
//   node perf/measure.mjs [--requests 20] [--concurrency 1] [--save before.json] [--compare before.json]
// It only reads. Needs Node 20 or later and no packages.
import { readFileSync, writeFileSync } from 'node:fs';
import { parseArgs } from 'node:util';

const SLOW_MS = 500; // For the 95th percentile
const WARM_UP = 2;
const MAX_MS = 5000; // For each kind of request, after at least MIN_REQUESTS
const MIN_REQUESTS = 5;

const { values: options } = parseArgs({
  options: {
    url: { type: 'string', default: 'http://localhost:5299' },
    requests: { type: 'string', default: '20' },
    concurrency: { type: 'string', default: '1' },
    save: { type: 'string' },
    compare: { type: 'string' },
  },
});
const requests = Number(options.requests);
const concurrency = Number(options.concurrency);
if (!(requests >= 1 && concurrency >= 1)) {
  throw new Error('--requests and --concurrency must be numbers from 1');
}
const before = options.compare
  ? JSON.parse(readFileSync(options.compare, 'utf8')).results
  : {};

// Each request asks for something else, so that nothing is fast only because it was just read
const NAMES = ['rossi', 'fer', 'anna', 'colombo', 'mar', 'de luca', 'giulia'];
const name = i => encodeURIComponent(NAMES[i % NAMES.length]);
const day = offset =>
  new Date(Date.now() + offset * 86_400_000).toISOString().slice(0, 10);

const ENDPOINTS = {
  'Employees: first pages': i => `employees?pageNumber=${i + 1}&pageSize=10`,
  'Employees: page 500 and later': i => `employees?pageNumber=${500 + i}&pageSize=10`,
  'Employees: search by name': i => `employees?searchTerm=${name(i)}&pageSize=10`,
  'Employees: details': i => `employees/${100 + i * 37}`,
  'Employees: hierarchy': i => `employees/${100 + i * 37}/hierarchy`,
  'Employees: reports': () => 'employees/statistics',
  'Statistics: all': () => 'employees/statistics/trend',
  'Statistics: by department': () =>
    'employees/statistics/trend?split=Department',
  'Budget: this year': () => `budgets/${new Date().getFullYear()}`,
  'Benefits: vouchers of a month': i => `benefits/batch?benefitTypeId=4&startDate=2026-06-01&departmentId=${i + 1}`,
  'Projects: first pages': i => `projects?pageNumber=${(i % 20) + 1}&pageSize=10`,
  'Projects: details': i => `projects/${i + 1}`,
  'Contracts: first pages': i => `contracts?pageNumber=${i + 1}&pageSize=10`,
  'Contracts: search by name': i => `contracts?searchTerm=${name(i)}&pageSize=10`,
  'Contracts: ending in 30 days': () => 'contracts/expiring?daysFromNow=30',
  'Contracts: expired': i => `contracts/expired?pageNumber=${i + 1}&pageSize=10`,
  'Approvals: first pages': i => `contracts/approvals?pageNumber=${i + 1}&pageSize=10`,
  'Approvals: counts': () => 'contracts/approvals/status-counts',
  'Approvals: waiting for me': () => 'contracts/approvals/pending?pageSize=10',
  'Leave: this month': i => `leave-requests/search?from=${day(i - 30)}&to=${day(i)}&pageSize=10`,
  'Leave: search by name': i => `leave-requests/search?searchTerm=${name(i)}&pageSize=10`,
  'Leave: to decide': i => `leave-requests/pending?pageNumber=${i + 1}&pageSize=10`,
  'Departments: list': () => 'departments?pageNumber=1&pageSize=10',
  'Audit log: first pages': i => `auditlogs?pageNumber=${i + 1}&pageSize=10`,
  'Audit log: search': i => `auditlogs?searchTerm=contracts/${100 + i}&pageSize=10`,
};

const login = await fetch(`${options.url}/api/v1/auth/login`, {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  // The default account of an empty development database
  body: JSON.stringify({ username: 'admin', password: 'Admin@123456' }),
}).catch(() => {
  throw new Error(`No answer from ${options.url}: start the "Accordo-Perf" profile first`);
});
if (!login.ok) throw new Error(`Login failed: ${login.status}`);
const token = (await login.json()).data.token.accessToken;

async function send(path) {
  const start = performance.now();
  const response = await fetch(`${options.url}/api/v1/${path}`, {
    headers: { Authorization: `Bearer ${token}` },
  });
  const size = (await response.arrayBuffer()).byteLength;
  if (!response.ok) throw new Error(`${response.status} from ${path}`);
  return { ms: performance.now() - start, size };
}

const percentile = (sorted, part) =>
  sorted[Math.max(0, Math.ceil(sorted.length * part) - 1)];

const results = {};
let failed = 0;
console.log(`Up to ${requests} requests each, ${concurrency} at a time\n`);
console.log(
  `${'Request'.padEnd(32)}${'median'.padStart(9)}${'P95'.padStart(9)}${'size'.padStart(10)}${options.compare ? 'P95 before'.padStart(13) : ''}`
);
for (const [title, path] of Object.entries(ENDPOINTS)) {
  try {
    for (let i = 0; i < WARM_UP; i++) await send(path(requests + i));

    const answers = [];
    let next = 0;
    const end = performance.now() + MAX_MS;
    await Promise.all(
      Array.from({ length: concurrency }, async () => {
        while (next < requests && (next < MIN_REQUESTS || performance.now() < end))
          answers.push(await send(path(next++)));
      })
    );

    const times = answers.map(a => a.ms).sort((a, b) => a - b);
    const kilobytes = Math.max(...answers.map(a => a.size)) / 1024;
    const result = { median: percentile(times, 0.5), p95: percentile(times, 0.95), kilobytes };
    results[title] = result;
    const old = before[title];
    console.log(
      title.padEnd(32) +
        `${result.median.toFixed(0)} ms`.padStart(9) +
        `${result.p95.toFixed(0)} ms`.padStart(9) +
        `${kilobytes.toFixed(0)} KB`.padStart(10) +
        (options.compare ? (old ? `${old.p95.toFixed(0)} ms` : '-').padStart(13) : '') +
        (result.p95 > SLOW_MS ? '  SLOW' : '')
    );
  } catch (error) {
    failed++;
    console.log(`${title.padEnd(32)}  FAILED: ${error.message}`);
  }
}

if (options.save) {
  writeFileSync(options.save, JSON.stringify({ requests, concurrency, results }, null, 2));
  console.log(`\nSaved in ${options.save}`);
}
process.exitCode = failed ? 1 : 0;
