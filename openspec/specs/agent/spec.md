# agent Specification

## Purpose
Defines the site agent on the home computer: one native file per system, installed with one line from Dalan itself, that opens an outbound tunnel so a local web app is reachable with no public IP.

## Requirements

### Requirement: AGT-01 One file, no .NET
The agent SHALL be published with Native AOT as one executable per system that runs with no .NET installed. The build SHALL fail on any trim or AOT warning.

#### Scenario: Linux build
- **WHEN** CI publishes the agent for linux-x64
- **THEN** it is one file, there is no warning, and `dalan version` runs on a machine with no .NET

#### Scenario: macOS build
- **WHEN** CI publishes the agent for osx-x64 and osx-arm64 on an Intel Mac (DEL-21)
- **THEN** each is one file, there is no warning, `dalan version` runs for osx-x64, and the osx-arm64 file is an arm64 file

### Requirement: AGT-02 Login once
`dalan login <key>` SHALL save the access key, and the server address when given, in the config file (`~/.config/dalan/dalan.json`, or `%APPDATA%\dalan\dalan.json` on Windows). On Linux and macOS the file SHALL be readable only by its owner. A key that does not start with `dalan_` SHALL be refused.

#### Scenario: Save the key
- **WHEN** a user runs `dalan login dalan_abc`
- **THEN** the config file holds the key, and on Linux its mode is 600

### Requirement: AGT-03 Sites from the command line
`dalan http <port> [--name <name>]` SHALL run one site; more `<port> [--name <name>]` pairs SHALL run more sites in the same agent. A port without a name SHALL take the name saved for that port in the config file, else a new random name; the agent SHALL save the port and name pairs it runs.

#### Scenario: Two sites
- **WHEN** a user runs `dalan http 3000 --name mysite 8080 --name shop`
- **THEN** one session serves `mysite` from port 3000 and `shop` from port 8080

#### Scenario: Same name next time
- **GIVEN** `dalan http 3000` once made the random name `k3x9q2`
- **WHEN** the user runs `dalan http 3000` again
- **THEN** the site is `k3x9q2` again

### Requirement: AGT-04 Sites from the config file
`dalan start` SHALL run every site saved in the config file.

#### Scenario: Start all
- **GIVEN** a config file with two sites
- **WHEN** the user runs `dalan start`
- **THEN** both sites run in one session

### Requirement: AGT-05 WebSocket first, then long polling
The agent SHALL try WebSocket first. When the WebSocket cannot be opened, it SHALL use long polling on the same session, and tell the user.

#### Scenario: WebSocket blocked
- **GIVEN** a network where WebSocket fails
- **WHEN** the agent starts
- **THEN** it serves visitor requests by long polling

### Requirement: AGT-06 Reconnect by itself
After a lost connection or `session_ended`, the agent SHALL open a new session after a wait that grows from 1 to 30 seconds, and start with WebSocket again. A refused key or name SHALL stop the agent with the server's message.

#### Scenario: Server restarts
- **GIVEN** a running agent
- **WHEN** the connection is lost
- **THEN** the agent opens a new session and the site works again

### Requirement: AGT-07 Forward to the local app
The agent SHALL send each request to `http://localhost:<port>` of its site (the console site: AGT-37) with `Host: localhost:<port>` and the other headers, and return the status, headers and body. When the local app does not answer, the visitor SHALL get 502 with a page that names the port. The body SHALL go back in one message when it ends quickly, else in parts (AGT-12).

#### Scenario: Local app stopped
- **GIVEN** nothing listens on port 3000
- **WHEN** a visitor opens the site of port 3000
- **THEN** the visitor gets 502 and the page says port 3000 does not answer

#### Scenario: Small answer
- **WHEN** the app answers with a short body at once
- **THEN** the agent sends it in one message

### Requirement: AGT-08 Many requests at once
The agent SHALL handle requests in parallel, so a slow request does not hold the others.

#### Scenario: Slow and fast
- **GIVEN** a slow request to the local app is running
- **WHEN** a second request comes
- **THEN** the second answer arrives before the first

### Requirement: AGT-09 Server address is a hostname
The default server SHALL be `https://tunnel.dalanet.ir`. `--server <url>` or the environment `DALAN_SERVER` SHALL change it.

