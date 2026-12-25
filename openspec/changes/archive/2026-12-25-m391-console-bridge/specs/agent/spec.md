## ADDED Requirements

### Requirement: AGT-42 The console from its own releases
With the switch on (AGT-45) and a console site, `dalan run` SHALL look for the console in the releases of `github.com/bezzad/console` at once and then every `retry_wait` seconds (3600) until it has one that runs. It SHALL install only a full release that is newer than its inside console and the installed one, signed with one of the console's two public keys, of its own contract. Anything else SHALL be deleted and never run. A request SHALL carry no token, no cookie and nothing of the user.

#### Scenario: A good release
- **WHEN** the signature, the version and the contract are right, the SHA-256 of this system's file is the manifest's and the file says this version for `version`
- **THEN** it is kept as the outside console

#### Scenario: GitHub is closed
- **WHEN** the releases do not answer, or answer with an error
- **THEN** the inside console goes on working, the log says why, and it is tried again after `retry_wait`

#### Scenario: A wrong signature or a changed file
- **WHEN** the signature is of another key, or one byte of the file is changed
- **THEN** nothing of it stays and the inside console goes on working

#### Scenario: No newer full release
- **WHEN** the release's version is lower or equal, or is a pre-release such as `2.240.0-rc.1`
- **THEN** it is not downloaded

#### Scenario: The spare key
- **WHEN** a release is signed with the spare key
- **THEN** it is installed like any other

### Requirement: AGT-43 The change to the outside console and back
`dalan run` SHALL run one console at a time, on the same port and settings, by contract v1 with a new proof for each start: the outside one when it is installed and the switch is on, else the inside one. It SHALL change at its own start or when the running console is not busy, after a copy of `store`, `key` and `audit.sealed`. When the outside one does not hold, the inside one SHALL run again. No request SHALL reach a console without its checks at any moment.

#### Scenario: It does not hold
- **WHEN** the outside console says no `ready` in `ready_wait` seconds (60), ends before it, or crashes `crashes` times (3) in short runs
- **THEN** it is ended, the inside one runs, and that version is not tried for `failed_wait` seconds (a day)

#### Scenario: No copy
- **WHEN** the copy of the settings cannot be written
- **THEN** the inside console stays

#### Scenario: From 2.217.0
- **GIVEN** a console site of `dalan` 2.217.0 with an account, a project and a session, and a logged in browser
- **WHEN** it updates to the bridge, the switch is turned on and the outside console starts
- **THEN** the same browser is still logged in at the same address and sees the same account, project and session

#### Scenario: The outside console hangs
- **WHEN** the outside console never says `ready`
- **THEN** after 60 seconds it is ended and the inside console answers

#### Scenario: Work goes on
- **WHEN** the outside console is installed while a chat works
- **THEN** the inside console stays until it is idle

#### Scenario: While it changes
- **WHEN** requests come without the proof or without the passkey time during the change or the way back
- **THEN** none of them ever gets the console

### Requirement: AGT-44 From the bridge to the slim dalan
Under the launcher and with the switch on, while the outside console is ready, or with no console site, `dalan run` SHALL look at the v3 door (AGT-40) every `retry_wait` seconds. It SHALL take only a version 3 or higher, with the checks and the switch of AGT-26 and AGT-30, when the console is not busy. A version that came back SHALL be left alone for `failed_wait` seconds.

#### Scenario: The door is empty
- **WHEN** the v3 door gives a 2.x
- **THEN** nothing is downloaded, also when that 2.x is newer

#### Scenario: Only the inside console works
- **GIVEN** the v3 door has 3.0.0
- **WHEN** the outside console is not installed or did not hold
- **THEN** `dalan` stays the bridge

#### Scenario: No console site
- **GIVEN** a `dalan` with only the site `shop` and the switch on
- **WHEN** the v3 door has 3.0.0
- **THEN** it becomes 3.0.0 when it is idle, with no console downloaded

### Requirement: AGT-45 The switch of the outside console
`console_outside` in the config file SHALL turn AGT-42 to AGT-44 on or off; without it this version's default counts, which is off. Off, `dalan` SHALL make no request to the console's releases, write no file for it and run the inside console as before. `dalan console outside on` and `off` SHALL set it with no restart; `dalan console outside` SHALL say the switch, which console was ready last and what happened last.

#### Scenario: Off
- **WHEN** a console site runs without `console_outside` in its config file
- **THEN** there is no request to the releases and no folder for an outside console

#### Scenario: Back by hand
- **GIVEN** the outside console runs
- **WHEN** the user runs `dalan console outside off` and starts `dalan` again
- **THEN** the inside console runs with the same accounts and sessions
