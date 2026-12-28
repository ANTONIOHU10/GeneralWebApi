import { expect, test } from '@playwright/test';
import { signIn } from './helpers';

test('a page of the old version opens after a new one was published', async ({
  page,
}) => {
  let isOld = false;
  // The server answers with index.html for a file that is gone
  await page.route('**/chunk-*.js', async route => {
    const answer = await route.fetch();
    const isBudgetPage = (await answer.text()).includes('app-budgets');
    await (isOld && isBudgetPage
      ? route.fulfill({ contentType: 'text/html', body: '<html></html>' })
      : route.fulfill({ response: answer }));
  });
  await signIn(page, 'admin');
  await expect(page).toHaveURL(/\/private\//);

  isOld = true;
  await page.goto('/private/tasks');
  let loads = 0;
  page.on('request', request => {
    if (request.isNavigationRequest()) {
      loads++;
      isOld = false; // The new version has its files
    }
  });
  await page.getByRole('link', { name: 'Budget' }).click();
  await expect(page.locator('app-budgets table').first()).toBeVisible();
  await expect(page).toHaveURL(/\/private\/budgets$/);
  expect(loads).toBe(1);
});
