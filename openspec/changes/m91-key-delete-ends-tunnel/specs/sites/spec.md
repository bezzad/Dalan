## ADDED Requirements

### Requirement: SITE-43 A deleted key ends its tunnel
A tunnel SHALL remember the access key or the login session that opened it. When that key is deleted or expires, or that login session ends (logout, "end other sessions"), every tunnel it opened SHALL end: an open WebSocket SHALL close and its sites SHALL be offline within `Sites:AccessCheckSeconds`, and a new tunnel with the same key or session SHALL get 401. Tunnels opened by the user's other keys and sessions SHALL stay.

#### Scenario: Key deleted while connected
- **GIVEN** an agent connected by WebSocket with access key K
- **WHEN** the owner deletes K and `Sites:AccessCheckSeconds` pass
- **THEN** the WebSocket is closed, the site is offline, and a new tunnel with K gets 401

#### Scenario: Key expired while connected
- **GIVEN** an agent connected by WebSocket with access key K
- **WHEN** K expires and `Sites:AccessCheckSeconds` pass
- **THEN** the WebSocket is closed and the site is offline

#### Scenario: Login session ended
- **GIVEN** a tunnel opened with a login session S
- **WHEN** the user ends S from another device and `Sites:AccessCheckSeconds` pass
- **THEN** the tunnel's WebSocket is closed

#### Scenario: Another key stays
- **GIVEN** two agents of one owner, connected with keys K1 and K2
- **WHEN** the owner deletes K1 and `Sites:AccessCheckSeconds` pass
- **THEN** only the tunnel of K1 is closed; the site of K2 stays online
