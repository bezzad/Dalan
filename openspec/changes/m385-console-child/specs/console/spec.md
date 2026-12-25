## ADDED Requirements

### Requirement: CON-468 The console's half of the contract
`console prepare --url <address> --folder <folder> --json` SHALL do the console's half of the setup (CON-28) and print JSON. `console start --tunnel` SHALL read the first line of contract 1 from stdin (`docs/CONSOLE-CONTRACT.md`), serve, and print `ready`; it SHALL answer a request only with that line's proof and for that line's host (CON-85, CON-467). When stdin closes it SHALL print `stopped`, free the port and exit with 0.

#### Scenario: Prepare
- **WHEN** `console prepare --url https://mypc.dalans.ir --folder . --json` runs
- **THEN** it prints one JSON object with `v` 1 and the console's port, and the console is on, with `auth dalan` and that address

#### Scenario: May dalan update now
- **WHEN** `dalan` asks, and an update must wait (CON-67)
- **THEN** the console prints the event `busy` with `true`

#### Scenario: dalan is killed
- **WHEN** `dalan run` dies by SIGKILL
- **THEN** the console ends and its port is free within 10 seconds

#### Scenario: The proof stays inside
- **WHEN** the console runs
- **THEN** the proof is in no output, file, command line or environment of it or of a program it starts

#### Scenario: A bad first line
- **WHEN** the first line is not JSON, has another `v`, no `host` or a proof that is not 256 bits, or stdin is closed
- **THEN** the exit code is 2, the port is never taken, and the line is not in the output

#### Scenario: Something is missing on a request
- **WHEN** a request comes to the port with no proof or a wrong one, no `X-Dalan-Auth-Time`, or another forwarded host
- **THEN** it gets 401

#### Scenario: A program below the console
- **WHEN** the console starts a shell or an assistant
- **THEN** that program has neither the contract's stdin nor its stdout

### Requirement: CON-469 The port first
The console SHALL take its port before it removes any file of an earlier run; a console that cannot take the port SHALL change nothing. Run by `dalan`, it SHALL wait up to `port_wait` seconds for a port that is in use.

#### Scenario: A second console
- **GIVEN** a running console with files in `runtime/`
- **WHEN** a second one starts on the same folder and port
- **THEN** it says that it cannot listen, ends with exit code 2, and the files are still there

## MODIFIED Requirements

### Requirement: CON-29 The agent serves the console
When a saved site is the console site, `dalan run` (and so `dalan start` and the service) SHALL run the console as its own process from the same file (AGT-38), on the console's loopback port; a console that cannot start
(root, port taken) SHALL be reported and SHALL NOT stop the other sites.

#### Scenario: Service
- **GIVEN** a config with a console site on port 8792
- **WHEN** `dalan run` starts
- **THEN** `127.0.0.1:8792` answers as the console, with no `dalan console serve`

### Requirement: CON-35 Restart from the page
⚙︎ Settings SHALL show the console's version and data folder, and a Restart button. Restart SHALL read everything
again from the store (settings, accounts) and SHALL tell the page; when `dalan` runs the console (the service,
`dalan start`, `dalan run`), the console SHALL also exit so `dalan` starts it again (AGT-38). `dalan console accounts add`
and `list` SHALL print the data folder, so a store of another user or folder is easy to see.

#### Scenario: An account added from the command line
- **GIVEN** a running console
- **WHEN** `dalan console accounts add work` runs on the same folder
- **THEN** the next `/api/state` lists `work`

#### Scenario: Restart by hand
- **GIVEN** a console run with `dalan console serve`
- **WHEN** the page posts Restart
- **THEN** it answers with `restarting: false` and the state read again, and the console keeps running

#### Scenario: Restart in the service
- **GIVEN** the service runs the console and the site `shop`
- **WHEN** the page posts Restart
- **THEN** the console starts again and `shop` stays online

### Requirement: CON-85 The agent proves itself
The agent SHALL make a random secret at each start of the console, keep it only in memory, give it to the console
only through its stdin (AGT-38), and add it as the header `X-Tunnel-Proof` to every request it forwards to its
console site (replacing one a visitor sent); it SHALL add it to no other site. With `auth dalan`, only a loopback
request with that header SHALL count as from the local agent, on every system. So a console run by hand in its own
process (`dalan console serve`), which has no secret, SHALL refuse every request there.

#### Scenario: A visitor's own header
- **WHEN** a visitor sends `X-Tunnel-Proof: guess`
- **THEN** the console gets the agent's value, not `guess`

#### Scenario: Another program on the PC
- **WHEN** another program, also one of the same user, connects to the console's port with no header or a wrong one
- **THEN** it gets 401 "not from the local Dalan agent"
