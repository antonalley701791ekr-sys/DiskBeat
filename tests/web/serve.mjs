import { readFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { extname } from 'node:path';
import { fileURLToPath } from 'node:url';

// Serve only the static demo and the manual checks. Explicit types avoid Windows
// registry mappings that can serve module scripts as text/plain.
const types = { '.html': 'text/html', '.css': 'text/css', '.js': 'text/javascript',
  '.mjs': 'text/javascript', '.png': 'image/png', '.woff2': 'font/woff2' };
async function serve(req, res) {
  try {
    const { pathname } = new URL(req.url, 'http://localhost');
    const path = pathname === '/docs/' ? '/docs/index.html' : pathname;
    const type = types[extname(path)];
    if (req.method !== 'GET' || !type || !(path.startsWith('/docs/') || path === '/tests/web/browser.html')) {
      return res.writeHead(404).end();
    }
    const body = await readFile(new URL('../..' + path, import.meta.url));
    res.writeHead(200, { 'Content-Type': type }).end(body);
  } catch {
    res.writeHead(404).end();
  }
}

export async function startServer() {
  const server = createServer(serve);
  await new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(0, '127.0.0.1', resolve);
  });
  return { server, origin: `http://127.0.0.1:${server.address().port}` };
}

if (fileURLToPath(import.meta.url) === process.argv[1]) {
  const { origin } = await startServer();
  console.log(`English: ${origin}/docs/?lang=en\n简体中文: ${origin}/docs/?lang=zh\nManual checks: ${origin}/tests/web/browser.html`);
}
