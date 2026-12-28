import { Browser, BrowserContext, Page, expect, test } from '@playwright/test';

const PASSWORDS = {
  admin: 'Admin@123456',
  manager: 'Manager@123456',
  user: 'User@123456',
};

/** The API allows 10 logins a minute: sign in once for each person in a test, or the tests have to wait */
export async function signIn(
  page: Page,
  username: keyof typeof PASSWORDS,
  password = PASSWORDS[username]
): Promise<void> {
  await page.goto('/login');
  await page.locator('#login-username').fill(username);
  await page.locator('#login-password').fill(password);
  const submit = async () => {
    const answer = page.waitForResponse(r => r.url().endsWith('/auth/login'));
    await page.getByRole('button', { name: 'Sign in' }).click();
    return (await answer).status();
  };
  if ((await submit()) === 429) {
    // Too many tests in this minute: the next one begins soon
    test.setTimeout(test.info().timeout + 61_000);
    await page.waitForTimeout(60_000);
    await submit();
  }
}

let opened: { testId: string; context: BrowserContext }[] = [];

/** A browser of its own for another person, open until the next test needs one */
export async function openAs(
  browser: Browser,
  username: keyof typeof PASSWORDS
): Promise<Page> {
  // Dozens of open pages make the browser so slow that later tests fail
  const { testId } = test.info();
  const old = opened.filter(o => o.testId !== testId);
  opened = opened.filter(o => o.testId === testId);
  await Promise.all(old.map(({ context }) => context.close()));

  const context = await browser.newContext();
  opened.push({ testId, context });
  const page = await context.newPage();
  await signIn(page, username);
  await expect(page).toHaveURL(/\/private\//);
  return page;
}
