import { chromium } from 'playwright';
import { spawn } from 'node:child_process';
import { resolve } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

const project = resolve('samples/Passero.Framework.NT.Pubs.Wisej');
const assembly = resolve(project, 'bin/Release/net10.0/Passero.Framework.NT.Pubs.Wisej.dll');
const url = 'http://127.0.0.1:5189/Default.html';
// Launch the actual compiled host directly (no shell or child dotnet-run process).
const host = spawn('dotnet', [assembly], { cwd: project, stdio: 'inherit' });
let startupError;
host.on('error', error => { startupError = error; });
const exited = new Promise(resolve => host.once('close', resolve));
let browser;
try {
  let ready = false;
  for (let attempt = 0; attempt < 60; attempt++) {
    if (startupError) throw startupError;
    if (host.exitCode !== null) throw new Error('Wisej host exited: ' + host.exitCode);
    try {
      const response = await fetch(url, { signal: AbortSignal.timeout(2000) });
      if (response.ok) { ready = true; break; }
    } catch { /* Wait for the loopback host to start. */ }
    await delay(1000);
  }
  if (!ready) throw new Error('Wisej host did not become ready.');
  browser = await chromium.launch({ headless: true });
  const page = await browser.newPage({ viewport: { width: 1400, height: 900 } });
  page.on('pageerror', error => console.error(error));
  await page.goto(url);
  const engine = process.env.PASSERO_PUBS_ORM === 'EF' ? 'EntityFrameworkCore' : 'Dapper';
  const run = page.getByRole('button', { name: 'Run F19 test', exact: true });
  const readyLabel = page.getByText('Ready F19 ' + engine, { exact: true }).filter({ visible: true });
  const passed = page.getByText((process.env.PASSERO_PUBS_REPORT === '1' ? 'PASS F19 RDL ' : 'PASS F19 ') + engine, { exact: true }).filter({ visible: true });
  const failed = page.getByText(/^Error: /).filter({ visible: true });
  try {
    await readyLabel.waitFor({ timeout: 90000 });
    // Normal pointer interaction: an overlay must not be bypassed.
    await run.click({ timeout: 45000 });
    await passed.or(failed).first().waitFor({ timeout: process.env.PASSERO_PUBS_REPORT === '1' ? 180000 : 90000 });
    if (await failed.count() || !(await passed.count()))
      throw new Error('F19 runtime failed: ' + (await failed.allTextContents()).join(' | '));
    console.log('PASS F19 Wisej ' + engine + ' ' + process.platform + (process.env.PASSERO_PUBS_REPORT === '1' ? ' RDL' : ''));
  } catch (error) {
    // Print the actual visible message if the runtime blocks interaction.
    const messages = await page.locator('[name="message"]').filter({ visible: true }).allTextContents();
    console.error('Visible Wisej messages:', JSON.stringify(messages));
    const box = await run.boundingBox().catch(() => null);
    if (box) {
      const hit = await page.evaluate(({x,y}) => {
        const element = document.elementFromPoint(x,y);
        return element && { tag: element.tagName, name: element.getAttribute('name'),
          role: element.getAttribute('role'), text: (element.textContent || '').slice(0, 500) };
      }, { x: box.x + box.width / 2, y: box.y + box.height / 2 }).catch(() => null);
      console.error('Run F19 pointer target:', JSON.stringify(hit));
    }
    throw error;
  }
} finally {
  try {
    await browser?.close();
  } finally {
    if (host.exitCode === null && !startupError) host.kill();
    await exited;
  }
}