#### Scenario: Another server
- **WHEN** the agent runs with `DALAN_SERVER=http://localhost:5000`
- **THEN** it opens its session there

### Requirement: AGT-10 One-line install from Dalan
`GET /install.sh` (Linux and macOS) and `GET /install.ps1` (Windows) SHALL give a script that downloads the agent for the user's system from the same Dalan site (`Admin:SiteUrl`) and puts it on the user's PATH, with no root and no .NET. `GET /downloads/<file>` SHALL serve only the known agent files from `Sites:AgentFolder`; any other name, or a file that is not there, SHALL answer 404. `Sites:AgentFolder` SHALL NOT be in the admin panel.

#### Scenario: Install on Linux
- **WHEN** a user runs `curl -fsSL https://dalanet.ir/install.sh | sh`
- **THEN** the script downloads `https://dalanet.ir/downloads/dalan-linux-x64`, and `dalan version` works

#### Scenario: Install on a Mac
- **WHEN** a user runs the same command on a Mac with an Apple or an Intel CPU
- **THEN** the script downloads `dalan-macos-arm64` or `dalan-macos-x64`

#### Scenario: Another system
- **WHEN** a user runs the same command on a system with no agent file
- **THEN** the script says so and installs nothing

#### Scenario: Another file in the folder
- **GIVEN** a file `secret.txt` in the agent folder
- **WHEN** someone asks for `/downloads/secret.txt`
- **THEN** the answer is 404

### Requirement: AGT-11 Demo command
`dalan demo <port>` SHALL open a demo for `http://localhost:<port>` (SITE-18), print its address, when it ends, and the line "A demo is for tests: do not use real accounts or secrets in it", and carry its requests like `dalan http`. On a reconnect it SHALL keep the same demo. On Ctrl+C it SHALL end the demo (SITE-20) and exit; when the server says the demo has ended, it SHALL say so and exit.

#### Scenario: Start
- **WHEN** a builder runs `dalan demo 3000`
- **THEN** it prints `https://<demo host>/<id>/`, the end time and the warning, and a visitor of that address sees the app on port 3000

#### Scenario: Stop
- **WHEN** the builder presses Ctrl+C
- **THEN** the demo ends and its address answers 410

### Requirement: AGT-16 Open the site in the browser
After `dalan http` is online the agent SHALL open the address of the first site in the default browser (`xdg-open`, `open`, or `cmd /c start`), once per run: a reconnect SHALL NOT open it again. It SHALL NOT open with `--no-open`, with `dalan start` or the service (AGT-14), with `dalan demo`, when output is not a terminal, on Linux without `DISPLAY` or `WAYLAND_DISPLAY`, or under systemd (`INVOCATION_ID`). A failure to open SHALL never stop the agent. `--no-open` SHALL be in the help.

#### Scenario: Desktop
- **GIVEN** `dalan http 3000 --name mysite` on a desktop in a terminal
- **WHEN** the site is online the first time
- **THEN** the address is opened once

#### Scenario: Reconnect
- **GIVEN** the address was opened
- **WHEN** the connection ends and comes back
- **THEN** it is not opened again

#### Scenario: Not a desktop
- **GIVEN** Linux with no `DISPLAY` and no `WAYLAND_DISPLAY`
- **WHEN** the site is online
- **THEN** nothing is opened

#### Scenario: Service and flag
- **WHEN** the agent runs as `start` or with `--no-open`
- **THEN** nothing is opened

#### Scenario: Open fails
- **GIVEN** the opening program is missing
- **WHEN** the site is online
- **THEN** the agent goes on and the site stays online

### Requirement: AGT-12 Stream the answer
The agent SHALL send a part when it has `stream_chunk_kb` bytes, when the answer ends, or when no new byte came for 20 ms. Over WebSocket it SHALL keep at most `stream_window` parts of one answer without `ack`. On `cancel`, or 410 for a part sent by long polling, it SHALL stop reading that local answer.

#### Scenario: Big file
- **WHEN** a visitor downloads a file larger than one part
- **THEN** the file comes in parts and arrives whole

