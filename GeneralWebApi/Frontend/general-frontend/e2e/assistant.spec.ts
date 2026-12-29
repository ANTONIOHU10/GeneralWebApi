import { existsSync } from 'node:fs';
import { expect, test } from '@playwright/test';
import { openAs } from './helpers';

const RAISE = 'yearly pay review raises';

test('the assistant answers only from what the person can read', async ({
  browser,
}) => {
  const user = await openAs(browser, 'user');
  await user.getByRole('link', { name: 'Assistant' }).click();
  await user.locator('#assistant-question').fill(RAISE);
  await user.locator('#assistant-question').press('Enter');
  const answer = user.getByRole('article').first();
  await expect(answer.getByRole('list', { name: 'Sources' })).toBeVisible();
  await expect(answer).not.toContainText('between 2% and 4%');
  await expect(user.getByRole('tab')).toHaveCount(0);

  const manager = await openAs(browser, 'manager');
  await manager.goto('/private/assistant');
  await manager.locator('#assistant-question').fill(RAISE);
  await manager.getByRole('button', { name: 'Ask' }).click();
  await expect(manager.getByRole('article').first()).toContainText(
    'between 2% and 4%'
  );
});

test('an admin chooses the search and compares all three', async ({
  browser,
}) => {
  const page = await openAs(browser, 'admin');
  await page.goto('/private/assistant');
  await expect(page.locator('#assistant-search')).toHaveCount(0);
  await page.getByRole('tab', { name: 'Admin' }).click();
  await page.locator('#assistant-search').click();
  await page.getByRole('option', { name: 'By keywords' }).click();
  await page.getByRole('button', { name: /meal vouchers in Milan/ }).click();
  const answer = page.getByRole('article').first();
  await expect(answer).toContainText('Passages found: By keywords');
  await answer
    .getByText(/Milan.* › Meal vouchers/)
    .last()
    .click();
  await expect(answer.locator('details[open]')).toContainText('8 euro');

  test.skip(
    !existsSync('../../Backend/models/multilingual-e5-small/model.onnx'),
    'The embedding model is not in git'
  );
  test.setTimeout(90_000); // The first search by meaning loads the model
  await answer
    .getByRole('button', { name: 'Compare the three searches' })
    .click();
  await expect(answer.locator('.runs section')).toHaveCount(3, {
    timeout: 60_000,
  });
  await expect(answer.locator('.runs li').first()).toBeVisible();
});
