import { expect, test } from '@playwright/test';
import { openAs } from './helpers';

test('an admin adds a type of benefit and gives it to an employee', async ({
  browser,
}) => {
  const page = await openAs(browser, 'admin');
  await page.goto('/private/settings');
  const types = page.locator('app-benefit-types');
  const added = types.locator('li', { hasText: 'Language allowance' });
  await types.getByLabel('New type').fill('Language allowance');
  await types.locator('#benefit-type-kind').click();
  await page.getByRole('option', { name: 'The same every month' }).click();
  await types.getByRole('button', { name: 'Add type' }).click();
  await expect(added).toContainText('The same every month');

  await page.goto('/private/employees');
  await page
    .getByPlaceholder(/search/i)
    .first()
    .fill('Fontana');
  await page.getByText('Chiara Fontana').first().click();
  const benefits = page.locator('app-employee-benefits');
  await expect(benefits.locator('tbody tr')).toHaveCount(8);
  const row = benefits.locator('tbody tr', { hasText: 'Language allowance' });

  await benefits.getByRole('button', { name: 'Add benefit' }).click();
  await benefits.getByRole('button', { name: 'Save' }).click();
  await expect(benefits.getByText('Choose a type')).toBeVisible();
  await benefits.locator('#benefit-type').click();
  await page.getByRole('option', { name: 'Language allowance' }).click();
  await benefits.getByLabel('Amount per month').fill('75.5');
  await benefits.getByLabel('From').fill('2027-01-01');
  await benefits.getByRole('button', { name: 'Save' }).click();
  await expect(row).toContainText('€75.5');
  await page.reload();
  await expect(row).toContainText('per month');

  await row.getByRole('button', { name: /^Edit/ }).click();
  await benefits.getByLabel('Amount per month').fill('80');
  await benefits.getByRole('button', { name: 'Save' }).click();
  await expect(row).toContainText('€80');

  // In use it can only be deactivated
  const employee = page.url();
  await page.goto('/private/settings');
  await expect(added).toBeVisible();
  await expect(added.getByRole('button', { name: 'Delete type' })).toHaveCount(
    0
  );

  // As before, because the tests share the company
  await page.goto(employee);
  await row.getByRole('button', { name: /^Delete/ }).click();
  await page
    .getByRole('dialog')
    .getByRole('button', { name: 'Delete' })
    .click();
  await expect(row).toHaveCount(0);
  await page.goto('/private/settings');
  await added.getByRole('button', { name: 'Delete type' }).click();
  await expect(added).toHaveCount(0);
});

test('employees see only their own benefits, and cannot change them', async ({
  browser,
}) => {
  const page = await openAs(browser, 'user');
  const get = (path: string) =>
    page.evaluate(async path => {
      const token =
        localStorage.getItem('access_token') ??
        sessionStorage.getItem('access_token');
      const answer = await fetch(`/api/v1${path}`, {
        headers: { Authorization: `Bearer ${token}` },
      });
      return { status: answer.status, body: await answer.text() };
    }, path);
  const search = await get('/employees?searchTerm=Moretti&pageSize=5');
  const own = search.body.match(/"id":(\d+)/)![1];
  expect((await get('/benefits/types')).status).toBe(403);
  expect((await get(`/employees/${own}/benefits`)).status).toBe(200);
  expect((await get(`/employees/${Number(own) + 1}/benefits`)).status).toBe(
    403
  );

  await page.goto(`/private/employees/${own}`);
  const benefits = page.locator('app-employee-benefits');
  await expect(benefits.locator('tbody tr').first()).toBeVisible();
  await expect(
    benefits.getByRole('button', { name: 'Add benefit' })
  ).toHaveCount(0);
});

test('the statistics divide the benefits by their type', async ({
  browser,
}) => {
  const page = await openAs(browser, 'manager');
  await page.goto('/private/statistics');
  const main = page.locator('#statistics-chart');
  const headcount = page.getByRole('button', { name: /^Headcount/ });
  await page.getByRole('button', { name: /^Benefits(?! per)/ }).click();
  await main.locator('#statistics-split').click();
  await page.getByRole('option', { name: 'By type of benefit' }).click();
  await main.getByRole('button', { name: 'Ranking' }).click();
  await expect(main.locator('.ranking')).toContainText('Meal vouchers');
  // The other metrics are still those of everybody
  await expect(headcount).toContainText(/\b[34]\d\b/);

  // Which the type of a benefit cannot divide
  await headcount.click();
  await expect(main.getByRole('heading', { name: 'Headcount' })).toBeVisible();
});
