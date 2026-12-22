## ADDED Requirements

### Requirement: SITE-70 Password in front of a site
A site's owner MAY set a user name and a password for the site. Then a request without them SHALL get 401 with `WWW-Authenticate: Basic` and SHALL NOT reach the agent. The server SHALL keep only a slow hash of the password, SHALL take the `Authorization` header it checked off the request, and SHALL allow at most `Sites:PasswordTriesPerMinute` wrong tries per address. It SHALL work the same on the site's own domains.

#### Scenario: Wrong and right password
- **GIVEN** `shop` has a password
- **WHEN** a visitor opens it with no password, then with the right one
- **THEN** the first answer is 401 and the agent gets nothing; the second reaches the app without the password

#### Scenario: Too many tries
- **WHEN** one address sends more wrong passwords in a minute than allowed
- **THEN** it gets 429, also with the right password, until the minute is over

### Requirement: SITE-71 Allowed addresses of a site
A site's owner MAY set up to `Sites:AllowedRangesPerSite` IPv4 and IPv6 addresses or CIDR ranges. Then a request from any other address SHALL get 403 and SHALL NOT reach the agent. The address SHALL be the real one of the connection (SEC-10). An empty list SHALL allow everyone.

#### Scenario: Inside and outside
- **GIVEN** `shop` allows `5.6.7.0/24`
- **WHEN** visitors from `5.6.7.8` and `9.9.9.9` open it
- **THEN** the first reaches the app and the second gets 403

#### Scenario: Bad range
- **WHEN** the owner saves `5.6.7.0/99`
- **THEN** the answer is 400 `bad_range` and the old list stays
