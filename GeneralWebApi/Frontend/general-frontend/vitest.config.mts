import angular from '@analogjs/vite-plugin-angular';
import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vitest/config';

const src = (path: string) =>
  fileURLToPath(new URL(`./src/${path}`, import.meta.url));

export default defineConfig({
  plugins: [angular({ tsconfig: 'tsconfig.spec.json' })],
  resolve: {
    // Same names as "paths" in tsconfig.json
    alias: [
      { find: /^@core\//, replacement: src('app/core/') },
      { find: /^@features\//, replacement: src('app/features/') },
      { find: /^@layout\//, replacement: src('app/layout/') },
      { find: /^@environments\//, replacement: src('environments/') },
      { find: /^@store\//, replacement: src('app/store/') },
      { find: /^app\//, replacement: src('app/') },
    ],
  },
  test: {
    globals: true,
    environment: 'jsdom',
    include: ['src/**/*.spec.ts'],
    setupFiles: ['src/test-setup.ts'],
    // With summer time, on every computer: mistakes with days show up only there
    env: { TZ: 'Europe/Rome' },
    restoreMocks: true,
  },
});
