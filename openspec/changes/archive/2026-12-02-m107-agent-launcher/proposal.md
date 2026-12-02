# m107: the agent's launcher and versions folder (console prerequisite 1.5)

## Why
Decision 7 of m100: the agent updates itself and goes back to the old version when the new one fails. That needs a small
launcher that runs one version from a versions folder and watches it (design section 6). The same launcher fixes a gap
of AGT-14: on Windows the Run key starts the agent at log-on but nothing starts it again after a crash.

## What changes
- AGT-25 (from m100, now with its test): `dalan start` is the launcher. It keeps `<local app data>/dalan/versions/`
  (Linux `~/.local/share`, macOS `~/Library/Application Support`, Windows `%LOCALAPPDATA%`): on first start it copies
  itself to `versions/<version>/` and writes `current`. It runs that file as `dalan run` (the sites, as `start` did
  before), forwards its output (so the Windows log and journald keep working), and starts it again after an error exit:
  1, 2, 4 ... 30 seconds, back to 1 after a run of a minute. Ctrl+C or SIGTERM stops the agent (SIGTERM on Linux and
  macOS, so it ends its session, AGT-13), then the launcher.
- `dalan run` runs the saved sites with no launcher; the help lists it.
- Windows: `taskkill` gets `/T`, so stopping the launcher also stops its agent; the install text says a crash is
  restarted now.
- The rollback after a bad update moves from AGT-25 to a new rule AGT-30, built with the update (m100 task 2.2).
- No new setting. The server is not changed.
