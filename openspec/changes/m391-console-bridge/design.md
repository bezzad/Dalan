## One console at a time

`dalan run` keeps one `ConsoleProgram`: the inside console (its own file) or the outside one (a file of `console-versions`). Both speak contract v1, listen on the port of the same `store` and get a new proof on each start. The one that runs is ended, and its process is gone, before the other starts. Between them the door is closed: a visitor gets "does not answer", behind the passkey. So no step, also not the way back, has a console without its five checks.

## When it changes

- At a start of `dalan` nothing runs yet, so the wanted console starts at once.
- While it runs, only when the console says it is not `busy` (the rule of CON-67: no work, not used in the last 10 minutes, Automatic update on).

The file and the settings are the same, so accounts, sessions, cookie, address, passkeys and the lock of the computer stay.

## The way back

The outside console is given up when (1) it says no `ready` in `ready_wait` (60 s), (2) it ends before `ready` or cannot start, or (3) it crashes `crashes` (3) times in short runs. Then the inside one runs, and that version is not tried for `failed_wait` (a day); a newer one is. The outside console's own launcher has its own trial and way back for its updates (CON-472) and does not disturb this.

## The copy

`store`, `key` and `audit.sealed` go to `before-outside` in the console's own folder, which no assistant may read, with the same file modes. It is made while no console runs, on each change from inside to outside. Without the copy there is no change. Nothing puts it back by itself: both consoles read `store` version 1.

## The versions

The outside version must be higher than the one inside this `dalan` and than the outside one that is installed. The bridge versions stay below the console's first number (2.230) for that reason; if Dalan's 2.x ever passes the console's newest release, the console has to release a higher number first.

GitHub's address `latest` never gives a draft or a pre-release; a version that is not three numbers is refused too.

## Requests to GitHub

Only with the switch on, only for a person with a console site. No token, no cookie, no name: the request has only a Host. It goes through `proxy` of `dalan.json` when there is one. The answer decides nothing before the signature is checked. The address is a setting for tests and a mirror: https, or this computer's own loopback. It cannot weaken anything, because the keys are in the program.

## The switch

`console_outside` in `dalan.json`: true, false, or missing: the default of this version, a constant that is off now. It is read again every `check_wait` (30 s), so `dalan console outside on` needs no restart. A file that cannot be read keeps the last answer. An older `dalan` ignores it.

## Slim

`Updater` with the v3 door, only for 3.x, and `AutoUpdate` with the launcher's switch and its way back (AGT-26, AGT-30). Until step 7 the door answers with the old door's signed 2.x (AGT-40), which is not a 3.x: nothing happens. A slim version that came back is left alone for `failed_wait`.

## Settings

`console_outside_options` (seconds, all optional): `address` (the releases of `github.com/bezzad/console`), `retry_wait` 3600, `download_wait` 600, `version_wait` 30, `ready_wait` 60, `crashes` 3, `failed_wait` 86400, `check_wait` 30.

## The test

It runs the real programs with no code of either: `dalan` 2.217.0 built from its tag, the bridge, and the newest released console with its real manifest and signature, given by a small server on loopback in GitHub's place. The test cannot sign a Dalan release, so 2.217.0 finds the bridge as its `dalan update` leaves it (the checked file in `versions`, named by `current`). It cannot sign a console release either, so higher but bad releases are unit tests with a test key. A console that is not idle for 10 minutes does not change, so that change without a restart is tested on Linux only.
