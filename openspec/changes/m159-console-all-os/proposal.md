# m159: the console on Linux, macOS and Windows

## Why
Owner (2026-12-07): on Windows `dalan console setup` said "works on Linux for now". The console must work on every
system the agent runs on, with the same steps, and the guide and docs must show every system.

## What changes
- CON-82: the agent proves itself to the console with a secret header that lives only in its memory (made at each
  start, sent only on the console site). It replaces the Linux-only `/proc/net/tcp` check, which stays only for a
  console run by hand in another process on Linux.
- CON-81: the console runs on Linux, macOS and Windows: `dalan console setup`; the data key (a 0600 file on Linux and
  macOS, sealed with DPAPI for this Windows user); the terminal (a pty on Linux and macOS, ConPTY on Windows, default
  shell PowerShell); `claude` and `codex` found on PATH with Windows' own extensions (an npm `.cmd` runs its real
  program); folders compared the Windows way (`\`, any case).
- CON-28: "on Linux" goes; the root check is for Linux and macOS.
- CON-04: Windows keeps the key with DPAPI.
- CLI-180: every system of the console guide shows its install line (PowerShell on Windows); no "Soon".
- docs/CONSOLE.md quick start for every system; the console README.

## Not changing
- No new setting. `shell` (the console setting) defaults to PowerShell on Windows.
- Known limit: finding a Claude already running a session on the PC reads `/proc`, so on macOS and Windows it finds none.
