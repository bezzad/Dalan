## ADDED Requirements

### Requirement: One file, zero packages (CON-01)
The console SHALL be part of the agent `dalan` (AGT-01): one code and one native file per system and CPU (Windows, macOS, Linux; x64 and arm64). It SHALL use no package: only the .NET base library and P/Invoke to the system. Any later package SHALL first be shown to build with no Native AOT or trim warning on every system.

#### Scenario: No package
- **WHEN** the agent project is read
- **THEN** it has no `PackageReference` and no `ProjectReference`, and the release build of every system has no warning

### Requirement: One subdomain per PC (CON-02)
`dalan console` SHALL claim one site for this PC (a free random name, or `--name <name>`), save its name in the agent's config and use it from then on; running it again SHALL keep the same site. The PC's bots SHALL be linked (REL-65) to this site; no other site is made for them.

#### Scenario: Second run
- **GIVEN** `dalan console` made the site `k3x9q2pc`
- **WHEN** the user runs `dalan console` again, and links a second bot
- **THEN** the site is still `k3x9q2pc` and both bots link to it

### Requirement: The console folder (CON-03)
All console data SHALL live in one folder: Linux `~/.config/dalan/console`, macOS `~/Library/Application Support/dalan/console`, Windows `%APPDATA%\dalan\console`. The folder SHALL be readable only by its owner (mode 0700, owner-only ACL on Windows), and every file in it 0600. It SHALL hold a `README.txt` that names each file and the schema version. Nothing of the console SHALL be sent to the server.

#### Scenario: Modes
- **WHEN** `dalan console` runs the first time on Linux
- **THEN** the folder has mode 0700 and each file in it 0600

### Requirement: The sealed store (CON-04)
The console's data SHALL be one JSON document sealed with AES-GCM-256 (.NET's own `AesGcm`), a new nonce on each write, as `store.json.sealed`. The key SHALL be 32 random bytes made once per PC and never in the executable: kept by DPAPI (user scope) on Windows, the Keychain on macOS, and the file `key` (0600) on Linux. Tokens and secrets SHALL exist only inside the sealed store, kept as SHA-256 hashes where they need only be checked.

#### Scenario: Wrong key
- **GIVEN** a store sealed on one PC
- **WHEN** it is copied to another PC and the console starts
- **THEN** the console says the store cannot be opened and changes nothing

#### Scenario: No secret in plain text
- **WHEN** the folder is searched for a passkey code, a session id or a revoke token
- **THEN** none is found outside `store.json.sealed`

### Requirement: Atomic write and migration (CON-05)
A write SHALL go to `<file>.tmp` (0600), be flushed to disk, then replace the file in one step. A `*.tmp` found at start SHALL be deleted. The JSON SHALL have `schema`; a store of an older schema SHALL be moved up one step at a time on load and saved; a newer schema SHALL stop the console with a message to update.

#### Scenario: Power cut
- **GIVEN** a write stopped after the temporary file was made
- **WHEN** the console starts
- **THEN** it opens the last whole store and deletes the temporary file

#### Scenario: Old schema
- **GIVEN** a store with `schema` 1 and a console of schema 2
- **WHEN** the console starts
- **THEN** the store is moved to schema 2 and saved

### Requirement: Remove everything (CON-06)
`dalan console uninstall` SHALL end every console session, close the shell, unlink the PC's bots, delete the console folder and the Keychain item, and leave no file of the console on the PC.

#### Scenario: Uninstall
- **WHEN** the user runs `dalan console uninstall` and confirms
- **THEN** the console folder and the key are gone, and the PC site answers as offline for the console

### Requirement: Audit log (CON-07)
Each console login, failed login, passkey change, shell start and stop, session end and setting change SHALL be one sealed line in `audit/<yyyy-MM>.log` in the console folder, with the time and the visitor's address from the tunnel. `dalan console audit` SHALL print it.

#### Scenario: A failed login
- **WHEN** a login with a wrong passkey fails
- **THEN** `dalan console audit` prints a line with the time, the address and "login failed"

### Requirement: The console's own passkey (CON-08)
The console SHALL register and check its own passkeys (WebAuthn), keep only their public keys and sign counts, and use the PC site's host as the relying party id. It SHALL accept ES256 and RS256, attestation `none`, and require user verification and the exact origin of the PC site. Dalan's own owner-only passkey (SITE-29) SHALL stay as the outer gate.

#### Scenario: Wrong origin
- **WHEN** a signed login names an origin other than the PC site
- **THEN** the login fails and an audit line is written

### Requirement: Only the owner reaches the console (CON-09)
The PC site SHALL be in Dalan's mode `passkey` (SITE-29) while the console is on. The console SHALL answer only a request whose `X-Dalan-User` is the owner saved by `dalan console`; any other SHALL get 403.

#### Scenario: Another Dalan user
- **WHEN** a request reaches the agent with another `X-Dalan-User`
- **THEN** it gets 403 and an audit line

### Requirement: First passkey with a one-time code (CON-10)
`dalan console passkey add` SHALL print a one-time code (random, kept as a hash, alive `Sites:ConsoleCodeMinutes`, one use). The first passkey SHALL be registered only with that code; a later one SHALL need a console session and a new code. `dalan console passkey list|remove <id>|reset` SHALL manage them.

