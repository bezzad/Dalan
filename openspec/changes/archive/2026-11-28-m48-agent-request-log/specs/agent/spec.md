## ADDED Requirements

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
