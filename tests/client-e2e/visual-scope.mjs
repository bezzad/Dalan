import { execFileSync } from "node:child_process";
import { pathToFileURL } from "node:url";

const casesByArea = {
  public: ["home", "404", "guide-index", "about", "contact", "faq", "privacy", "privacy-preferences"],
  dashboard: ["dashboard-apps", "dashboard-preferences", "admin-users", "dashboard-bots", "admin-backup"],
  auth: ["login", "authorize"],
  guides: ["guide-index", "bot-guide", "site-guide", "login-guide"],
  chat: ["chat", "chat-offline"],
  console: ["console-chat", "console-settings", "console-sessions"],
  gates: ["passkey-login", "passkey-register", "site-offline", "site-missing"],
  gallery: ["gallery"],
};

// Client modules outside these feature groups can affect more than one surface.
const featurePaths = {
  public: /^client\/src\/(public|pages|consent|changelog|tunnel|logos)\.ts$/,
  dashboard: /^client\/src\/(settings\/|(?:admin\w*|appPage|apps|builder|bots|agents|panels|siteStats)\.ts$)/,
  auth: /^client\/src\/(login|authorize|next|totp)\.ts$/,
  guides: /^client\/src\/(setup\w*|consoleGuide|loginGuide|flow|osPicker)\.ts$/,
  chat: /^client\/src\/(chat\w*|compose|messages|format|viewer|reply\w*)\.ts$/,
  console: /^agent\/Dalan\.Agent\/(Console\/web\/|Dalan\.Agent\.csproj$)/,
  gates: /^src\/Sites\/Dalan\.Sites\/(Passkeys\/(?:PasskeyPage\.cs|passkey\.js)$|Proxy\/SitePages\.cs$|UiStyles\.cs$|Dalan\.Sites\.csproj$)/,
  gallery: /^client\/src\/design-system\.ts$/,
};

const clientShared = ["home", "dashboard-apps", "login", "chat", "gallery"];

export function selectVisualCases(paths, area = "auto") {
  if (area !== "auto") {
    if (!Object.hasOwn(casesByArea, area)) throw new Error(`Unknown UI area: ${area}`);
    return casesByArea[area];
  }

  const cases = new Set();
  for (const path of paths) {
    const feature = Object.keys(featurePaths).find(key => featurePaths[key].test(path));
    if (feature) {
      casesByArea[feature].forEach(name => cases.add(name));
    } else if (path.startsWith("ui/") || path.startsWith("tests/client-e2e/") || path === ".github/workflows/ui-test.yml") {
      [...clientShared, "console-chat", "passkey-login", "site-missing"].forEach(name => cases.add(name));
    } else if (path.startsWith("client/") || path === "src/Dalan.Host/ClientApp.cs") {
      clientShared.forEach(name => cases.add(name));
    }
  }
  return [...cases].sort();
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const [base, head, area] = process.argv.slice(2);
  if (!base || !head) throw new Error("Usage: node visual-scope.mjs BASE HEAD [AREA]");
  const paths = execFileSync("git", ["diff", "--no-renames", "--name-only", "-z", base, head, "--"], { encoding: "utf8" }).split("\0");
  console.log(selectVisualCases(paths, area).join(","));
}
