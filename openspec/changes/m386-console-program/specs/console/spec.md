## MODIFIED Requirements

### Requirement: CON-01 One file, zero packages
The console SHALL be part of the agent `dalan` (AGT-01) as `dalan console`, and the same code SHALL build the program `console` (CON-470): one native file per system and CPU. It SHALL use no package: only the .NET base library and P/Invoke to the system, with no Native AOT or trim warning. Its page SHALL be inside the file; nothing loads from another host.

#### Scenario: Built once
- **WHEN** the release builds the agent
- **THEN** it is one file with no warning, and `dalan console info` works from it

### Requirement: CON-80 Sign out
Settings SHALL end with Sign out. After a question it SHALL end the console's login cookie (`POST /api/logout`,
audited), remove what the page keeps on this device (its settings, drafts, the app's cache and service worker), and
SHALL go to Dalan's `/.dalan/logout`, which ends the passkey login, so the next visit needs the passkey again. Behind
another gateway (`auth proxy`), or with the local login (CON-471), it SHALL load the page again. Accounts, sessions and the memory SHALL stay on the PC.

#### Scenario: Sign out on a shared phone
- **WHEN** the owner taps Sign out and agrees
- **THEN** the console's cookie is gone, this device keeps no console data, and the next visit asks for the passkey

#### Scenario: Changed mind
- **WHEN** the owner taps Sign out and cancels
- **THEN** nothing changes

## ADDED Requirements

### Requirement: CON-470 A program of its own
`agent/Dalan.Console` SHALL build the console as the program `console` for the six systems of the agent, with nothing of Dalan's code (ARC-07). It SHALL have every command of `dalan console` but `setup`, and also `start`, `open`, `auth local` and `version`. It SHALL keep contract v1 with `dalan`, and use the same data folders, `DALAN_CONSOLE_*` variables and store as `dalan console`. `dalan` SHALL keep the console inside, with no change for its users.

#### Scenario: In place of the console inside dalan
- **WHEN** the contract test and all of `tests/console` run with `console` in place of `dalan console`
- **THEN** they pass

### Requirement: CON-471 The local login
Without Dalan the program `console` SHALL let in only a browser on the same computer (`auth local`, its default while no provider and no gateway secret are set). `console open` SHALL turn the console on, print a link and open it on a desktop. The link SHALL be on 127.0.0.1, signed, valid once, for `open_ttl` seconds (60), and not after a restart of the console; it SHALL give the cookie. Every request SHALL get 401 when its peer is not loopback, when it has an `X-Forwarded-*`, `Forwarded`, `Via` or `X-Dalan-*` header whatever its value, when its `Host` is not `localhost` or `127.0.0.1` with any port, or when the browser says it is of another page (`Sec-Fetch-Site`). One provider SHALL be on at a time: `prepare` turns the local login off. `dalan console` SHALL have no local login and SHALL refuse a store that says so.

#### Scenario: Log in without Dalan
- **WHEN** a new user runs `console start` and `console open`
- **THEN** the link opens the page, and the same link opened again gets 401

#### Scenario: A tunnel to the port
- **WHEN** a request with a valid cookie or a new link has the header `X-Forwarded-For`, `Via` or `X-Dalan-User`, or the host `mypc.example`
- **THEN** it gets 401 and no cookie

#### Scenario: The console moves behind Dalan
- **WHEN** `console prepare --url https://mypc.example …` runs after a local login
- **THEN** the old cookie and a new link open nothing, and `console open` ends with 1 and names the address

### Requirement: CON-472 The console's own launcher
`console start` SHALL run the version that `current` names in `<local app data>/dalan/console-versions`, first copying itself there. It SHALL hold the console's stdin, so the console ends when the launcher ends in any way. Alone it SHALL start the console again after an error exit (1 s, doubling to 30 s), not after exit code 2. With `--tunnel` it SHALL pass the lines of the contract on and end with the console's exit code, so `dalan` starts it again with a new proof. After exit code 75 with a version in `pending` it SHALL switch to it, with the same first line, and go back when that version does not serve within 60 seconds; that version SHALL be named in `blocked`.

#### Scenario: A bad update
- **WHEN** the console installs 99.0.0 and that version ends at once
- **THEN** the version before runs again with the same first line, and 99.0.0 is in `blocked`

#### Scenario: The launcher is killed
- **WHEN** the launcher gets SIGKILL
- **THEN** no console is left and the port is free within 10 seconds

### Requirement: CON-473 The console's own update
The program `console` SHALL take its updates from the releases of `github.com/bezzad/console`: `manifest.json` and `manifest.sig` of the latest one, then this system's file from the release of that version. It SHALL install nothing unless the signature is right for one of its public keys, the version is a newer `x.y.z`, `contract` is its own, the version is not in `blocked`, and the file has the manifest's SHA-256; a refused file SHALL be deleted. While it has no public key the update SHALL be off: no request, and no button on the page.

#### Scenario: A changed file
- **WHEN** the file in the release is not the one of the signed manifest
- **THEN** it is deleted, nothing waits for the launcher, and the page's button says why

#### Scenario: No key yet
- **WHEN** the program has no public key
- **THEN** `can_update` is false and nothing is asked of GitHub
