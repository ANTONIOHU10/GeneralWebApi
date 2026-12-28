import { expect, test } from '@playwright/test';
import { openAs } from './helpers';

test('an admin changes the company settings and finds them in the audit log', async ({
  browser,
}) => {
  const page = await openAs(browser, 'admin');
  await page.goto('/private/settings');
  const days = page.getByLabel('Annual leave (days per year)');
  const save = page.getByRole('button', { name: 'Save' });
  // The button is also disabled while saving
  const saveChanges = async () => {
    const saved = page.waitForResponse(
      response => response.request().method() === 'PUT'
    );
    await save.click();
    expect((await saved).ok()).toBe(true);
  };
  await expect(days).toHaveValue('20');
  await expect(save).toBeDisabled();

  await days.fill('10');
  await expect(page.getByText('from 20 to 60')).toBeVisible();
  await expect(save).toBeDisabled();

  await days.fill('24');
  await page.getByRole('button', { name: 'Add holiday' }).click();
  await page.getByLabel('Name').fill('End-to-end holiday');
  await page.getByLabel('Day', { exact: true }).fill('2026-08-14');
  await saveChanges();
  await page.reload();
  await expect(days).toHaveValue('24');
  await expect(page.getByLabel('Name')).toHaveValue('End-to-end holiday');
  await expect(page.getByLabel('Every year')).toBeChecked();

  // Back to the defaults, because the tests share the company
  await days.fill('20');
  await page.getByRole('button', { name: 'Delete' }).click();
  await saveChanges();
  await page.reload();
  await expect(days).toHaveValue('20');
  await expect(page.getByText('No company holidays')).toBeVisible();

  await page.goto('/private/audit-logs');
  await expect(
    page.getByText('Company settings: changed').first()
  ).toBeVisible();
});