#### Scenario: Code used twice
- **GIVEN** a passkey was registered with a code
- **WHEN** the same code is used again
- **THEN** registration fails

### Requirement: Console session (CON-11)
A console login SHALL set `__Host-dalan_console` (HttpOnly, Secure, SameSite=Strict, Path=/, no Domain), a random id kept as a hash, ended after `session_idle_minutes` of no use or `session_max_hours`. Removing a passkey SHALL end its sessions at once.

#### Scenario: Idle
- **GIVEN** a session unused for longer than `session_idle_minutes`
- **WHEN** the next request comes
- **THEN** the console asks for the passkey again

### Requirement: Recent logins (CON-12)
The console SHALL show the last 20 logins with time, device (from the user agent, as text) and address. A normal login SHALL send no alert.

#### Scenario: List
- **WHEN** the owner opens "Recent logins"
- **THEN** the newest login is first, and no notice was sent for it

### Requirement: Only a private bot with a passkey (CON-13)
A bot's console icon and the console SHALL work only when the bot is private (REL-64), linked to the PC site, and the console has a passkey. When the bot becomes public or is unlinked, the server SHALL send `console_off` and the agent SHALL end that bot's console sessions and close its shell at once.

#### Scenario: Made public
- **GIVEN** an open console of a private bot
- **WHEN** the owner makes the bot public
- **THEN** the console session ends at once and the icon is gone

### Requirement: Security alerts (CON-14)
Adding or removing a console passkey, and the first `dalan console` on a new PC of the account, SHALL send the owner a notice (NTF-15): push, else email, with a link to `/.console/revoke#<token>` on the PC site that ends every console session. The token SHALL be kept as a hash and work once.

#### Scenario: New passkey
- **WHEN** a second console passkey is registered
- **THEN** the owner gets a push with a revoke link, and opening it ends every console session

### Requirement: Output is only text (CON-15)
The console page SHALL show chat and terminal output only as text (`textContent`, never `innerHTML` or a parsed format), and SHALL be sent with `Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self'; connect-src 'self'; img-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: no-referrer`. Its files SHALL be inside the agent; nothing loads from another host.

#### Scenario: HTML in the output
- **WHEN** Claude's answer holds `<img src=x onerror=alert(1)>`
- **THEN** the page shows that text and runs nothing

### Requirement: SSE out, POST in (CON-16)
Output SHALL reach the page as SSE with an event id; a reconnect with `Last-Event-ID` SHALL get the missed events from a buffer of `sse_replay_kb`. Input SHALL be `POST` with the session cookie and a header `X-Console: 1`; another origin SHALL be refused.

#### Scenario: Phone slept
- **GIVEN** the page missed events 41 to 45
- **WHEN** it reconnects with `Last-Event-ID: 40`
- **THEN** it gets events 41 to 45 first

### Requirement: Claude Code chat (CON-17)
The console SHALL run Claude Code headless in a folder the owner picks inside their home folder; a path outside it, or one that leaves it through `..` or a link, SHALL be refused.

#### Scenario: Path traversal
- **WHEN** the page asks for the folder `~/projects/../../etc`
- **THEN** it is refused and an audit line is written

### Requirement: One config folder per Claude account (CON-18)
Each Claude account SHALL run with its own `CLAUDE_CONFIG_DIR` at `claude/<account id>/` inside the console folder, 0700.

#### Scenario: Two accounts
- **WHEN** the owner adds a second Claude account
- **THEN** it runs with `claude/<its id>/` and the first account's folder is not touched

### Requirement: The shell is off by default (CON-19)
The shell SHALL be off after install. Only `dalan console shell on|off` on the PC SHALL change it; no web request SHALL turn it on.

#### Scenario: From the page
- **WHEN** a console request tries to turn the shell on
- **THEN** it gets 403

### Requirement: Never root (CON-20)
The console SHALL refuse to start as root on Linux and macOS, and in an elevated process on Windows, with a message to run it as the normal user.

#### Scenario: Root
- **WHEN** `dalan console` runs with user id 0
- **THEN** it stops with that message and starts nothing

### Requirement: Shell closes when idle (CON-21)
A shell with no input and no output for `shell_idle_minutes` SHALL be closed, with an audit line.

#### Scenario: Idle
- **GIVEN** an open shell
- **WHEN** `shell_idle_minutes` pass with no input or output
- **THEN** the shell process ends

### Requirement: Terminal by the system's own pseudo console (CON-22)
The shell SHALL run in ConPTY on Windows and `forkpty` on Linux and macOS, by P/Invoke, and SHALL follow the page's window size.

#### Scenario: Resize
- **WHEN** the page sends a new size of 100 by 30
- **THEN** the shell's terminal is 100 columns by 30 rows

### Requirement: Notices in the bot's chat (CON-23)
When Claude finishes a task or waits for a permission, the agent SHALL send the owner a short text in the linked bot's chat, with no output and no path in it.

#### Scenario: Waiting
- **WHEN** Claude asks for a permission
- **THEN** the owner gets "Claude is waiting for you" in the bot's chat

### Requirement: Security review before beta (CON-24)
Before the first beta, a review SHALL check and test: path traversal, XSS in the chat output, auth bypass (each gate alone), the CSP, cookie flags, replay of a code or token, and that no secret is outside the sealed store.

#### Scenario: Review done
- **WHEN** the review ends
- **THEN** each item has a test that fails without its fix
