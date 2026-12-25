// Functional browser checks use Chromium. Individual specs set small viewports where relevant.
import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: ".",
  testMatch: "*.spec.ts",
  testIgnore: "ui-baseline.spec.ts",
  timeout: 30_000,
  forbidOnly: true,
  reporter: "list",
  use: { baseURL: "http://localhost:4173", trace: "off" },
  webServer: { command: "node server.mjs", url: "http://localhost:4173/harness.html", reuseExistingServer: false },
  projects: [
    // TEMPORARY (m387): how WebKit, the iPhone's engine, meets the end of the sign-in. Removed before the merge.
    { name: "webkit", testMatch: "consoleSignIn.spec.ts", use: { ...devices["iPhone 15"] } },
    // PW_CHROMIUM: a Chromium already on the machine, for a run without the download (CI downloads its own).
    { name: "chromium", testMatch: ["consoleSignIn.spec.ts", "consoleUpload.spec.ts"], use: { ...devices["Desktop Chrome"], launchOptions: process.env.PW_CHROMIUM ? { executablePath: process.env.PW_CHROMIUM } : {} } },
  ],
});
