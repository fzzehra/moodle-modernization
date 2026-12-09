// T-ADV-07 hazırlık/temizlik yapılandırması (depo dışı, yalnız adve2e kabul koşusu). Ortak playwright.config.mjs değişmez.
import { defineConfig } from '@playwright/test';
export default defineConfig({
  testDir: './t07', workers: 1, timeout: 120_000,
  outputDir: '/out/prep-artifacts',
  reporter: [['list']],
  use: { baseURL: process.env.E2E_BASE_URL, trace: 'retain-on-failure' }
});