#### Scenario: Cancel
- **WHEN** the server sends `cancel` for a running stream
- **THEN** the agent closes its connection to the local app for it

### Requirement: AGT-13 Stop ends the session
On Ctrl+C, or SIGTERM (a service stop or a shutdown), the agent SHALL end its session on the server (at most 5 seconds) before it exits.

#### Scenario: Ctrl+C
- **GIVEN** a running agent
- **WHEN** the user presses Ctrl+C
- **THEN** the server ends the session and visitors get the offline page at once

### Requirement: AGT-14 Run as a service
`dalan service install` SHALL make the saved sites run at start-up: a systemd user unit on Linux and a launchd agent on macOS, both restarted after a crash; on Windows the user's "Run" key (no admin needed) with the agent's own path, `start --background` and its config, started at once and checked. It SHALL print where the log is and, on a failure, what failed and what to do. `uninstall` SHALL stop and remove it. Install SHALL refuse with a clear message when there is no key or no saved site.

#### Scenario: Linux
- **WHEN** `dalan service install` runs on Linux with a key and a saved site
- **THEN** a systemd user unit is written, enabled and started

#### Scenario: Windows
- **GIVEN** the agent at `C:\Users\Sara Ahmadi\AppData\Local\dalan\dalan.exe`
- **WHEN** `dalan service install` runs
- **THEN** the Run key's value is that path in quotes with `start --background` and the config path, the agent starts, and the output names the log file `%APPDATA%\dalan\dalan.log` and that it starts at log-on

#### Scenario: Windows failure
- **WHEN** `reg add` fails
- **THEN** the output says the service was not installed, gives reg's own message, and says how to run it by hand with `dalan start`

#### Scenario: Nothing saved
- **WHEN** a user with no saved site runs `dalan service install`
- **THEN** the agent stops with a message that says to run `dalan http <port> --name <name>` first

### Requirement: AGT-15 Status
`dalan status` SHALL print whether the service is installed and running, then each site of the key's builder with its address and online or offline.

#### Scenario: One site online
- **GIVEN** the site `mysite` online
- **WHEN** the user runs `dalan status`
- **THEN** the output has `mysite`, its address and `online`

### Requirement: AGT-17 A line per request
For each request it answers, the agent SHALL print one line: `[HH:mm:ss] METHOD /path STATUS`, in local time, when the head of the answer is sent. The path SHALL leave out the query string. The status SHALL be what the visitor gets, also when the agent answers itself (404 for a site it does not serve, 502 or 504 when the local app does not answer).

#### Scenario: A visit
- **GIVEN** `dalan http 3000 --name mysite` is running and the local app answers 200
- **WHEN** a visitor opens `/projects?token=abc`
- **THEN** the agent prints a line like `[18:39:43] GET /projects 200`, without `token=abc`

#### Scenario: The local app is down
- **GIVEN** nothing answers on port 3000
- **WHEN** a visitor opens `/`
- **THEN** the agent prints a line ending in `GET / 502`

### Requirement: AGT-18 Raspberry Pi and Docker
The agent SHALL be built for ARM64 Linux (`dalan-linux-arm64`, a Raspberry Pi with a 64-bit system), and `install.sh` SHALL take it. A 32-bit ARM system SHALL be told to install the 64-bit one. `GET /agent.Dockerfile` SHALL build an image of the agent from this server's own files, with its settings in `/data`.

#### Scenario: Raspberry Pi
- **WHEN** a user runs the install line on a Raspberry Pi with the 64-bit system
- **THEN** the script downloads `dalan-linux-arm64`

#### Scenario: 32-bit
- **WHEN** a user runs it on `armv7l`
- **THEN** it says to install the 64-bit Raspberry Pi OS and downloads nothing

#### Scenario: Docker
- **WHEN** someone asks for `/agent.Dockerfile` on `https://dalan.test`
- **THEN** it has `https://dalan.test/downloads/dalan-linux-${TARGETARCH}` and `ENTRYPOINT ["dalan"]`, and `/downloads/dalan-linux-amd64` gives the x64 file

