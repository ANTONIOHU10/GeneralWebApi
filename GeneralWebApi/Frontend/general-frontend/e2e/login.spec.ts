import { expect, test } from '@playwright/test';
import { signIn } from './helpers';

test('a wrong password is refused, the right one opens the application', async ({
  page,
}) => {
  await signIn(page, 'admin', 'Wrong@123456');
  await expect(page.getByText(/Invalid username or password/)).toBeVisible();
  await expect(page).toHaveURL(/\/login/);

  await signIn(page, 'admin');
  await expect(page).toHaveURL(/\/private\//);
  await expect(page.getByRole('heading', { name: 'Employees' })).toBeVisible();
});

test('without a login the pages lead to the login', async ({ page }) => {
  await page.goto('/private/employees');
  await expect(page).toHaveURL(/\/login/);
});

test('an employee sees neither the menu nor the data of HR', async ({
  page,
}) => {
  await signIn(page, 'user');
  await expect(page).toHaveURL(/\/private\//);
  const menu = page.locator('app-sidebar');
  await expect(menu.getByText('My Leave')).toBeVisible();
  for (const item of ['Contract Approvals', 'Audit Logs', 'System Monitor']) {
    await expect(menu.getByText(item)).toHaveCount(0);
  }

  const answer = page.waitForResponse(/\/api\/v1\/health$/);
  await page.goto('/private/system-monitor');
  expect((await answer).status()).toBe(403);
});
