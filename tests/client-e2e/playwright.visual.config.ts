import { defineConfig, devices } from "@playwright/test";
import base from "./playwright.config";

const viewports = {
  desktop: { width: 1440, height: 900 },
  tablet: { width: 768, height: 1024 },
  mobile: { width: 390, height: 844 },
} as const;

export default defineConfig({
  ...base,
  testMatch: "ui-baseline.spec.ts",
  testIgnore: [],
  timeout: 45_000,
  expect: { timeout: 12_000 },
  outputDir: process.env.DALAN_UI_OUTPUT ?? "test-results-visual",
  use: { ...base.use, serviceWorkers: "block", timezoneId: "UTC" },
  projects: Object.entries(viewports).flatMap(([size, viewport]) => [
    { name: `chromium-${size}`, use: { ...devices["Desktop Chrome"], viewport } },
    { name: `webkit-${size}`, use: { ...(size === "mobile" ? devices["iPhone 15"] : devices["Desktop Safari"]), viewport } },
  ]),
});