### Requirement: AGT-19 Passkeys from the command line
`dalan passkey link [<site>]` SHALL print a one-time link (SITE-31), asking for sudo when Dalan wants the computer's proof (AGT-36). `dalan passkey reset [<site>]` SHALL remove all the owner's passkeys (SITE-33) and print a new link. `dalan passkey list` SHALL print the passkeys. `dalan passkey on <site> [--fresh /a,/b]` SHALL set the site to mode `passkey` with those fresh paths, and `dalan passkey off <site>` to mode `off`. Each needs the saved key.

#### Scenario: Link and reset
- **GIVEN** a logged-in agent whose builder owns `vault` and has no passkey and no lock
- **WHEN** they run `dalan passkey on vault --fresh /admin`, then `dalan passkey link`, then `dalan passkey reset`
- **THEN** `vault` is in mode `passkey` with fresh path `/admin`, each link command prints a link of `vault`, and after reset the owner has no passkey

### Requirement: AGT-20 The agent's own headers
A site in the config file MAY have `headers`: the agent SHALL add them to every visitor request of that site, after dropping the visitor's headers of the same names, and SHALL never send them to Dalan. A value `@<file>` SHALL be the trimmed text of that file (`~/` is the home folder). A header the agent may not set SHALL stop it at start with a message. `dalan http` SHALL keep a site's saved headers.

#### Scenario: Only the agent's value reaches the app
- **GIVEN** `mysite` has `"headers": {"X-App-Key": "@~/app-key"}` and the file holds `s3cret`
- **WHEN** a visitor sends `X-App-Key: a guess`
- **THEN** the app gets `X-App-Key: s3cret` only

#### Scenario: A header the agent may not set
- **WHEN** a site's headers have `Host`, `Content-Length`, `Transfer-Encoding`, `Connection`, `Upgrade`, `Cookie` or `X-Tunnel-Proof`, a name starting with `X-Dalan-` or `X-Forwarded-`, an empty or multi-line value, or a file that cannot be read
- **THEN** the agent stops at start and says which site and header

### Requirement: AGT-21 The agent never hangs
A WebSocket connect that gets no answer in 20 seconds SHALL fail, and a WebSocket with no answer to a ping for 20 seconds SHALL count as lost, so the agent connects again (AGT-06). After a loss, the agent SHALL write `Online again.` when its sites are back.

#### Scenario: A silent network
- **GIVEN** a port that takes the TCP connection and never answers
- **WHEN** the agent connects its WebSocket there
- **THEN** the connect fails after about 20 seconds

#### Scenario: Back after a loss
- **WHEN** the server ends the agent's session and the agent opens a new one
- **THEN** its output has `Online again.`

### Requirement: AGT-22 A proxy for a network that blocks Dalan
The config file MAY have `proxy` (`http`, `https`, `socks4`, `socks4a` or `socks5` address); the agent SHALL reach Dalan through it for every call and the WebSocket. Without it the system's proxy SHALL be used, as before. Any other value SHALL stop the agent with a message. When Dalan cannot be reached, the agent SHALL say once per run how to set a proxy.

#### Scenario: Dalan cannot be reached
- **WHEN** the agent fails to reach Dalan three times
- **THEN** its output has the proxy hint exactly once

### Requirement: AGT-23 Status names the sites this computer does not serve
`dalan status` SHALL add to the line of each site of the account that is not in this computer's config file: `(not on this computer: dalan http <port> --name <site>)`.

#### Scenario: A site made in My apps
- **GIVEN** the builder has `mysite`, served by this computer, and `shop`, made in My apps
- **WHEN** they run `dalan status`
- **THEN** the line of `shop` ends with `(not on this computer: dalan http <port> --name shop)` and the line of `mysite` does not

### Requirement: AGT-24 A site served inside the agent
The agent SHALL be able to serve a site with a handler in its own process (the console, CON-02), with no local port and nothing listening on the PC. The tunnel, streaming (AGT-12) and the request line (AGT-17) SHALL work as for a forwarded site.

#### Scenario: No port
- **WHEN** the console's site is online
- **THEN** no new listening port is open on the PC, and `GET /` of the site answers from the agent

