## ADDED Requirements

### Requirement: CLI-162 The console guide
My apps SHALL have a **Console** button that opens `/guide/console`, a setup flow (CLI-111) for a builder: install
the agent (Linux), make a key and log in, a name and the one command `dalan console setup --name <name>` with Copy,
the passkey link, and a live box that shows an **Open console** button when the site is online. A visitor logs in
first (CLI-66).

#### Scenario: Ready command
- **GIVEN** a builder named `sara` on the console guide
- **WHEN** they make a key
- **THEN** step 3 shows `dalan console setup --name sarapc` with Copy

#### Scenario: Online
- **WHEN** the console site comes online
- **THEN** the live box shows **Open console**, which opens `https://sarapc.<sites domain>`
