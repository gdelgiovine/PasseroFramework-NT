import { chromium } from 'playwright';
import { createServer } from 'node:http';
import { readFile, stat } from 'node:fs/promises';
import { resolve, extname, sep } from 'node:path';

const root = resolve(process.argv[2]);
const mime = {
  '.html': 'text/html', '.js': 'text/javascript', '.mjs': 'text/javascript',
  '.json': 'application/json', '.wasm': 'application/wasm', '.css': 'text/css',
  '.svg': 'image/svg+xml', '.png': 'image/png', '.woff2': 'font/woff2'
};
const server = createServer(async (req, res) => {
  try {
    let path = resolve(root, '.' + decodeURIComponent(new URL(req.url, 'http://localhost').pathname));
    if (path !== root && !path.startsWith(root + sep)) { res.writeHead(403).end(); return; }
    if ((await stat(path)).isDirectory()) path = resolve(path, 'index.html');
    const bytes = await readFile(path);
    res.writeHead(200, {
      'Content-Type': mime[extname(path)] ?? 'application/octet-stream',
      'Cross-Origin-Opener-Policy': 'same-origin',
      'Cross-Origin-Embedder-Policy': 'require-corp'
    }).end(bytes);
  } catch { res.writeHead(404).end(); }
});
await new Promise(r => server.listen(0, '127.0.0.1', r));
let browser;
try {
  browser = await chromium.launch({ headless: true });
  const page = await browser.newPage({ viewport: { width: 1000, height: 800 } });
  const messages = [];
  const errors = [];
  let wasmResponses = 0;
  page.on('console', m => { messages.push(m.text()); console.log(m.type(), m.text()); });
  page.on('pageerror', e => { errors.push(String(e)); console.error(e); });
  page.on('response', r => { if (r.ok() && /\.wasm(?:$|\?)/.test(r.url())) wasmResponses++; });
  async function waitForMarker(marker) {
    const end = Date.now() + 180000;
    while (Date.now() < end) {
      if (errors.length || messages.some(m => m.includes('FAIL F21.2 WinForms browser')))
        throw new Error('Browser runtime failure: ' + errors.join('; '));
      if (messages.some(m => m.includes(marker))) return;
      await new Promise(r => setTimeout(r, 200));
    }
    throw new Error('Missing marker: ' + marker);
  }
  await page.goto('http://127.0.0.1:' + server.address().port, { waitUntil: 'domcontentloaded' });
  await waitForMarker('READY F21.2 WinForms browser');
  // WinForms renders into a native canvas. Use a real pointer interaction, not JS interop.
  const surfaces = (await Promise.all((await page.locator('canvas').all()).map(c => c.boundingBox())))
    .filter(b => b && b.width > 200 && b.height > 200)
    .sort((a,b) => b.width*b.height - a.width*a.height);
  if (!surfaces.length) throw new Error('No visible WinForms canvas');
  const box = surfaces[0];
  await page.mouse.click(box.x + box.width/2, box.y + box.height/2);
  await waitForMarker('PASS F21.2 WinForms browser');
  if (wasmResponses === 0 || errors.length) throw new Error('No successful WASM resource or page errors');
  console.log('PASS Chromium WinForms interaction; WASM responses:', wasmResponses);
} finally {
  await browser?.close();
  await new Promise(r => server.close(r));
}
