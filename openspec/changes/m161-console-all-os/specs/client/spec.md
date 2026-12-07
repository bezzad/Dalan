## MODIFIED Requirements

### Requirement: CLI-180 The console guide for every system, linked from the guides
`/guide` SHALL show a line with a button to the console guide under the bot and site cards, and the Documentation menu
of My bots, My apps and Access keys SHALL have the console guide. The console guide's install step SHALL have the
system picker (CLI-135) with Linux, Raspberry Pi, macOS and Windows, first the browser's own system when it is one of
them, and each SHALL show its install line (PowerShell on Windows).

#### Scenario: From the guide page
- **WHEN** a visitor opens `/guide`
- **THEN** a button opens `/guide/console`

#### Scenario: Windows
- **GIVEN** the console guide on a Windows browser
- **THEN** the picker has Windows chosen, with the PowerShell install line
- **WHEN** they pick Linux
- **THEN** the Linux install line shows

### Requirement: CLI-162 The console guide
My apps SHALL have a **Console** button that opens `/guide/console`, a setup flow (CLI-111) for a builder: install
the agent (the system picker, CLI-180), make a key and log in, a name and the one command `dalan console setup --name <name>` with Copy,
the passkey link, and a live box that shows an **Open console** button when the site is online. A visitor logs in
first (CLI-66).

#### Scenario: Ready command
- **GIVEN** a builder named `sara` on the console guide
- **WHEN** they make a key
- **THEN** step 3 shows `dalan console setup --name <name>` with the suggested name (CLI-164) and Copy

#### Scenario: Online
- **WHEN** the console site comes online
- **THEN** the live box shows **Open console**, which opens the console site's address
