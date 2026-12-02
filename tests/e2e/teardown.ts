// Removes only the two test databases this run created, and its emails.
import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync, readdirSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { FILES, ID_FILE, MAIL, ROOT } from './run-state.ts';

export default function teardown(): void {
  if (!existsSync(ID_FILE)) return;
  const id = readFileSync(ID_FILE, 'utf8').trim();
  execFileSync('dotnet', ['run', '-c', 'Release', '--no-build', '--project', join(ROOT, 'tools', 'Vms.Database'), '--', 'drop-test', id], { stdio: 'inherit' });
  for (const file of readdirSync(MAIL)) if (file.endsWith('.txt')) rmSync(join(MAIL, file));
  rmSync(FILES, { recursive: true, force: true });
  rmSync(ID_FILE);
}