### Requirement: AGT-29 Install from the sites domain
`/install.sh`, `/install.ps1`, `/agent.Dockerfile` and `/downloads/<file>` on the root host of the sites domain (`Sites:DemoHost`, which is the sites domain itself in production) SHALL serve the same files as AGT-10, with that host's address in the scripts, so a first install needs no international internet (DEL-09) and no second domain. Dalan's own address (AGT-10) keeps them too.

#### Scenario: Install
- **WHEN** a user runs `curl -fsSL https://dalans.ir/install.sh | sh`
- **THEN** the script downloads the agent from `https://dalans.ir/downloads/`, and that address serves the file

### Requirement: AGT-25 Launcher and versions
`dalan start` (the service, AGT-14) SHALL be a launcher on every system: it runs the file named by `current` in `<local app data>/dalan/versions/<version>/` as `dalan run`, and after an error exit starts it again, waiting 1 s, then twice as long up to 30 s (1 s again after a run of a minute). A launcher whose version is not in the folder SHALL copy itself there and make it `current`. Stopping the launcher SHALL stop the agent; a clean exit of the agent SHALL end the launcher.

#### Scenario: Crash on Windows
- **WHEN** the running version crashes on Windows
- **THEN** the launcher starts it again after 1 second, and after 2 seconds if it crashes again

#### Scenario: First start
- **GIVEN** an empty versions folder
- **WHEN** `dalan start` runs version 1.4.0
- **THEN** `versions/1.4.0/dalan` is a copy of it, `current` says `1.4.0`, and that copy runs

### Requirement: AGT-26 Automatic update
Under the launcher, on `update` from the server (SITE-43) or on 426 `update_required`, the agent SHALL download `manifest.json`, `manifest.sig` and its own file from `/downloads`, check the signature with the public key inside it and the file's SHA-256, and switch only when no request came for `idle_seconds`. A wrong signature or hash SHALL never be kept. `dalan update` SHALL do the same at once, print each step and make the new version current.

#### Scenario: Wrong signature
- **WHEN** the downloaded manifest's signature is wrong
- **THEN** nothing is kept, the old version keeps running, and the agent prints why

#### Scenario: Idle
- **GIVEN** a checked download of a newer version
- **WHEN** no visitor request came for `idle_seconds`
- **THEN** the agent names the version for the launcher and exits with code 75

### Requirement: AGT-30 Rollback after a bad update
After a switch, a version that does not open its tunnel within `health_seconds` SHALL be stopped and replaced by the one before, and the launcher (AGT-25) SHALL print the rollback.

#### Scenario: Bad update
- **GIVEN** version 2 exits at once after start
- **WHEN** the launcher switches from version 1 to version 2
- **THEN** it goes back to version 1 and runs it again

### Requirement: AGT-27 An update blocked by an antivirus
When the downloaded file is gone at the switch, the launcher SHALL keep the old version and report `blocked`, and `dalan status` SHALL warn that an antivirus may have removed it, until a later update works.

#### Scenario: File removed
- **GIVEN** the new file was downloaded
- **WHEN** it is gone before the switch
- **THEN** the old version runs, `blocked` is reported, and `dalan status` warns

### Requirement: AGT-28 Update reports
After each update try the agent SHALL post `agent_version`, `from_version`, `os`, `arch`, `channel` and `result` (`success`, `failure`, `rollback` or `blocked`) to `/api/agent/reports`, and nothing else: no user, no PC name, no path.

#### Scenario: Success
- **WHEN** an update succeeds
- **THEN** one report with `result` `success` is posted, and its body has only those six fields

### Requirement: AGT-31 Restart after an update
`dalan service restart` SHALL start the installed service again (systemd user unit, launchd agent, or the Windows Run-key agent) so it runs the newest file; with no service installed it SHALL say so and do nothing. `dalan update` and `install.sh` SHALL run it after the new version is ready, so the new version runs at once and the console page of the user shows it.

#### Scenario: Update with a service
- **GIVEN** the Linux service is installed
- **WHEN** `dalan service restart` runs
- **THEN** `systemctl --user restart dalan` is called and nothing else is changed

#### Scenario: No service
- **WHEN** `dalan service restart` runs and no service is installed
- **THEN** nothing is restarted and the output says the service is not installed

