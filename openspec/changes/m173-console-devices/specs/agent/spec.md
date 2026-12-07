## ADDED Requirements

### Requirement: AGT-35 Setup locks the console to this computer, with sudo
`dalan console setup` SHALL get the console's proof with `sudo <dalan> console proof <site>` (Windows: the Administrator prompt): run as root, it reads or makes once a random proof in a root-only file (`/etc/dalan/console/<site>.key`; Windows `%ProgramData%\Dalan\console`) and prints it. Setup SHALL lock the console with it and a new tunnel token (SITE-62), keep the token in the config, and on 202 print the code and wait for approval. With no sudo it SHALL say "The console is not locked to this computer" and go on.

#### Scenario: First setup
- **GIVEN** a user with no passkey
- **WHEN** they run `dalan console setup --name console` and type the sudo password
- **THEN** `/etc/dalan/console/console.key` exists, owned by root with mode 0600, the lock answer is `locked:true`, and the config has the tunnel token of `console`

#### Scenario: Setup again on a new computer
- **GIVEN** the owner has a passkey
- **WHEN** setup runs on a new computer
- **THEN** it prints a six-digit code and the device page, and goes on once the phone approves it

#### Scenario: No sudo
- **GIVEN** the user cannot use sudo
- **WHEN** they run `dalan console setup`
- **THEN** it prints "The console is not locked to this computer" with the reason, and the console still starts

### Requirement: AGT-36 A passkey link on the computer asks for sudo
`dalan passkey link|reset` SHALL, when Dalan answers 403 `passkey_proof_required`, get the proof as AGT-35 does (sudo asks for the password) for the console site of the config (else the named site) and ask again with it. It SHALL print the link as before and the QR of the answer under it. With no sudo, or no proof file, it SHALL stop with "Run it on the console's computer as a user who can use sudo, or use Settings > Add a device on a device with your passkey."

#### Scenario: The second device from the console's terminal
- **GIVEN** the owner has a passkey and the console is locked
- **WHEN** the owner runs `dalan passkey link` in the console's terminal and types the sudo password
- **THEN** a link of the console and its QR are printed, and the link lives `Sites:PasskeyQrMinutes`

## MODIFIED Requirements

### Requirement: AGT-19 Passkeys from the command line
`dalan passkey link [<site>]` SHALL print a one-time link (SITE-31), asking for sudo when Dalan wants the computer's proof (AGT-36). `dalan passkey reset [<site>]` SHALL remove all the owner's passkeys (SITE-33) and print a new link. `dalan passkey list` SHALL print the passkeys. `dalan passkey on <site> [--fresh /a,/b]` SHALL set the site to mode `passkey` with those fresh paths, and `dalan passkey off <site>` to mode `off`. Each needs the saved key.

#### Scenario: Link and reset
- **GIVEN** a logged-in agent whose builder owns `vault` and has no passkey and no lock
- **WHEN** they run `dalan passkey on vault --fresh /admin`, then `dalan passkey link`, then `dalan passkey reset`
- **THEN** `vault` is in mode `passkey` with fresh path `/admin`, each link command prints a link of `vault`, and after reset the owner has no passkey
