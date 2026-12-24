// CLI-39, CLI-162: the commands of the `dalan` program, each written once: My apps, My consoles, the guides and the AI prompts take
// them from here, and a test holds /llms.txt to them. Pure, so tests run without a browser.

/** Step 1: the one-line install, for Linux and macOS, and for Windows (PowerShell). */
export function installCommands(siteUrl: string): { unix: string; windows: string } {
  return {
    unix: `curl -fsSL ${siteUrl}/install.sh | sh`,
    windows: `irm ${siteUrl}/install.ps1 | iex`,
  };
}

/** Step 2: log in once with an access key. The server comes from Sites:TunnelUrl, so a test server works the same. */
export function loginCommand(key: string, tunnelUrl = ""): string {
  return `dalan login ${key}${tunnelUrl ? ` --server ${tunnelUrl}` : ""}`;
}

/** CON-28: the one command of the console, run in the project's folder. */
export function consoleSetupCommand(name: string): string {
  return `dalan console setup --name ${name}`;
}

/** CLI-182, AGT-36: the command for a new device on the console's computer (it asks for the sudo password). */
export const passkeyLinkCommand = "dalan passkey link";

/** The program of Claude makes the token of an account of the console with this. */
export const claudeTokenCommand = "claude setup-token";

/** Step 5: the saved sites run in the background and after a restart (AGT-14); status shows them (AGT-15). */
export const serviceCommands = {
  install: "dalan service install", restart: "dalan service restart", status: "dalan status", uninstall: "dalan service uninstall",
};

/** Step 4: one site, or more sites in one agent. */
export function httpCommand(sites: { port: number; name: string }[]): string {
  return "dalan http " + sites.map(site => `${site.port} --name ${site.name}`).join(" ");
}

/** CLI-67: a site name for this user (SITE-02: 3 to 20 of a-z and 0-9, a letter first), from the username, else the name, else `mysite`. */
export function defaultSiteName(user: { username: string | null; name: string }): string {
  for (const source of [user.username, user.name]) {
    const clean = (source ?? "").toLowerCase().replace(/[^a-z0-9]/g, "").slice(0, 20);
    if (/^[a-z][a-z0-9]{2,19}$/.test(clean)) return clean;
  }
  return "mysite";
}