### Requirement: AGT-32 No download of a version that already runs
`dalan update` and the automatic update SHALL download only a release larger than the version that runs: the newer of the file's own version and the version named in `current` of the versions folder, compared number by number (1.10.0 is larger than 1.9.0), ignoring a "+" part. For the same or an older release nothing SHALL be downloaded or made current, and the agent SHALL print "Already up to date".

#### Scenario: Same version
- **GIVEN** the launcher runs 1.142.1 and the server's release is 1.142.1
- **WHEN** the user runs `dalan update`, even from an older copy of the file
- **THEN** nothing is downloaded, and it prints "Already up to date"

#### Scenario: Larger version
- **GIVEN** the launcher runs 1.9.0 and the server's release is 1.10.0
- **WHEN** the user runs `dalan update`
- **THEN** 1.10.0 is downloaded, checked and made current

### Requirement: AGT-33 The update also updates the file the user types
`dalan update`, the launcher's start (`dalan start`) and each healthy switch to an update (AGT-30) SHALL replace the `dalan`
file that runs them, when it is outside the versions folder and older than the version `current` names, with that version's
checked file. The swap SHALL be atomic (a copy next to it, then a rename; on Windows the running file is renamed to `.old`
first). When it cannot be written, the agent SHALL say so in one line and go on.

#### Scenario: Old first copy
- **GIVEN** `~/.local/bin/dalan` is 1.116.0 and `current` names 2.9.0
- **WHEN** the user runs `dalan update` and the server's release is 2.9.0
- **THEN** nothing is downloaded, `~/.local/bin/dalan` becomes the 2.9.0 file, and the next `dalan update` runs 2.9.0

#### Scenario: Automatic update
- **GIVEN** the launcher `~/.local/bin/dalan` runs 2.9.0 and switches to 2.10.0
- **WHEN** 2.10.0 opens its tunnel in its time
- **THEN** `~/.local/bin/dalan` becomes the 2.10.0 file

#### Scenario: Same or newer file
- **WHEN** the file is not older than `current`, or it is inside the versions folder
- **THEN** it is not touched

### Requirement: AGT-34 A passkey link a person can follow
`dalan passkey link`, `dalan passkey reset` and `dalan console setup` SHALL print the new link (SITE-31) on its own line
with numbered steps, the Windows Hello hint (set a Windows PIN when that choice is missing) and the command for a new
link. On a desktop (the checks of AGT-16) the agent SHALL open the link in the browser and say so. In a Linux or macOS
terminal the address SHALL be an OSC 8 link.

#### Scenario: Windows desktop
- **GIVEN** a logged-in agent on Windows in a terminal
- **WHEN** the user runs `dalan passkey link`
- **THEN** the link opens in the browser, and the output has the address, the steps and the Windows Hello hint

#### Scenario: Plain text
- **WHEN** the output is redirected, or on Windows
- **THEN** the address is plain, with no escape codes

#### Scenario: No browser
- **WHEN** the user runs `dalan passkey link --no-open`, or the output is redirected
- **THEN** nothing is opened and the steps say to open the link

### Requirement: AGT-35 Setup locks the console to this computer, with sudo
`dalan console setup` SHALL get the console's proof with `sudo <dalan> console proof <site>` (Windows: the Administrator prompt), which reads or makes once a random proof in a root-only file (`/etc/dalan/console/<site>.key`) and prints it. Setup SHALL lock the console with it and a new tunnel token (SITE-62), keep the token in the config, and on 202 print the code and wait. With no sudo it SHALL say "The console is not locked to this computer" and go on.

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

### Requirement: AGT-37 The console is reached at 127.0.0.1 only
The agent SHALL connect to exactly `127.0.0.1` for a request that carries its proof (CON-85), never to the name `localhost`, so a program on `[::1]` gets neither the request nor the proof. `Host` SHALL stay `localhost:<port>`.

#### Scenario: Another program on ::1
- **GIVEN** a computer where `localhost` is `::1` first, the console on `127.0.0.1:8792` and another program on `[::1]:8792`
- **WHEN** the owner opens the console
- **THEN** the console answers and the other program gets nothing

