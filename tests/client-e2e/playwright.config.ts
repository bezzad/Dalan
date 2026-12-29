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
  webServer: { command: "node ../../scripts/speech-pack.mjs --compare && node server.mjs", timeout: 240_000, url: "http://localhost:4173/harness.html", reuseExistingServer: false },
  projects: [
    { name: "webkit", testMatch: ["dictation.spec.ts", "dictation-offline.spec.ts", "transcription.spec.ts"], use: { ...devices["Desktop Safari"] } },
    // PW_CHROMIUM: a Chromium already on the machine, for a run without the download (CI downloads its own).
    { name: "chromium", use: { ...devices["Desktop Chrome"], launchOptions: process.env.PW_CHROMIUM ? { executablePath: process.env.PW_CHROMIUM } : {} } },
  ],
});
