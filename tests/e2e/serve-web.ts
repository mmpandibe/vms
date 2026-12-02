// Serves the production build of the web app and passes /api on to the test API.
// The development server reloads pages while it prepares packages, which broke tests at random.
import { existsSync, readFileSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { request } from 'node:https';
import { extname, join, normalize } from 'node:path';
import { ROOT } from './run-state.ts';

const FOLDER = join(ROOT, 'web', 'dist', 'web', 'browser');
const TYPES: Record<string, string> = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript',
  '.css': 'text/css',
  '.svg': 'image/svg+xml',
  '.ico': 'image/x-icon',
};
if (!existsSync(join(FOLDER, 'index.html'))) throw new Error('Build the web app first: npm run build');

createServer((req, res) => {
  const path = new URL(req.url!, 'http://localhost').pathname;
  if (path.startsWith('/api/')) {
    const to = request({ host: 'localhost', port: 5543, path: req.url, method: req.method, headers: { ...req.headers, host: 'localhost:4300' }, rejectUnauthorized: false }, (answer) => {
      res.writeHead(answer.statusCode!, answer.headers);
      answer.pipe(res);
    });
    to.on('error', () => res.writeHead(502).end());
    res.on('close', () => to.destroy());
    req.pipe(to);
    return;
  }
  let file = normalize(join(FOLDER, path));
  if (!file.startsWith(FOLDER) || !existsSync(file) || !statSync(file).isFile()) file = join(FOLDER, 'index.html');
  res.writeHead(200, { 'Content-Type': TYPES[extname(file)] ?? 'application/octet-stream' });
  res.end(readFileSync(file));
}).listen(4300, 'localhost');
