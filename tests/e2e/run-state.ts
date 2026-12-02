import { tmpdir } from 'node:os';
import { join } from 'node:path';

/** Files of this run: the test database ID and the emails. */
export const STATE = join(tmpdir(), 'vms-e2e');
export const ID_FILE = join(STATE, 'id.txt');
export const MAIL = join(STATE, 'mail');
export const ROOT = join(import.meta.dirname, '..', '..');
export const ACCOUNTS = join(MAIL, 'test-accounts.txt');
export const FILES = join(STATE, 'files');
