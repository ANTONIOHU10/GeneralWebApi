import { expect, test } from '@playwright/test';
import { openAs } from './helpers';

test('an admin creates a project and assigns part of an employee', async ({
  browser,
}) => {
  const page = await openAs(browser, 'admin');
  await page.goto('/private/projects');
  // From the demo company
  await expect(page.locator('#projects tbody')).toContainText(
    'Move to the cloud'
  );

  await page.getByRole('button', { name: 'New project' }).click();
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(page.getByText('Enter an amount greater than 0')).toBeVisible();
  const year = new Date().getFullYear() + 2; // Nobody has another project then
  await page.locator('#project-name').fill('Test project');
  await page.locator('#project-start').fill(`${year}-01-01`);
  await page.locator('#project-end').fill(`${year}-12-31`);
  await page.locator('#project-budget').fill('1000');
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(page).toHaveURL(/\/private\/projects\/\d+$/);
  await expect(page.getByRole('heading', { level: 2 })).toContainText(
    'Test project'
  );

  const team = page.locator('#project-team');
  const assign = async (percent: string) => {
    await team.getByRole('button', { name: 'Assign an employee' }).click();
    await page.locator('#assignment-employee').click();
    await page
      .getByPlaceholder(/search/i)
      .last()
      .fill('Ferrari');
    await page.getByRole('option', { name: /Ferrari/ }).click();
    await page.locator('#assignment-percent').fill(percent);
    await team.getByRole('button', { name: 'Save' }).click();
  };
  await assign('60');
  const row = team.locator('tbody tr', { hasText: 'Ferrari' });
  await expect(row).toContainText('60%');
  await expect(row).toContainText('€');
  // The salary of a year is more than the budget
  await expect(page.getByText('The budget is not enough')).toBeVisible();

  // 60 % and 50 % are more than all of the time
  await assign('50');
  await expect(page.getByText(/more than 100 %/)).toBeVisible();
  await team.getByRole('button', { name: 'Cancel' }).click();
  await expect(row).toHaveCount(1);

  await row.getByRole('button', { name: /^Remove/ }).click();
  await page
    .getByRole('dialog')
    .getByRole('button', { name: 'Delete' })
    .click();
  await expect(team).toContainText('No employees are assigned yet');
  await page.getByRole('button', { name: 'Delete' }).click();
  await page
    .getByRole('dialog')
    .getByRole('button', { name: 'Delete' })
    .click();
  await expect(page).toHaveURL(/\/private\/projects$/);
  await expect(page.locator('#projects')).not.toContainText('Test project');
});

test('managers assign employees but do not change projects, users see none', async ({
  browser,
}) => {
  const manager = await openAs(browser, 'manager');
  await manager.goto('/private/projects');
  await manager.getByRole('link', { name: 'Customer portal' }).click();
  await expect(manager.locator('#project-team tbody')).toContainText('60%');
  await expect(
    manager.getByRole('button', { name: 'Assign an employee' })
  ).toBeVisible();
  await expect(
    manager.getByRole('button', { name: 'Edit project' })
  ).toHaveCount(0);

  const user = await openAs(browser, 'user');
  await expect(user.getByRole('link', { name: 'Projects' })).toHaveCount(0);
});
