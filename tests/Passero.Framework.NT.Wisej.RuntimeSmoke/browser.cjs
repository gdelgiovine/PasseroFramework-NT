const { chromium } = require('playwright');
const path = require('node:path');
(async () => {
  const browser = await chromium.launch({ headless: true });
  const expected = 'PASS F17 ' + (process.env.PASSERO_SMOKE_ORM === 'EF' ? 'EntityFrameworkCore' : 'Dapper');
  try {
    // Separate cookie jars and application instances; both run the full integration probe.
    const contexts = await Promise.all([browser.newContext(), browser.newContext()]);
    const pages = await Promise.all(contexts.map(c => c.newPage()));
    await Promise.all(pages.map(async (page, i) => {
      page.on('pageerror', e => console.error('Browser error:', e.message));
      try {
        await page.goto('http://127.0.0.1:5187/Default.html');
        await page.getByRole('button', { name: 'Run F17', exact: true }).click({ timeout: 90000 });
        await page.getByText(expected, { exact: true }).waitFor({ timeout: 120000 });
        console.log(expected + ' browser ' + (i + 1));
      } finally {
        await page.screenshot({path: path.join(process.env.RUNNER_TEMP || '.', 'f17-' + i + '.png')}).catch(() => {});
      }
    }));
  } finally { await browser.close(); }
})().catch(err => { console.error(err); process.exitCode = 1; });
