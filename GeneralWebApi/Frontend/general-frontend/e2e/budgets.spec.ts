import { expect, test } from '@playwright/test';
import { openAs } from './helpers';

test('an admin divides a budget among the departments', async ({ browser }) => {
  const page = await openAs(browser, 'admin');
  await page.goto('/private/budgets');
  const table = page.locator('#budget-departments tbody');
  await expect(table).toContainText('€');

  // The demo company has no budget for this year
  const year = String(new Date().getFullYear() - 2);
  await page.locator('#budget-year').click();
  await page.getByRole('option', { name: year }).click();
  await page.getByRole('button', { name: 'Create budget' }).click();
  const save = page.getByRole('button', { name: 'Save' });
  await expect(save).toBeDisabled();
  // Also with a long table
  await page.setViewportSize({ width: 1280, height: 600 });
  await expect(save).toBeInViewport();
  await page.getByRole('button', { name: 'Fill in' }).click();
  await expect(page.locator('#budget-total')).not.toHaveValue('');
  await expect(save).toBeEnabled();

  const support = page.getByLabel(/^Budget of .*Support.* for the year/);
  await support.fill('99000000');
  await expect(
    page.getByText('more than the budget of the company')
  ).toBeVisible();
  await expect(save).toBeDisabled();
  await support.fill('12000');
  await page
    .getByRole('button', { name: /^Budget of .*Support.* by month/ })
    .click();
  const january = page.locator('.months .amount').first();
  await expect(january).toHaveValue('1000');
  await january.fill('4000');
  await expect(support).toHaveValue('15000');
  await save.click();

  const row = table.locator('tr', { hasText: 'Support' });
  await expect(row).toContainText('€15,000');
  await page.reload();
  await page.locator('#budget-year').click();
  await page.getByRole('option', { name: year }).click();
  await row.getByRole('button').click();
  await expect(page.locator('#budget-months tbody tr').first()).toContainText(
    '€4,000'
  );
});

test('managers see the budget but cannot change it, users do not see it', async ({
  browser,
}) => {
  const ask = async (username: 'manager' | 'user') => {
    const page = await openAs(browser, username);
    const send = (method: string) =>
      page.evaluate(async method => {
        const token =
          localStorage.getItem('access_token') ??
          sessionStorage.getItem('access_token');
        const answer = await fetch('/api/v1/budgets/2026', {
          method,
          headers: {
            Authorization: `Bearer ${token}`,
            'Content-Type': 'application/json',
          },
          body: method === 'PUT' ? '{"total":1}' : undefined,
        });
        return answer.status;
      }, method);
    return { page, statuses: [await send('GET'), await send('PUT')] };
  };
  const manager = await ask('manager');
  expect(manager.statuses).toEqual([200, 403]);
  await manager.page.goto('/private/budgets');
  await expect(manager.page.locator('#budget-departments')).toBeVisible();
  await expect(
    manager.page.getByRole('button', { name: 'Edit budget' })
  ).toHaveCount(0);

  const user = await ask('user');
  expect(user.statuses).toEqual([403, 403]);
  await expect(user.page.getByRole('link', { name: 'Budget' })).toHaveCount(0);
});
