import { chromium } from 'playwright';
import { spawn } from 'node:child_process';
import { resolve } from 'node:path';
import { setTimeout as delay } from 'node:timers/promises';

const project = resolve('samples/Passero.Framework.NT.PasseroDemo.Wisej');
const assembly = resolve(project, 'bin/Release/net10.0/Passero.Framework.NT.PasseroDemo.Wisej.dll');
const url = 'http://127.0.0.1:5190/Default.html';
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
  if (process.env.PASSERO_DEMO_SCAFFOLD === '1') {
    const pass = page.getByText('PASS F21.4.6 generated Store editor', { exact: true }).filter({ visible: true });
    const fail = page.getByText(/^Error: /).filter({ visible: true });
    await pass.or(fail).first().waitFor({ timeout: 90000 });
    if (await fail.count() || !(await pass.count())) throw new Error('Generated Store editor failed: ' + (await fail.allTextContents()).join(' | '));
    await page.getByRole('button', { name: 'Close editor', exact: true }).click();
    await pass.waitFor({ state: 'hidden', timeout: 30000 });
    console.log('PASS generated Store editor');
  } else for (const entity of ['Publishers', 'Authors', 'Titles and Authors', 'Titles and Royalties', 'Sales Orders']) {
    await page.getByRole('button', { name: entity, exact: true }).click({ timeout: 90000 });
    await page.getByText('Ready ' + entity, { exact: true }).filter({ visible: true }).waitFor({ timeout: 90000 });
    await page.getByRole('button', { name: 'Test ' + entity, exact: true }).click({ timeout: 45000 });
    const pass = page.getByText('PASS ' + entity, { exact: true }).filter({ visible: true });
    const failed = page.getByText(/^Error: /).filter({ visible: true });
    await pass.or(failed).first().waitFor({ timeout: 90000 });
    if (await failed.count() || !(await pass.count()))
      throw new Error(entity + ' failed: ' + (await failed.allTextContents()).join(' | '));
    await page.getByRole('button', { name: 'Close editor', exact: true }).click();
    try {
      await pass.waitFor({ state: 'hidden', timeout: 30000 });
      // A closed editor must release the launcher, not merely hide the status.
      await page.getByRole('button', { name: entity, exact: true }).click({ trial: true, timeout: 30000 });
    } catch (error) {
      console.error('Close diagnostics:', await page.locator('[name="status"]').filter({ visible: true }).allTextContents());
      throw error;
    }
  }
  console.log('PASS PasseroDemo Wisej ' + process.env.PASSERO_DEMO_ORM + ' reader=' + process.env.PASSERO_DEMO_READER);
} finally {
  try {
    await browser?.close();
  } finally {
    if (host.exitCode === null && !startupError) host.kill();
    await exited;
  }
}
