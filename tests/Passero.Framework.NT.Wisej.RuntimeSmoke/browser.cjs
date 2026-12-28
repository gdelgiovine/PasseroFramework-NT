const { chromium } = require('playwright');
const path = require('node:path');
(async () => {
  const browser = await chromium.launch({ headless: true });
  const expected = 'PASS F17 ' + (process.env.PASSERO_SMOKE_ORM === 'EF' ? 'EntityFrameworkCore' : 'Dapper');
  const contexts = [];
  try {
    // Separate cookie jars and application instances; both run the full integration probe.
    const viewport = { width: 1440, height: 900 };
    for (let i = 0; i < 2; i++) {
      const options = { viewport };
      if (i === 0 && process.env.PASSERO_SMOKE_CAPTURE === '1')
        options.recordVideo = { dir: path.join(process.env.RUNNER_TEMP || '.', 'f17-video'), size: viewport };
      contexts.push(await browser.newContext(options));
    }
    const pages = await Promise.all(contexts.map(c => c.newPage()));
    await Promise.all(pages.map(async (page, i) => {
      page.on('pageerror', e => console.error('Browser error:', e.message));
      try {
        await page.goto('http://127.0.0.1:5187/Default.html');
        await page.getByRole('button', { name: 'Run F17', exact: true }).click({ timeout: 90000 });
        if (process.env.PASSERO_SMOKE_CAPTURE === '1') {
          const stages = ['loaded', 'next record', 'pending edit', 'validation error', 'saved', 'QBE criteria', 'QBE results', 'QBE builder', 'QBE export'];
          for (let n = 0; n < stages.length; n++) {
            const index = String(n + 1).padStart(2, '0');
            await page.getByText('Capture ' + index + ' - ' + stages[n], { exact: true })
              .filter({ visible: true }).first().waitFor({ timeout: 90000 });
            await page.screenshot({path: path.join(process.env.RUNNER_TEMP || '.', 'f17-capture-' + index + '-' + i + '.png')});
            console.log('Captured F17 ' + stages[n] + ' browser ' + (i + 1));
          }
        }
        const passed = page.getByText(expected, { exact: true }).filter({ visible: true });
        const failed = page.getByText('FAIL F17', { exact: true }).filter({ visible: true });
        await passed.or(failed).first().waitFor({ timeout: 120000 });
        if (await failed.count() || !(await passed.count()))
          throw new Error('F17 runtime failed in browser ' + (i + 1) + '; see server log');
        console.log(expected + ' browser ' + (i + 1));
      } finally {
        await page.screenshot({path: path.join(process.env.RUNNER_TEMP || '.', 'f17-' + i + '.png')}).catch(() => {});
      }
    }));
  } finally {
    await Promise.all(contexts.map(c => c.close()));
    await browser.close();
  }
})().catch(err => { console.error(err); process.exitCode = 1; });
