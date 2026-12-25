## Contract v1

Written in `docs/CONSOLE-CONTRACT.md`. Decisions behind it:

- **Private pipes.** The console's assistants and shells inherit file descriptors 0, 1 and 2. So the console first moves its two contract pipes to private ones that no program inherits, puts nothing on 0 and sends 1 to 2: a program below it can neither read the first line, nor write an event, nor keep `dalan` waiting. Every log line is therefore on stderr; a stdout line that is no event is a log line too.
- **`busy` is asked.** Knowing whether a Claude session on the PC works starts a process (`claude agents`), so the console does not push it all day: `dalan` writes `{"v":1,"ask":"busy"}` when an update waits and gets the `busy` event back. No answer in time counts as busy.
- **`host` for a console set up before.** `setup` now saves the site's host. An older config has none: `dalan` takes it from the first session's address and saves it, so later starts need no connection first.
- **`update` (optional).** Under the launcher the first line also has Dalan's address and proxy, so ⚙︎ Check for update (CON-53) goes on in the console: it downloads, writes `pending` as before and exits; `dalan` sees `pending` (or a newer installed version) and exits with the code the launcher knows (75 or 3). Without that field the page has no such button, as by hand.
- **A new proof for each start of the console**, not of `dalan`: a console that died can leave nothing that works.
- **Exit 2 ends it** (root, port taken, unreadable store): said once, the other sites go on, as today. The console waits `port_wait` for its port, so one that is still closing after a crash is no reason to give up.
- **Stop**: `dalan` closes stdin; the console says `stopped`, frees the port at once, then closes its chats. Both sides have a limit under the launcher's 10 seconds.

## Settings

`dalan.json`, `console_times` (seconds, optional): `first_wait` 1, `max_wait` 30, `stop_wait` 8, `busy_wait` 15. The console's store: `port_wait` 15, `stop_wait` 8.

## Update and rollback

The update from 2.222 is the normal one: the launcher runs the new `dalan run`, healthy when its tunnel opens (AGT-30), with or without the console. `dalan run` ends its console before it ends itself, so the version that comes next (new or old) finds the port free. An older version ignores the new fields of `dalan.json`.
