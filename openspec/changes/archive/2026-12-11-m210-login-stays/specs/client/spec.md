## MODIFIED Requirements

### Requirement: CLI-63 Back to where the person came from
After a login the client SHALL show the address the person came from (`next`), taken from `?next=` or from `sessionStorage` key `dalan.next`, which the client SHALL keep before it leaves for GitHub or Google and clear after use (CLI-186). Only an internal path SHALL be accepted. With no accepted address, a login SHALL stay on the address it started from: from `/` the landing page, on a guide (`/guide/...`) with its query (CLI-149).

#### Scenario: Internal path
- **GIVEN** `next` is `/guide/site`
- **WHEN** the login ends
- **THEN** the screen is `/guide/site`

#### Scenario: Foreign address
- **GIVEN** `next` is `//evil.example` or `https://evil.example` or `/\evil.example`
- **WHEN** the login ends on `/`
- **THEN** the address is ignored and the person stays on `/`

#### Scenario: What an internal path is
- **GIVEN** `next` does not start with exactly one `/`, or starts with `//` or `/\`, or has a `\` or a control character, or is longer than 2048 characters, or is `javascript:x`
- **WHEN** the login ends
- **THEN** the address is ignored

#### Scenario: GitHub round trip
- **GIVEN** the person pressed "Log in with GitHub" on `/guide/site`
- **WHEN** GitHub sends them back to `/`
- **THEN** after the login the screen is `/guide/site` and `dalan.next` is empty

#### Scenario: No address
- **GIVEN** the person presses "Log in" on the landing page `/` with no `next`
- **WHEN** the login ends
- **THEN** the screen is the landing page `/`, not My bots, a chat or the console

#### Scenario: A guide with its query
- **GIVEN** a visitor on `/guide/bot?mode=ai` presses Log in
- **WHEN** the login ends
- **THEN** the screen is `/guide/bot?mode=ai`

## ADDED Requirements

### Requirement: CLI-186 The kept return address is for one round trip
The address kept in `dalan.next` (CLI-63) SHALL hold the path and the time it ends, `next_seconds` (AUTH-16) after it was kept. The client SHALL take it once and clear it at the same time; an ended one SHALL be ignored and cleared. A logout, a login error that comes back from GitHub or Google, and a finished login SHALL clear it, so an old address never steers a later login.

#### Scenario: Ended
- **GIVEN** `/@weather_bot` was kept longer ago than `next_seconds`
- **WHEN** the person logs in from `/`
- **THEN** the screen is `/` and `dalan.next` is empty

#### Scenario: Once
- **GIVEN** `/guide/site` was kept
- **WHEN** it is taken twice
- **THEN** the first gives `/guide/site` and the second nothing

#### Scenario: Logout
- **GIVEN** an address is kept
- **WHEN** the person logs out
- **THEN** `dalan.next` is empty

#### Scenario: Error back from GitHub
- **GIVEN** an address is kept and GitHub sends back `/?login_error=...`
- **WHEN** the login screen shows the error
- **THEN** `dalan.next` is empty
