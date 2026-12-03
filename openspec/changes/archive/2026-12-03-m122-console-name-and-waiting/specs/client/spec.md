## ADDED Requirements

### Requirement: CLI-163 A waiting box that was hidden
The waiting box (CLI-111) SHALL ask at once when it comes back on the page after it was hidden, so a bot or app that is already online shows its tick as soon as it is chosen, however long the page was open before.

#### Scenario: Chosen late
- **GIVEN** the bot guide open for more than 10 seconds, and an online bot
- **WHEN** the builder chooses the bot
- **THEN** the box shows the tick and "is online" within a few seconds

### Requirement: CLI-164 A console name that is not the user's
The console guide SHALL suggest the first free of `console`, `shell`, `terminal`, `console2`, `console3`… (SITE-53), never a name made from the user's name, username or account. A user who has a console site (a site with login mode `passkey`) SHALL see it first with its state and **Open console**, and the name field SHALL hold it, so the command on the same computer keeps it (CON-28). No text of the guide SHALL show the user's name.

#### Scenario: New console
- **GIVEN** a builder named `sara`, no console site, `console` taken by another builder
- **WHEN** they open the console guide
- **THEN** the name field holds `shell` and step 3 shows `dalan console setup --name shell`

#### Scenario: Already have one
- **GIVEN** a builder with the passkey site `terminal`, online
- **WHEN** they open the console guide
- **THEN** a card at the top says they already have the console `terminal` with **Open console**, the name field holds `terminal`, and the last step shows it online
