import { expect, test } from '@playwright/test';
import { openAs } from './helpers';

test('an employee asks for leave and the manager approves it', async ({
  browser,
}) => {
  const reason = 'End-to-end test';
  const { first, last } = futurePeriod();

  const employee = await openAs(browser, 'user');
  await employee.goto('/private/leave');
  await employee.getByRole('button', { name: 'Request leave' }).click();
  await employee.getByLabel('First day').fill(first);
  await employee.getByLabel('Last day').fill(last);
  await employee.getByLabel('Reason').fill(reason);
  await employee.getByRole('button', { name: 'Request leave' }).click();
  const request = employee.getByRole('row', { name: reason });
  await expect(request).toContainText('Pending');

  const manager = await openAs(browser, 'manager');
  await manager.goto('/private/leave-approvals');
  const waiting = manager.getByRole('row', { name: reason });
  await expect(waiting).toContainText('Luca Moretti');
  await waiting.getByRole('button', { name: 'Approve' }).click();
  await manager
    .getByRole('dialog')
    .getByRole('button', { name: 'Approve' })
    .click();
  await expect(waiting).toHaveCount(0);

  await employee.reload();
  await expect(request).toContainText('Approved');
});

/**
 * Tuesday to Thursday in about ten weeks: after the leave of the demo company,
 * never only holidays, and in one year because the form asks for that
 */
function futurePeriod(): { first: string; last: string } {
  const first = new Date();
  first.setUTCDate(first.getUTCDate() + 70 + ((9 - first.getUTCDay()) % 7));
  const last = new Date(first);
  last.setUTCDate(last.getUTCDate() + 2);
  if (first.getUTCFullYear() !== last.getUTCFullYear()) {
    first.setUTCDate(first.getUTCDate() + 7);
    last.setUTCDate(last.getUTCDate() + 7);
  }
  const day = (date: Date) => date.toISOString().slice(0, 10);
  return { first: day(first), last: day(last) };
}
