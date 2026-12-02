# m117: turn the console on from Dalan (console stage 4)

## Why
Owner (2026-12-02): "the user must turn the console on easily from Dalan". Today it takes eight commands and two
terminals (`projects add`, `auth dalan`, `url`, `enable`, `serve`, `dalan http`, `passkey on`, keep it running).
Owner's choice: one button in Dalan that gives one ready command; the PC itself is needed once, because the console
runs Claude with full access on it (a remote switch was declined: a stolen Dalan login could open Claude on the PC).

## What changes
- `dalan console setup [--name NAME] [--no-service]` (CON-28): on the PC, once. It keeps the site (SITE-24), sets it
  to "only me, with my passkey" (SITE-29), points the console at it (`url`, `auth dalan`, `enable`), adds the current
  folder as a project when there is none, saves the site in the agent's config as the console site, installs the
  service (AGT-14), and prints the passkey link when the user has no passkey yet. Running it again keeps the site.
- The agent serves the console itself (CON-29): `dalan run` (so the service) starts the console's server inside the
  agent when a saved site is the console site. No second terminal, no `dalan console serve`.
- Dalan (CLI-162): My apps gets a **Console** button; it opens `/guide/console`: install the agent, make a key, the
  name, then the one ready command (key and name filled in), then a live box that turns into **Open console** when
  the console site is online.
- Linux only for now (the `auth dalan` check reads `/proc`); macOS and Windows stay in m100.
- `docs/CONSOLE.md`, `docs/PAGES.md`, `docs/UI.md` follow.

No new setting.
