import { Page, expect, test } from '@playwright/test';
import { openAs } from './helpers';

/** Opens the request of an employee from "My approvals" */
async function openRequest(page: Page, employee: string): Promise<void> {
  await page.goto('/private/approvals');
  await page.getByRole('row', { name: employee }).click();
  await expect(page.getByRole('heading', { name: employee })).toBeVisible();
}

test('a contract becomes active after the manager and the admin approve', async ({
  browser,
}) => {
  const manager = await openAs(browser, 'manager');
  await openRequest(manager, 'Pietro Cattaneo');
  await manager.getByRole('button', { name: 'Approve' }).click();
  await expect(manager.getByText('Approved by manager')).toBeVisible();

  const admin = await openAs(browser, 'admin');
  await openRequest(admin, 'Pietro Cattaneo');
  const contract = admin.getByRole('link', { name: /^#\d+$/ });
  await contract.click();
  await expect(admin.locator('header .facts')).toContainText('Pending');

  await openRequest(admin, 'Pietro Cattaneo');
  await admin.getByRole('button', { name: 'Approve' }).click();
  await expect(admin.getByText('Approved by admin')).toBeVisible();
  await contract.click();
  await expect(admin.locator('header .facts')).toContainText('Active');
});

test('a contract can be rejected only with a reason', async ({ browser }) => {
  const manager = await openAs(browser, 'manager');
  await openRequest(manager, 'Nicole Weber');

  await manager.getByRole('button', { name: 'Reject' }).click();
  await expect(
    manager.getByText('Enter a reason to reject the request')
  ).toBeVisible();

  await manager.getByLabel('Your comment').fill('The salary is not agreed');
  await manager.getByRole('button', { name: 'Reject' }).click();
  await expect(manager.getByText('Rejected by manager')).toBeVisible();
});
