// Starts the API on its own, new test databases.
import { execFileSync, spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { ACCOUNTS, FILES, ID_FILE, MAIL, ROOT } from './run-state.ts';

const id = randomBytes(16).toString('hex');
mkdirSync(MAIL, { recursive: true });
writeFileSync(ID_FILE, id);
const tool = join(ROOT, 'tools', 'Vms.Database');
// The release build is used (build it first), so that an API running in Visual Studio or a terminal is not in the way.
const run = (project: string, ...args: string[]): Buffer | string =>
  execFileSync('dotnet', ['run', '-c', 'Release', '--no-build', '--project', project, '--', ...args], { stdio: 'inherit' });
run(tool, 'create-test', id);
run(join(ROOT, 'tools', 'Vms.SeedData'), 'test-accounts', id, ACCOUNTS);
const server = 'Server=.\\SQLEXPRESS;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;Database=';
spawn('dotnet', ['run', '-c', 'Release', '--no-build', '--no-launch-profile', '--project', join(ROOT, 'src', 'Vms.Api')], {
  stdio: 'inherit',
  env: {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: 'Development',
    ASPNETCORE_URLS: 'https://localhost:5543',
    ConnectionStrings__Vms: server + 'VMS_Test_' + id,
    ConnectionStrings__VmsKeys: server + 'VMS_Keys_Test_' + id,
    Mail__Folder: MAIL,
    Documents__Folder: FILES,
    Documents__UploadsPerMinute: '10000',
    Identity__WebAddress: 'http://localhost:4300',
    Identity__AuthRequestsPerMinute: '10000',
  },
}).on('exit', (code) => process.exit(code ?? 1));
