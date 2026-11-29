# m68: Kiri in the site setup guide

## Why
The owner (2026-11-29): besides Docker, give the commands for Kiri too. Kiri (runkiri.com) is a small
Docker-compatible container runtime for Linux, macOS and Windows; it runs Docker images with its own `kiri`
command (`kiri build`, `kiri run`, `kiri logs`).

## What changes
- CLI-129 (new): the device picker of `/guide/site` has Kiri after Docker. It builds the same image from Dalan's
  `agent.Dockerfile` and runs it with the same flags, with `kiri` in place of `docker`. Step 4 says the restart
  policy keeps it online and its log is `kiri logs dalan`.
- No new setting.
