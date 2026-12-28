import { Browser, Page, expect } from '@playwright/test';

const PASSWORDS = {
  admin: 'Admin@123456',
  manager: 'Manager@123456',
  user: 'User@123456',
};

/** The API allows 10 logins a minute: sign in once for each person in a test */
export async function signIn(
  page: Page,
  username: keyof typeof PASSWORDS,
  password = PASSWORDS[username]
): Promise<void> {
  await page.goto('/login');
  await page.locator('#login-username').fill(username);
  await page.locator('#login-password').fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
}

/** A browser of its own for another person */
export async function openAs(
  browser: Browser,
  username: keyof typeof PASSWORDS
): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  await signIn(page, username);
  await expect(page).toHaveURL(/\/private\//);
  return page;
}
