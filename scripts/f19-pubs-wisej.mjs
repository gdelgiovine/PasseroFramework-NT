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
  await page.getByText('Ready F19 ' + engine, { exact: true }).waitFor({ timeout: 90000 });
  await page.getByRole('button', { name: 'Run F19 test', exact: true }).click();
  await page.getByText('PASS F19 ' + engine, { exact: true }).waitFor({ timeout: 90000 });
  console.log('PASS F19 Wisej ' + engine + ' ' + process.platform);
} finally {
  try {
    await browser?.close();
  } finally {
    if (host.exitCode === null && !startupError) host.kill();
    await exited;
  }
}