### Requirement: AGT-38 The console runs as its own program
For a console site `dalan run` SHALL run its own file as `console start --tunnel` (contract v1, `docs/CONSOLE-CONTRACT.md`). The first line on its stdin SHALL carry a new random 256-bit proof, which SHALL be nowhere else but in the header `X-Tunnel-Proof` of a request to the console. `dalan` SHALL send it visitor requests only between its `ready` event and `stopped` or its end, at the port of that event; at any other time the visitor SHALL get the page "does not answer".

#### Scenario: Before ready
- **WHEN** a visitor's request comes while the console starts, or after its `stopped`
- **THEN** nothing connects to the console's port, and the visitor gets status 502

#### Scenario: Another contract
- **WHEN** the console's `ready` names another contract version
- **THEN** `dalan` ends it, says so and sends it nothing

#### Scenario: A console set up before this version
- **GIVEN** a config whose console site has no `host`
- **WHEN** the tunnel opens
- **THEN** the host is taken from the site's address and saved, and the console starts with it

### Requirement: AGT-39 The console's life under dalan
The console's stdin SHALL stay open while `dalan` lives; when `dalan` stops it SHALL close it and end a console that is not gone in `stop_wait` seconds. After exit code 2 the console SHALL stay off; after any other but 0 it SHALL start again after `first_wait` seconds (1), doubling to `max_wait` (30). The times are `console_times` of the config file. The other sites SHALL stay online through all of it.

#### Scenario: A crash
- **GIVEN** a console site and the site `shop`
- **WHEN** the console is killed
- **THEN** `shop` goes on answering, and the console answers again after the pause, with a new proof

#### Scenario: The console cannot start
- **WHEN** the console exits with code 2
- **THEN** `dalan` says so once, does not start it again, and the other sites stay online

#### Scenario: An update waits for work
- **GIVEN** a downloaded update that the server offered
- **WHEN** the console answers `busy`, or does not answer in `busy_wait` seconds
- **THEN** `dalan` keeps running and asks again later (CON-67)

#### Scenario: The console installs an update
- **GIVEN** the launcher runs `dalan`
- **WHEN** the console exits after its Check for update (CON-53)
- **THEN** `dalan` ends too, with the code that makes the launcher switch

### Requirement: AGT-40 Two download doors
`/downloads/<file>` (the old door) SHALL serve `Sites:AgentFolder` as AGT-10 says, whatever the v3 door holds. `/downloads/v3/<file>` (the v3 door) SHALL serve the same file names from the folder named like it with `-v3` at the end, on every host of AGT-10 and AGT-29. The v3 door is open when that folder has a `manifest.json`; an open door SHALL serve only its own files. An empty one SHALL answer with the old door's files.

#### Scenario: An installed 2.x
- **GIVEN** the v3 door is open with 3.0.0 and the old door has 2.230.0
- **WHEN** a `dalan` 2.224.0 updates
- **THEN** it gets 2.230.0

#### Scenario: The empty door means up to date
- **GIVEN** the v3 door is empty and the old door has 2.230.0
- **WHEN** a program of version 2.230.0 or 3.0.0 asks `/downloads/v3/` with the strict check of AGT-26
- **THEN** it hears that it is up to date, with no error, and downloads nothing

#### Scenario: A file is missing in the open door
- **GIVEN** the v3 door is open and has no `dalan-macos-x64`
- **WHEN** someone asks for `/downloads/v3/dalan-macos-x64`
- **THEN** the answer is 404, not the old door's file

### Requirement: AGT-41 The install scripts choose the door
`install.sh` and `install.ps1` SHALL download from the old door while the v3 door is empty (AGT-40), with no other step. When it is open they SHALL download from it, but from the old door when the computer has a `dalan` older than 3 or one that does not say its version.

#### Scenario: Install while v3 is empty
- **WHEN** a user runs the one-line install, with or without a `dalan` on the computer
- **THEN** the script makes one download, from `/downloads/`

#### Scenario: Install with v3 open
- **WHEN** a user runs the one-line install on a new computer, and another on a computer with `dalan` 2.224.0
- **THEN** the first downloads from `/downloads/v3/` and the second from `/downloads/`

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
