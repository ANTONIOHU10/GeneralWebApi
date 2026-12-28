import { expect, test } from '@playwright/test';
import { openAs } from './helpers';

test('a manager chooses a metric, a chart and keeps it on the board', async ({
  browser,
}) => {
  const page = await openAs(browser, 'manager');
  await page.goto('/private/statistics');
  const main = page.locator('#statistics-chart');
  const board = page.locator('.board article');
  await expect(board).toHaveCount(4);
  // About 40 people in the demo company
  await expect(page.getByRole('button', { name: /^Headcount/ })).toContainText(
    /\b[34]\d\b/
  );

  // The keyboard reads the values, and the last ones are those of today
  await main.locator('.plot').focus();
  await page.keyboard.press('End');
  await expect(main.locator('.tip')).toContainText('Year before');

  // A ranking compares groups, and an average cannot be stacked
  await page.getByRole('button', { name: /^Average yearly salary/ }).click();
  await main.getByRole('button', { name: 'Ranking' }).click();
  await expect(
    main.getByRole('heading', { name: 'Average yearly salary · By department' })
  ).toBeVisible();
  await expect(main.locator('.ranking dt').first()).toBeVisible();
  await expect(main.getByRole('button', { name: 'Areas' })).toBeDisabled();

  await main.getByRole('button', { name: 'Add to board' }).click();
  await expect(board).toHaveCount(5);
  await page.reload();
  await expect(board).toHaveCount(5);
  await board.first().getByRole('button', { name: /^Open/ }).click();
  await expect(
    main.getByRole('button', { name: 'On the board' })
  ).toBeDisabled();

  await page.getByRole('button', { name: /^Hires/ }).click();
  await main.getByRole('button', { name: 'Table' }).click();
  await expect(main.locator('tbody tr').first()).toBeVisible();
  await expect(main.locator('tfoot td')).toHaveCount(14);
});
