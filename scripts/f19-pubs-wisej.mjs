import { chromium } from 'playwright';
const browser = await chromium.launch({ headless: true });
try {
  const page = await browser.newPage({ viewport: { width: 1400, height: 900 } });
  page.on('pageerror', error => console.error(error));
  await page.goto('http://127.0.0.1:5189/Default.html');
  const engine = process.env.PASSERO_PUBS_ORM === 'EF' ? 'EntityFrameworkCore' : 'Dapper';
  await page.getByText('Ready F19 ' + engine, { exact: true }).waitFor({ timeout: 90000 });
  await page.getByRole('button', { name: 'Run F19 test', exact: true }).click();
  await page.getByText('PASS F19 ' + engine, { exact: true }).waitFor({ timeout: 90000 });
  console.log('PASS F19 Wisej ' + engine);
} finally {
  await browser.close();
}
