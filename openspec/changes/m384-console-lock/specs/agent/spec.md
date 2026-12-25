## ADDED Requirements

### Requirement: AGT-37 The console is reached at 127.0.0.1 only
The agent SHALL connect to exactly `127.0.0.1` for a request that carries its proof (CON-85), never to the name `localhost`, so a program on `[::1]` gets neither the request nor the proof. `Host` SHALL stay `localhost:<port>`.

#### Scenario: Another program on ::1
- **GIVEN** a computer where `localhost` is `::1` first, the console on `127.0.0.1:8792` and another program on `[::1]:8792`
- **WHEN** the owner opens the console
- **THEN** the console answers and the other program gets nothing

## MODIFIED Requirements

### Requirement: AGT-07 Forward to the local app
The agent SHALL send each request to `http://localhost:<port>` of its site (the console site: AGT-37) with `Host: localhost:<port>` and the other headers, and return the status, headers and body. When the local app does not answer, the visitor SHALL get 502 with a page that names the port. The body SHALL go back in one message when it ends quickly, else in parts (AGT-12).

#### Scenario: Local app stopped
- **GIVEN** nothing listens on port 3000
- **WHEN** a visitor opens the site of port 3000
- **THEN** the visitor gets 502 and the page says port 3000 does not answer

#### Scenario: Small answer
- **WHEN** the app answers with a short body at once
- **THEN** the agent sends it in one message
