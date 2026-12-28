import { expect, test } from '@playwright/test';
import { openAs } from './helpers';

test('an admin gives the meal vouchers of a month to a department', async ({
  browser,
}) => {
  const page = await openAs(browser, 'admin');
  await page.goto('/private/benefits');
  await page.locator('#batch-type').click();
  await page.getByRole('option', { name: 'Meal vouchers' }).click();
  await page.locator('#batch-department').click();
  await page.getByRole('option', { name: /^Platform/ }).click();
  // A month that no other test uses
  await page.locator('#batch-start').fill('2028-03-10');

  const rows = page.locator('#batch-employees tbody tr');
  await expect(rows).toHaveCount(3);
  await expect(rows.first()).toContainText('23 working days, 0 with leave');
  await expect(page.locator('#batch-amount')).toHaveValue('8'); // The last one
  const give = page.getByRole('button', { name: 'Give benefit' });
  await rows.nth(2).getByRole('checkbox').uncheck();
  await rows
    .nth(1)
    .getByLabel(/^Number/)
    .fill('0');
  await expect(give).toBeDisabled();
  await rows
    .nth(1)
    .getByLabel(/^Number/)
    .fill('20');
  await expect(page.getByText('Total: €344')).toBeVisible();

  await give.click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toContainText('2 employees');
  await dialog.getByRole('button', { name: 'Give benefit' }).click();
  // The new list does not give it to them again
  await expect(page.getByText('Already has it in this period')).toHaveCount(2);
  await expect(page.getByText('1 selected')).toBeVisible();
});

test('a manager gives a bonus to others but not to themselves', async ({
  browser,
}) => {
  const page = await openAs(browser, 'manager');
  await page.goto('/private/benefits');
  await page.locator('#batch-type').click();
  await page.getByRole('option', { name: 'Bonus', exact: true }).click();
  await page.locator('#batch-search').fill('Ferrari');
  await expect(page.locator('#batch-employees tbody')).toContainText('Ferrari');
  await page.locator('#batch-search').fill('Conti');
  await expect(page.locator('#batch-employees tbody')).toContainText(
    'No employees found'
  );

  const user = await openAs(browser, 'user');
  await expect(user.getByRole('link', { name: 'Give benefits' })).toHaveCount(
    0
  );
});
