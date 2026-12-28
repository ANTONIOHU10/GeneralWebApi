import { Page, expect, test } from '@playwright/test';
import { signIn } from './helpers';

const COLORS = ['color', 'background-color', 'border-top-color', 'fill'];

/** Elements that still have another color shortly after the switch than when everything is still */
function switchAndCountLate(page: Page): Promise<string[]> {
  return page.evaluate(async properties => {
    const read = () =>
      new Map(
        [...document.querySelectorAll('body, body *')].map(element => {
          const style = getComputedStyle(element);
          return [
            element,
            properties.map(p => style.getPropertyValue(p)).join(),
          ];
        })
      );
    const frame = () => new Promise(done => requestAnimationFrame(done));

    document.querySelector<HTMLElement>('app-header .theme-toggle')!.click();
    await frame();
    await frame();
    const early = read();
    await new Promise(done => setTimeout(done, 1500));
    const late = read();
    return [...early]
      .filter(
        ([element, colors]) => late.has(element) && late.get(element) !== colors
      )
      .map(
        ([element]) => `${element.tagName}.${element.getAttribute('class')}`
      );
  }, COLORS);
}

test('light and dark mode change the whole page at once', async ({ page }) => {
  await signIn(page, 'admin');
  await expect(page.getByRole('heading', { name: 'Employees' })).toBeVisible();
  await page.waitForLoadState('networkidle');

  const root = page.locator('html');
  await expect(root).toHaveAttribute('data-theme', 'light');
  expect(await switchAndCountLate(page)).toEqual([]);
  await expect(root).toHaveAttribute('data-theme', 'dark');
  await expect(root).toHaveCSS('color-scheme', 'dark');
  expect(await switchAndCountLate(page)).toEqual([]);
  await expect(root).toHaveAttribute('data-theme', 'light');
});

test('a reload shows the saved mode before the application starts', async ({
  page,
}) => {
  await page.goto('/login');
  const light = await background(page);
  await page.evaluate(() => localStorage.setItem('theme', 'dark'));

  // Without its scripts the application never starts: only index.html is left
  await page.route(/\.js$/, route => route.abort());
  await page.reload();
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
  await expect(page.locator('html')).toHaveAttribute('data-style', 'modern');
  expect(await background(page)).not.toBe(light);
});

function background(page: Page): Promise<string> {
  return page.evaluate(() => getComputedStyle(document.body).backgroundColor);
}
