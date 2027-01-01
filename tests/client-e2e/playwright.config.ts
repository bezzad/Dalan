// Functional browser checks use Chromium. Individual specs set small viewports where relevant.
import { defineConfig, devices } from "@playwright/test";

// PW_CHROMIUM: a Chromium already on the machine, for a run without the download (CI downloads its own).
const chromium = { ...devices["Desktop Chrome"], launchOptions: process.env.PW_CHROMIUM ? { executablePath: process.env.PW_CHROMIUM } : {} };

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
    { name: "webkit", testMatch: ["dictation.spec.ts", "dictation-offline.spec.ts", "transcription.spec.ts", "ownerIcons.spec.ts", "buttonIcons.spec.ts", "svgCsp.spec.ts", "svgIcons.spec.ts"], use: { ...devices["Desktop Safari"] } },
    { name: "chromium", testIgnore: ["ui-baseline.spec.ts", "speech.spec.ts"], use: chromium },
    // CLI-217 measures speed, so it runs alone after the others: beside them it shared the processor and failed at random.
    { name: "speed", testMatch: "speech.spec.ts", dependencies: ["webkit", "chromium"], use: chromium },
  ],
});
