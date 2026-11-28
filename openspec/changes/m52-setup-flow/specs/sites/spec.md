## ADDED Requirements

### Requirement: SITE-27 The owner sees the last requests of a site
For each site the server SHALL keep, in memory only, its last `Sites:TrafficRequests` visitor requests (default 50; 0 keeps none): an id, the time, the visitor's address, the method, the path without its query, the status and the time it took in milliseconds. `GET /api/sites/{id}/requests?after=<id>` SHALL give the owner the newer ones, oldest first; another user gets 404. A deleted site's requests SHALL be forgotten. Demos are not kept. The legal record stays `admin.access_log` (ADM-01).

#### Scenario: Requests
- **GIVEN** a visitor from `5.6.7.8` asked `/hello?token=secret` (200) and `/missing` (404)
- **WHEN** the owner asks for the site's requests, then asks again after the first id
- **THEN** the first answer has both, `/hello` with no query and `5.6.7.8`; the second has only `/missing`

#### Scenario: Only the last ones, only the owner
- **GIVEN** `Sites:TrafficRequests` is 2 and the site had `/a`, `/b` and `/c`
- **WHEN** the owner and another builder ask
- **THEN** the owner gets `/b` and `/c`; the other builder gets 404
