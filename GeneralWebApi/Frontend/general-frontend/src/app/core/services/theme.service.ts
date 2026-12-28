// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/theme.service.ts
import { Injectable, signal } from '@angular/core';

/**
 * Available styles. Each one is defined in src/styles/themes/_<name>-style.scss
 * and supports both light and dark mode. The first one is the default, also in index.html.
 */
export const THEME_STYLES = ['modern', 'classic'] as const;
export type ThemeStyle = (typeof THEME_STYLES)[number];

/**
 * Theme Service - the only place that changes the look of the application
 *
 * Two independent choices, stored in the browser:
 * - style: palette, fonts, spacing, sizes, radii and shadows (data-style on <html>)
 * - light or dark mode (data-theme on <html>)
 *
 * A script in index.html sets both before the first paint, by the same rules: change them together.
 */
@Injectable({
  providedIn: 'root',
})
export class ThemeService {
  private readonly STORAGE_KEY_MODE = 'theme';
  private readonly STORAGE_KEY_STYLE = 'theme_style';

  private readonly _isDarkMode = signal(this.getInitialDarkMode());
  private readonly _style = signal<ThemeStyle>(this.getInitialStyle());

  readonly isDarkMode = this._isDarkMode.asReadonly();
  readonly style = this._style.asReadonly();

  constructor() {
    this.apply();
  }

  /**
   * Toggle between light and dark mode
   */
  toggleDarkMode(): void {
    this._isDarkMode.update(isDark => !isDark);
    localStorage.setItem(
      this.STORAGE_KEY_MODE,
      this._isDarkMode() ? 'dark' : 'light'
    );
    this.apply();
  }

  /**
   * Switch the whole application to another style
   */
  setStyle(style: ThemeStyle): void {
    this._style.set(style);
    localStorage.setItem(this.STORAGE_KEY_STYLE, style);
    this.apply();
  }

  /**
   * Use the saved mode, or the system preference on the first visit
   */
  private getInitialDarkMode(): boolean {
    const savedMode = localStorage.getItem(this.STORAGE_KEY_MODE);
    if (savedMode) {
      return savedMode === 'dark';
    }
    return window.matchMedia('(prefers-color-scheme: dark)').matches;
  }

  /**
   * Use the saved style, or the default one if it does not exist (anymore)
   */
  private getInitialStyle(): ThemeStyle {
    const savedStyle = localStorage.getItem(this.STORAGE_KEY_STYLE);
    return THEME_STYLES.find(style => style === savedStyle) ?? THEME_STYLES[0];
  }

  /**
   * Apply the current style and mode to the document. Without transitions: each element
   * has its own duration, so the page would change in pieces
   */
  private apply(): void {
    const root = document.documentElement;
    const mode = this._isDarkMode() ? 'dark' : 'light';
    root.classList.add('theme-switching');
    root.setAttribute('data-style', this._style());
    root.setAttribute('data-theme', mode);
    document.body.className = `${mode}-theme`;

    requestAnimationFrame(() => {
      // Reading a size applies the new colors now, while the transitions are still off
      void root.offsetHeight;
      root.classList.remove('theme-switching');
    });
  }
}
