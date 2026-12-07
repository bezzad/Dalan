## ADDED Requirements

### Requirement: CON-84 Every system
The console SHALL run on Linux, macOS and Windows with the same commands. On Windows the terminal SHALL be a ConPTY
and the default shell PowerShell (`pwsh` when installed, else Windows PowerShell); on Linux and macOS a pty with the
login shell (`bash`, macOS `zsh`). A program name (`claude`, `codex`) SHALL be found on PATH with the system's own
extensions (Windows: PATHEXT); an npm `.cmd` launcher SHALL run the program it points to, so arguments with new lines
reach it whole. Folders SHALL be compared with the system's separator and case rules (Windows: `\` or `/`, any case).

#### Scenario: Windows launcher
- **GIVEN** Windows, and `claude.cmd` on PATH that runs `node "%dp0%\node_modules\@anthropic-ai\claude-code\cli.js" %*`
- **WHEN** the console starts Claude
- **THEN** it runs `node` with that `cli.js` and the arguments, with no `cmd.exe` between

#### Scenario: Windows folders
- **GIVEN** Windows and a project folder `C:\Work\App`
- **THEN** `c:\work\app\src\a.cs` is inside it and `C:\Work\Apple` is not

### Requirement: CON-85 The agent proves itself
The agent SHALL make a random secret at each start, keep it only in memory, and add it as the header
`X-Dalan-Console-Agent` to every request it forwards to its console site (replacing one a visitor sent); it SHALL add
it to no other site. With `auth dalan`, a loopback request with that header SHALL count as from the local agent on
every system. Without it, only Linux SHALL take a request whose socket belongs to the same OS user (`/proc/net/tcp`),
for a console run by hand in its own process.

#### Scenario: A visitor's own header
- **WHEN** a visitor sends `X-Dalan-Console-Agent: guess`
- **THEN** the console gets the agent's value, not `guess`

#### Scenario: Another program on the PC
- **WHEN** another program on macOS or Windows connects to the console's port with no header or a wrong one
- **THEN** it gets 401 "not from the local Dalan agent"

## MODIFIED Requirements

### Requirement: CON-04 The sealed store
Settings, secrets and accounts SHALL be one JSON document sealed with AES-GCM-256 (`DLC1`, nonce, tag, ciphertext), written to a temporary file, flushed and renamed. The key SHALL be 32 random bytes made once per PC in the file `key` (0600; on Windows sealed with DPAPI for the current user), never in the executable. No token or secret SHALL be in the folder in the clear.

#### Scenario: Wrong key
- **GIVEN** a store sealed with one key
- **WHEN** the key file is another
- **THEN** the console does not open the store

### Requirement: CON-26 Behind Dalan's passkey
With `auth dalan` the console SHALL answer only a request from the local agent (CON-85) forwarded for its `url`, while that site still sends a visitor to Dalan's passkey page (SITE-29); otherwise 401.

#### Scenario: Wrong host
- **WHEN** a request is forwarded for another host
- **THEN** it gets 401

### Requirement: CON-28 One command sets it up
`dalan console setup [--name NAME] [--no-service]` SHALL, on Linux, macOS and Windows, as a logged-in user (never as
root on Linux and macOS): keep the site (SITE-24), turn its passkey on (SITE-29), set the console's `url`,
`auth dalan` and `enable`, add the current folder as a project when there is none, save the site as the agent's
console site, install the service (AGT-14) unless `--no-service`, and print the address and, with no passkey yet, a
passkey link (SITE-31). A second run SHALL keep the same site.

#### Scenario: First run
- **GIVEN** a logged-in agent and no console site
- **WHEN** the user runs `dalan console setup --name mypc`
- **THEN** the site `mypc` is theirs with login mode `passkey`, the console is on with `auth dalan` and the url
  `https://mypc.<sites domain>`, the config has `mypc` as the console site, and the output has a passkey link

#### Scenario: Second run
- **GIVEN** `dalan console setup --name mypc` ran before
- **WHEN** the user runs `dalan console setup`
- **THEN** the site is still `mypc` and nothing else is made
