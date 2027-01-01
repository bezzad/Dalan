import { execFileSync } from "node:child_process";
import { pathToFileURL } from "node:url";

const casesByArea = {
  public: ["home", "404", "guide-index", "console-product", "console-product-story", "console-product-case",
    "console-product-home", "console-product-home-part", "console-product-showcase"],
  dashboard: ["dashboard-apps", "dashboard-preferences", "admin-users", "admin-settings", "admin-settings-topic", "admin-settings-chips"],
  auth: ["login", "authorize"],
  guides: ["guide-index", "bot-guide", "site-guide", "console-guide", "console-guide-pictures", "console-guide-help", "login-guide", "login-examples"],
  chat: ["chat", "chat-icons", "chat-offline", "chat-menu", "chat-delete", "chat-details", "chat-clear", "chat-cleared"],
  console: ["console-account", "console-active", "console-attach", "console-chat", "console-network", "console-network-new", "console-sessions", "console-settings", "gallery-console", "gallery-console-attach", "gallery-console-files"],
  gates: ["passkey-login", "passkey-register", "site-offline", "site-missing"],
  gallery: ["gallery", "gallery-devices"],
  support: ["support-widget", "support-admin"],
};

// Client modules outside these feature groups can affect more than one surface.
const featurePaths = {
  public: /^client\/src\/(public|flowPicture|consolePage|fromDalan|shots|story|pages|consent|changelog|tunnel|logos)\.ts$/,
  dashboard: /^client\/src\/(settings\/|(?:admin\w*|appPage|apps|builder|bots|agents|panels|siteStats)\.ts$)/,
  auth: /^client\/src\/(login|authorize|next|totp)\.ts$/,
  guides: /^client\/src\/(setup\w*|consoleGuide(?:Text)?|loginGuide|loginDocs|loginReference|flow|osPicker)\.ts$/,
  chat: /^client\/src\/(buttonIcons|buttonFace|svg(?:Clean|Icons)|chat\w*|compose|message\w*|format|viewer|reply\w*)\.ts$/,
  console: /^(?:agent\/Dalan\.Agent\/(?:Console\/(?:web|ui)\/|Dalan\.Agent\.csproj$)|tests\/client-e2e\/console\.spec\.ts$)/,
  gates: /^src\/Sites\/Dalan\.Sites\/(Passkeys\/(?:PasskeyPage\.cs|passkey\.js|language\.js|page\.css|texts\.json)$|Proxy\/SitePages\.cs$|UiStyles\.cs$|Dalan\.Sites\.csproj$)/,
  support: /^client\/src\/support(?:Search)?\.ts$/,
  gallery: /^client\/src\/design-system\.ts$/,
};

const clientShared = ["home", "dashboard-apps", "login", "chat", "gallery"];

export function selectVisualCases(paths, area = "auto") {
  if (area !== "auto") {
    if (!Object.hasOwn(casesByArea, area)) throw new Error(`Unknown UI area: ${area}`);
    return casesByArea[area];
  }

  const cases = new Set();
  if (paths.includes("client/src/ownerIcons.ts") || paths.includes("client/src/iconPreview.ts")) {
    cases.add("dashboard-icons");
    cases.add("dashboard-icons-edit");
    cases.add("dashboard-icons-upload");
  }
  for (const path of paths) {
    if (path === "client/src/settings/topics.ts" || path === "src/Admin/Dalan.Admin/Settings/settings.json") {
      cases.add("admin-settings-button-icons");
    }
    if (path === "client/src/i18n.ts") {
      for (const area of ["dashboard", "auth", "chat", "support", "guides"]) {
        casesByArea[area].forEach(name => cases.add(name));
      }
    }
    if (path.startsWith("client/public/console-shots/")) for (const name of ["console-product", "console-guide-pictures"]) cases.add(name);
    if (path === "client/src/pages.ts" || path === "client/src/consent.ts") {
      for (const name of ["privacy-preferences", "about", "privacy", "faq", "changelog", "contact"]) cases.add(name);
    }
    if (/^client\/src\/(authorize|loginApps|oauthApps)\.ts$/.test(path)) cases.add("authorize-app");
    if (/^client\/src\/(appPage|oauthCard|oauthPolicy)\.ts$/.test(path)) cases.add("dashboard-login");
    if (/^client\/src\/(loginApps|oauthApps|oauthCard|oauthPolicy)\.ts$/.test(path)) {
      cases.add("dashboard-create-login");
      cases.add("dashboard-login-app");
    }
    if (/^client\/src\/(adminShowcase|showcasePictures)\.ts$/.test(path)) for (const name of ["admin-showcase", "admin-showcase-form", "admin-showcase-pictures"]) cases.add(name);
    if (/^client\/(src\/built\.ts|public\/built-with-dalan\.json)$/.test(path)) cases.add("built");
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
