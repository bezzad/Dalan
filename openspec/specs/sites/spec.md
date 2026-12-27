# sites Specification

## Purpose
Defines how a builder's local web app gets a public address under the sites domain: site names, tunnel sessions from the agent, and routing of public requests through the tunnel, kept apart from the Dalan site itself.

## Requirements

### Requirement: SITE-01 Sites own their schema
The Sites service SHALL keep sites in the PostgreSQL schema `sites`, one row per site with its owner's user id and its name, the name unique.

#### Scenario: Schema after start
- **WHEN** the server has started on an empty database
- **THEN** the table `sites.sites` exists with a unique name

### Requirement: SITE-02 Site names
A site name SHALL be 3 to `Sites:MaxNameLength` characters of `a-z`, `0-9` and `-`, not starting or ending with `-`, compared and stored in lower case. A name in `Sites:ReservedNames` SHALL be refused.

#### Scenario: Good name in capitals
- **WHEN** a builder opens a tunnel for `MySite`
- **THEN** the site `mysite` is made

#### Scenario: Bad or reserved name
- **WHEN** a builder opens a tunnel for `-x`, `a_b` or `api`
- **THEN** the call fails with `bad_name` and no site is made

### Requirement: SITE-03 Only builders open tunnels; the first claim owns the name
Opening a tunnel SHALL need a session or an access key of an approved builder or an admin. A free name SHALL become the caller's site. A name owned by another user SHALL fail with `name_taken`, and a new site over `Sites:MaxSitesPerBuilder` with `site_limit`. When one name fails, no site of the call is made.

#### Scenario: Not a builder
- **WHEN** a user who is not a builder opens a tunnel
- **THEN** the call fails with 403 `not_builder`

#### Scenario: Name of another builder
- **GIVEN** builder A owns `mysite`
- **WHEN** builder B opens a tunnel for `mysite`
- **THEN** the call fails with 409 `name_taken`

#### Scenario: Too many sites
- **GIVEN** a builder who owns `Sites:MaxSitesPerBuilder` sites
- **WHEN** they open a tunnel for a new name
- **THEN** the call fails with `site_limit`

### Requirement: SITE-04 One session per site, the newest wins
Opening a tunnel SHALL return a session id and the public address `<scheme>://<name>.<Sites:Domain>` of each site. A newer session of a site SHALL take that site from the older session. A session left with no site SHALL end, and its WebSocket SHALL be closed. A call on an unknown or ended session SHALL fail with 404 `session_ended`. With `Sites:Domain` empty, opening a tunnel SHALL fail with 503 `sites_off`.

#### Scenario: Second agent for the same site
- **GIVEN** an agent with an open session for `mysite` only
- **WHEN** a second agent opens a session for `mysite`
- **THEN** visitor requests go to the second agent, and the first agent's calls get `session_ended`

#### Scenario: Sites off
- **GIVEN** `Sites:Domain` is empty
- **WHEN** a builder opens a tunnel
- **THEN** the call fails with 503 `sites_off`

### Requirement: SITE-05 WebSocket transport
`GET /api/tunnel/sessions/{session}/ws` SHALL accept a WebSocket from the session's owner. The server SHALL send each visitor request as one text message and take each answer as one text message.

#### Scenario: Request over WebSocket
- **GIVEN** an agent connected by WebSocket for `mysite`
- **WHEN** a visitor asks `mysite` for `/hello?x=1`
- **THEN** the agent gets the method, path, query, headers and body, and the visitor gets the agent's status, headers and body

### Requirement: SITE-06 Long-polling transport
`GET /api/tunnel/sessions/{session}/requests` SHALL return the waiting requests at once, or wait up to `timeout` seconds (at most `Sites:PollTimeoutSeconds`) and return an empty list. `POST /api/tunnel/sessions/{session}/responses` SHALL take one answer. An answer to a request that already ended SHALL be dropped quietly.

#### Scenario: Request by long polling
- **GIVEN** an agent that polls for `mysite`
- **WHEN** a visitor asks `mysite` for `/`
- **THEN** the poll returns the request, and the answer the agent posts reaches the visitor

#### Scenario: Nothing to do
- **WHEN** an agent polls with timeout 5 and no visitor comes
- **THEN** the poll returns an empty list after 5 seconds

### Requirement: SITE-07 A silent session is offline
A session SHALL count as alive while its WebSocket is open or a poll waits, and for `Sites:SessionIdleSeconds` after its last poll. After that its sites SHALL be offline.

#### Scenario: Agent stops polling
- **GIVEN** an agent that polled once for `mysite`
- **WHEN** `Sites:SessionIdleSeconds` pass with no poll and a visitor comes
- **THEN** the visitor gets the offline answer

### Requirement: SITE-08 Public routing
A request to host `<name>.<Sites:Domain>` SHALL go to that site's session and nowhere else in Dalan. The match ignores a port; `Sites:Domain` MAY carry one for local work (`localhost:5000`). Hop-by-hop headers SHALL be dropped both ways; the visitor's `X-Forwarded-*` SHALL be replaced by the real client address, scheme and host. The answer SHALL NOT get Dalan's security headers. Status 1xx, 204, 304, or a `HEAD` request: no body. With `Sites:Domain` empty, no host is a site.

#### Scenario: Visitor headers
- **WHEN** a visitor from `5.6.7.8` sends `X-Forwarded-For: 1.1.1.1` and `Connection: x-secret` to a site
- **THEN** the agent gets `X-Forwarded-For: 5.6.7.8` and no `Connection` header

#### Scenario: Site paths are the site's
- **WHEN** a visitor asks a site for `/api/me`
- **THEN** the request goes to the agent, not to Dalan's own `/api/me`

#### Scenario: No Dalan headers on a site answer
- **WHEN** a site answers a visitor
- **THEN** the answer has no `Content-Security-Policy` that Dalan added

#### Scenario: Not modified
- **WHEN** the app answers 304 or 204 (even with a body)
- **THEN** the visitor gets that status with no body, and the next request on the same connection works

#### Scenario: Domain with a port
- **GIVEN** `Sites:Domain` `localhost:5000`
- **WHEN** a visitor opens `mysite.localhost:5000`
- **THEN** the request goes to the site `mysite`, and its address is `http://mysite.localhost:5000`

### Requirement: SITE-09 Offline and unknown sites
A request to a site with no alive session SHALL get 502 with a short page that says the site's computer is off (`site_offline`). A request to a name that is not a site SHALL get 404 (`site_not_found`).

#### Scenario: Agent not running
- **GIVEN** the site `mysite` with no agent
- **WHEN** a visitor opens it
- **THEN** the answer is 502 and the page names `site_offline`

#### Scenario: Unknown name
- **WHEN** a visitor opens `nothing.<Sites:Domain>`
- **THEN** the answer is 404

### Requirement: SITE-10 Request timeout
A request with no first answer message after `Sites:RequestTimeoutSeconds` SHALL get 504 (`site_timeout`). A streamed answer that has started SHALL NOT be cut by this time.

#### Scenario: Slow home app
- **WHEN** the agent takes a request and does not answer in time
- **THEN** the visitor gets 504

#### Scenario: Long stream
- **GIVEN** an answer whose first part came in time
- **WHEN** its parts keep coming for longer than the timeout
- **THEN** the visitor gets every part

### Requirement: SITE-11 Size limits
A visitor request body over `Sites:MaxBodyMb` SHALL get 413 and never reach the agent. One answer message over `Sites:MaxBodyMb` SHALL be refused and the visitor SHALL get 502. A streamed answer over `Sites:MaxAnswerMb` in total SHALL be stopped.

#### Scenario: Big upload
- **WHEN** a visitor posts a body over the limit
- **THEN** the answer is 413 and the agent gets nothing

#### Scenario: Endless answer
- **WHEN** a streamed answer passes `Sites:MaxAnswerMb`
- **THEN** the visitor's connection is closed and the agent is told to stop

### Requirement: SITE-12 Waiting requests per visitor address
At most `Sites:MaxPendingPerAddress` (start 200) requests from one client address SHALL be at the agent at once. More SHALL wait in a line, in order, up to `Sites:MaxQueuedPerAddress` (start 1000) requests, each for at most `Sites:RequestTimeoutSeconds`. A request beyond the line, or one that waited too long, SHALL get 429.

#### Scenario: A burst waits
- **GIVEN** `Sites:MaxPendingPerAddress` requests from one address at the agent
- **WHEN** that address sends one more
- **THEN** it waits, and goes to the agent when one of the others ends; another address is served at once

#### Scenario: Too many at once
- **GIVEN** `Sites:MaxPendingPerAddress` requests from one address at the agent and its line full
- **WHEN** that address sends one more
- **THEN** it gets 429 while another address is still served

### Requirement: SITE-13 The sites domain is not Dalan's domain
The server SHALL refuse to start when `Sites:Domain` is the host of `Admin:SiteUrl` or a name under it, because a site's script could then set cookies for Dalan.

#### Scenario: Sites under dalanet.ir
- **WHEN** the server starts with `Admin:SiteUrl` `https://dalanet.ir` and `Sites:Domain` `sites.dalanet.ir`
- **THEN** it stops with an error that names both settings

### Requirement: SITE-14 Access log of the agent
Every accepted tunnel call SHALL record the builder in the access log (ADM-01) with the real address and port.

#### Scenario: Agent opens a session
- **WHEN** an agent opens a session from `9.8.7.6:4000`
- **THEN** the access log has a `User` row for its builder with that address and port

### Requirement: SITE-15 Suspend ends the tunnel
A user who is suspended or no longer a builder SHALL lose their tunnels: new calls fail at once, and an open WebSocket SHALL close within `Sites:AccessCheckSeconds`.

#### Scenario: Suspended while connected
- **GIVEN** an agent connected by WebSocket
- **WHEN** the admin suspends its user and `Sites:AccessCheckSeconds` pass
- **THEN** the WebSocket is closed and the site is offline

### Requirement: SITE-16 My sites
`GET /api/sites` SHALL list the caller's sites with name, address and online state, with the sites domain and the agent's server address for the guide. `DELETE /api/sites/{id}` SHALL delete a site of the caller (or any site, for an admin), end its session and free its name.

#### Scenario: List and delete
- **GIVEN** a builder with the site `mysite` and its agent connected
- **WHEN** they list their sites, then delete `mysite`
- **THEN** the list shows it online, and after the delete the list is empty and a visitor gets 404

#### Scenario: Not your site
- **WHEN** builder B deletes a site of builder A
- **THEN** the answer is 404 and the site stays

### Requirement: SITE-17 Certificate only for a real site
`GET /api/sites/tls?domain=<host>` SHALL answer 200 only when the host is `name.<Sites:Domain>` and the name is claimed, the host is `Sites:DemoHost` and demos are on, or the host is an active own domain (SITE-50), and only to a caller on the server itself (the front proxy asks before it gets a certificate, OPS-15). Every other call SHALL answer 404.

#### Scenario: Claimed and unknown names
- **GIVEN** the claimed site `mysite`
- **WHEN** the front proxy asks about `mysite.<sites domain>`, then `nobody.<sites domain>`
- **THEN** the answers are 200, then 404

#### Scenario: The demo host
- **WHEN** the front proxy asks about the demo host
- **THEN** the answer is 200 when demos are on, else 404

#### Scenario: From the internet
- **WHEN** a client on the internet asks about `mysite.<sites domain>`
- **THEN** the answer is 404

### Requirement: SITE-18 Demo link
A builder's agent SHALL be able to open a demo: the server SHALL give it a random id of `Sites:DemoIdLength` (start 14) characters `[a-z0-9]` and the address `https://<Sites:DemoHost>/<id>/`, which works for `Sites:DemoHours` (start 24) hours. A builder SHALL have at most `Sites:MaxDemosPerBuilder` (start 3) live demos. An empty `Sites:DemoHost` SHALL turn demos off. The demo row SHALL stay after the end, with its owner.

#### Scenario: New demo
- **WHEN** a builder's agent opens a session with a new demo
- **THEN** it gets an address `https://<demo host>/<14 characters>/` that expires in 24 hours

#### Scenario: Too many demos
- **GIVEN** a builder with 3 live demos
- **WHEN** the agent asks for a fourth
- **THEN** the answer is 409 `demo_limit`

#### Scenario: Reconnect
- **GIVEN** a live demo whose agent lost its connection
- **WHEN** the agent opens a session with the same demo id
- **THEN** the demo works again at the same address; another builder's agent gets 404 for that id

### Requirement: SITE-19 Demo routing by path and cookie
On the demo host, a request for `/<id>/<rest>` of a live demo SHALL go to that demo as `/<rest>` with its query, and the answer SHALL set the cookie `dalan_demo=<id>` (`Path=/`, `Secure`, `HttpOnly`, `SameSite=Lax`) until the demo ends. `/<id>` SHALL redirect to `/<id>/`. A request for any other path with the cookie of a live demo SHALL go to that demo unchanged. Any other request SHALL get the 404 page.

#### Scenario: First visit
- **WHEN** a visitor opens `https://<demo host>/<id>/page?x=1`
- **THEN** the agent gets `/page?x=1`, and the answer sets the `dalan_demo` cookie

#### Scenario: The app's own link
- **GIVEN** a visitor with the `dalan_demo` cookie of a live demo
- **WHEN** the page loads `https://<demo host>/app.js`
- **THEN** the agent of that demo gets `/app.js`

#### Scenario: No demo
- **WHEN** a visitor with no cookie opens `https://<demo host>/app.js`
- **THEN** the answer is the 404 page

### Requirement: SITE-20 Demo end
A demo SHALL end when its time is over or when its owner ends it (`DELETE /api/tunnel/demos/<id>`). After the end its address and its cookie SHALL get 410 with the page "this demo has ended", and its tunnel SHALL stop carrying requests for it.

#### Scenario: Time over
- **GIVEN** a demo opened 24 hours ago
- **WHEN** a visitor opens its address
- **THEN** the answer is 410 with the "ended" page, and the agent gets nothing

#### Scenario: Owner stops it
- **WHEN** the owner ends the demo
- **THEN** its address answers 410 at once

### Requirement: SITE-21 The demo host's root goes to Dalan
On the demo host, a request for `/` with no cookie of a known demo SHALL get a 302 redirect to `Admin:SiteUrl`. With the cookie of a known demo, `/` SHALL follow SITE-19 and SITE-20. Any other path without a demo SHALL keep the 404 page. An empty `Admin:SiteUrl` SHALL keep the 404 page for `/`.

#### Scenario: Bare domain
- **GIVEN** `Admin:SiteUrl` is `https://dalan.test`
- **WHEN** a visitor with no cookie, or with the cookie of no demo, opens `https://<demo host>/`
- **THEN** the answer is 302 to `https://dalan.test/`

#### Scenario: Root of a live demo
- **GIVEN** a visitor with the `dalan_demo` cookie of a live demo
- **WHEN** the page loads `https://<demo host>/`
- **THEN** the agent of that demo gets `/`

#### Scenario: Wrong demo link
- **WHEN** a visitor with no cookie opens `https://<demo host>/nosuchdemo/`
- **THEN** the answer is the 404 page

### Requirement: SITE-22 Streamed answers
The agent SHALL be able to send an answer in parts (`more: true` until the last). The server SHALL write and flush each part to the visitor at once, and SHALL give the agent `Sites:StreamChunkKb` and `Sites:StreamWindow` when it opens a session. At most the window of parts SHALL be on the way per answer; more SHALL end that answer. When the visitor leaves, the agent SHALL be told to stop.

#### Scenario: Server-Sent Events
- **GIVEN** an app that sends one event, waits, then sends another
- **WHEN** a visitor opens the event stream through Dalan
- **THEN** the visitor gets the first event before the second is sent, and over WebSocket each written part gets an `ack`

#### Scenario: Visitor leaves
- **WHEN** a visitor closes a stream that is still running
- **THEN** over WebSocket the agent gets `cancel` for it and stops reading the app

#### Scenario: Stream by long polling
- **GIVEN** an agent on long polling
- **WHEN** it streams an answer
- **THEN** each part's `POST` returns after the part was written, the visitor gets every part in order, and a part for a request that ended gets 410 `request_gone`

### Requirement: SITE-23 A stopped agent is offline at once
`DELETE /api/tunnel/sessions/{session}` SHALL end the caller's session. When the WebSocket of a session closes, the server SHALL end that session. Visitors waiting on an ended session SHALL get 502 `site_offline` at once.

#### Scenario: Ctrl+C
- **GIVEN** a site online
- **WHEN** its agent ends the session
- **THEN** the next visitor gets 502 `site_offline` at once, and the list shows the site offline

#### Scenario: WebSocket closed
- **WHEN** the agent's WebSocket closes
- **THEN** the session ends and a visitor gets 502 at once

### Requirement: SITE-24 Reserve a name
`POST /api/sites` with `{"name": "<name>"}` SHALL claim the name for the calling builder by the rules of SITE-02 and SITE-03, with no agent: 201 with the site (offline), 200 when the caller already owns it, 400 `bad_name`, 409 `name_taken` or 409 `site_limit`.

#### Scenario: Reserve
- **WHEN** a builder reserves `mysite`
- **THEN** the answer is 201, the list has `mysite` offline, and another builder gets 409 `name_taken` for it

#### Scenario: Taken
- **GIVEN** `shop` belongs to another builder
- **WHEN** a builder reserves `shop`
- **THEN** the answer is 409 `name_taken`

### Requirement: SITE-25 The admin hears of each new site
Any builder MAY make a permanent site, with no approval. Each new site name, by a claim (SITE-03) or a reserve (SITE-24), and each new demo link (SITE-18) SHALL add a notice (NTF-12) for every admin to check it: its address, the builder's name and id, and a link to the builder's admin page (CLI-93). A reconnect to an own name or a live demo SHALL NOT. A builder SHALL give at most one notice for a site name, ever; another builder who makes that name gives one again.

#### Scenario: Reserve
- **WHEN** user 7 reserves `shop`
- **THEN** each admin's inbox has a notice with `shop.<sites domain>`, user 7's name and the link `/dashboard/admin/users/7`

#### Scenario: Same name again
- **WHEN** user 7's agent connects again with `shop`
- **THEN** no new notice is added

#### Scenario: New demo
- **WHEN** user 7's agent opens a new demo
- **THEN** each admin's inbox has a notice with `<demo host>/<id>/`, user 7's name and the link `/dashboard/admin/users/7`; opening the same live demo again adds none

#### Scenario: Deleted and made again
- **GIVEN** user 7 made `shop` and then deleted it
- **WHEN** user 7's agent connects with `shop` again, also after a server restart
- **THEN** the site is made and no new notice is added

#### Scenario: Another builder takes the name
- **GIVEN** user 7 deleted `shop`
- **WHEN** user 8 reserves `shop`
- **THEN** each admin's inbox has one new notice with user 8's name

#### Scenario: Two claims at once
- **WHEN** two claims of `shop` by user 7 arrive at the same moment
- **THEN** each admin's inbox has one notice

#### Scenario: Sites made before
- **GIVEN** user 7 had `shop` before this rule
- **WHEN** they delete it and make it again
- **THEN** no notice is added

### Requirement: SITE-26 Login on the proxy
A site owner MAY require Dalan login on the proxy (in My apps, or `dalan http --login`). Then a visitor with no login cookie SHALL be sent through AUTH-41 (Dalan's own client) and back to `/.dalan/callback` on the site host, which sets a host-only cookie (HttpOnly, Secure, `Sites:LoginCookieHours`, start 24). Each request SHALL reach the site with `X-Dalan-User` (AUTH-43 `sub`) and `X-Dalan-Name`; the visitor's own headers of these names SHALL be dropped. `/.dalan/logout` SHALL end it.

#### Scenario: A visitor with no login
- **GIVEN** `shop` requires login
- **WHEN** a visitor opens `https://shop.dalans.ir/cart`
- **THEN** they go to Dalan's login and consent, then back to `/cart`, and the site gets `X-Dalan-User` and `X-Dalan-Name`

#### Scenario: Forged header
- **WHEN** a visitor sends their own `X-Dalan-User`
- **THEN** the site never sees it

### Requirement: SITE-27 The owner sees the last requests of a site
For each site the server SHALL keep, in memory only, its last `Sites:TrafficRequests` visitor requests (default 50, 1 to 500): an id, the time, the visitor's address, the method, the path without its query, the status and the time it took in milliseconds. `GET /api/sites/{id}/requests?after=<id>` SHALL give the owner the newer ones, oldest first; another user gets 404. A deleted site's requests SHALL be forgotten. Demos are not kept. The legal record stays `admin.access_log` (ADM-01).

#### Scenario: Requests
- **GIVEN** a visitor from `5.6.7.8` asked `/hello?token=secret` (200) and `/missing` (404)
- **WHEN** the owner asks for the site's requests, then asks again after the first id
- **THEN** the first answer has both, `/hello` with no query and `5.6.7.8`; the second has only `/missing`

#### Scenario: Only the last ones, only the owner
- **GIVEN** `Sites:TrafficRequests` is 2 and the site had `/a`, `/b` and `/c`
- **WHEN** the owner and another builder ask
- **THEN** the owner gets `/b` and `/c`; the other builder gets 404

### Requirement: SITE-28 A site remembers its first connection
When an agent opens a session for a site (SITE-04) and the site has no `connected_at`, the server SHALL set it to now. A site whose name was only reserved (My apps) SHALL keep `connected_at` empty. The funnel (ADM-26) reads it.

#### Scenario: First connection
- **GIVEN** a site `blog` reserved in My apps
- **WHEN** the agent opens a session for `blog`, and later again
- **THEN** `connected_at` is the time of the first session and does not change

### Requirement: SITE-28 A site needs a proven phone
Claiming a site name (SITE-03, `POST /api/sites`, a reserve) and opening a tunnel SHALL need a proven phone (AUTH-48): else 403 `phone_required`. With `Identity:NationalIdCheck` on it SHALL also need a national id (403 `national_id_required`) that the check matches (AUTH-50; else 403 `national_id_mismatch`, or 503 `national_id_unknown` when it cannot answer). An admin SHALL need neither. Demos are not sites and need neither.

#### Scenario: Email user
- **GIVEN** a builder with an email and no proven phone
- **WHEN** they claim `mysite`
- **THEN** the answer is 403 `phone_required` and no site is made

#### Scenario: Proven phone
- **GIVEN** a builder with a proven phone
- **WHEN** they claim `mysite`
- **THEN** the site is theirs

### Requirement: SITE-29 Only the owner, with a passkey
A site's login mode SHALL be `off`, `dalan` (SITE-26) or `passkey`, set by `PUT /api/sites/{id}/login` with `{"mode":"passkey","fresh":["/admin"]}` (`{"on":true}` stays `dalan`). In mode `passkey` the proxy SHALL pass a request only with a passkey session of the site's owner (SITE-32). Without one, a `GET` or `HEAD` that is not a WebSocket upgrade SHALL be sent (302) to `/.dalan/passkey?r=<path and query>`; any other request and every WebSocket upgrade SHALL get 401 `passkey_required`.

#### Scenario: A stranger opens the site
- **GIVEN** `vault` is in mode `passkey`
- **WHEN** a visitor with no session opens `/notes?id=1`
- **THEN** they are sent to `/.dalan/passkey?r=%2Fnotes%3Fid%3D1` and the agent gets nothing

#### Scenario: A call or an upgrade with no session
- **WHEN** a visitor with no session posts to `/api`, or asks a WebSocket upgrade of `/live`
- **THEN** both get 401 `passkey_required`

### Requirement: SITE-30 Passkeys of the owner
The relying party id SHALL be the host of `Sites:Domain`, so one passkey opens all the owner's sites in mode `passkey`. Registration and login SHALL require user verification; registration SHALL ask for a discoverable credential and no attestation. The origin in the client data SHALL be exactly the site's address. A passkey SHALL count only for its owner's sites. An owner MAY have many passkeys; the user handle SHALL be random and stay the owner's.

#### Scenario: Login with the passkey
- **GIVEN** the owner of `vault` registered a passkey
- **WHEN** the visitor asks `/.dalan/passkey/login/options`, signs the challenge with that passkey and posts it to `/.dalan/passkey/login`
- **THEN** the answer sets the session cookie, and the next request reaches the site

#### Scenario: Wrong origin, another owner, no user verification
- **WHEN** the signed client data names `https://evil.<Sites:Domain>`, or the passkey is another owner's, or the authenticator did not verify the user
- **THEN** the login fails with 400 `passkey_failed` and no cookie is set

### Requirement: SITE-31 Registration only with a one-time link
A passkey SHALL be added only with a link from `POST /api/sites/passkeys/links` (builder; body `{"site":"vault","proof":"<optional>"}`, else the owner's first site) or from the device page (SITE-61): `<site address>/.dalan/passkey/register#<token>`. The token SHALL be random, kept only as its SHA-256 hash, live `Sites:PasskeyLinkMinutes` (start 15; `Sites:PasskeyQrMinutes` for a link made with the proof or on the device page) and work once. A finished registration also starts a session.

#### Scenario: The link as a QR
- **WHEN** `POST /api/sites/passkeys/links` makes a link
- **THEN** the answer also holds `"qr"`: the link as a QR in text (half blocks), for a terminal

#### Scenario: A link that cannot be made
- **WHEN** the site is another user's, the caller has no site, or the owner needs the proof
- **THEN** the answer is 404 `site_not_found`, 409 `no_site` or 403 `passkey_proof_required` (SITE-60)

#### Scenario: The link works once
- **GIVEN** a link of the owner of `vault`
- **WHEN** a passkey is registered with it, and then the same link is used again
- **THEN** the first registration is saved; the second gets 400 `link_used_or_expired`

#### Scenario: An old link, or another owner's site
- **WHEN** the link is older than its life, or it is opened on a site of another owner
- **THEN** the registration fails with 400 `link_used_or_expired` and no passkey is saved

### Requirement: SITE-32 The passkey session
A login SHALL set the cookie `__Host-dalan_passkey`: host-only, `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, alive `Sites:PasskeyLoginHours` (start 24) from the passkey check, however often it is used, protected by ASP.NET Core Data Protection, with the site, the passkey and the time of the check. It SHALL count only on its site and only while its passkey exists.

#### Scenario: The cookie of another site
- **WHEN** the session cookie of `vault` is sent to `diary`, a site of the same owner
- **THEN** `diary` treats the visitor as having no session

#### Scenario: The cookie
- **WHEN** a login succeeds
- **THEN** the `Set-Cookie` of `__Host-dalan_passkey` has `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/` and no `Domain`

#### Scenario: A day later
- **GIVEN** a session that is used all day
- **WHEN** 24 hours have passed since the passkey check
- **THEN** it opened the site until then, and the next page load is sent to `/.dalan/passkey`

### Requirement: SITE-33 Revoke every passkey
`GET /api/sites/passkeys` SHALL list the caller's passkeys (id, name, created, last used). `DELETE /api/sites/passkeys/{id}` SHALL remove one and `DELETE /api/sites/passkeys` all of them and every unused link. Every session made with a removed passkey SHALL end at once.

#### Scenario: Revoke all
- **GIVEN** the owner has two passkeys and a live session on `vault`
- **WHEN** the owner calls `DELETE /api/sites/passkeys`
- **THEN** the list is empty, the next request with the old cookie is sent to `/.dalan/passkey`, and an unused link fails

### Requirement: SITE-34 Passkey calls are limited and logged
The `POST` calls under `/.dalan/passkey` SHALL be at most `Sites:PasskeyCallsPerMinute` (start 20) per visitor address per minute; more get 429 `too_many_attempts`. Each login and registration, done or failed, SHALL be in the audit log on the site's owner with the site and the visitor's address (`site.passkey.login`, `site.passkey.login_failed`, `site.passkey.register`, `site.passkey.register_failed`). A login SHALL be in the access log (ADM-01) as the owner.

#### Scenario: Too many tries
- **GIVEN** `Sites:PasskeyCallsPerMinute` is 3
- **WHEN** one address posts 4 logins to `vault` in a minute
- **THEN** the fourth gets 429 `too_many_attempts`, and the three failed tries are in the audit log

### Requirement: SITE-35 No call from another origin
On a site in mode `passkey`, a request other than `GET`, `HEAD` or `OPTIONS`, and every WebSocket upgrade, whose `Origin` header is not the site's own address SHALL get 403 `cross_origin`, also with a session. All sites share the sites domain, so `SameSite` alone does not stop a sibling site.

#### Scenario: A call from another site
- **GIVEN** the owner has a passkey session on `vault`
- **WHEN** a page of `evil.<Sites:Domain>` posts to `vault` with the owner's cookie
- **THEN** the answer is 403 `cross_origin` and the agent gets nothing

### Requirement: SITE-36 Fresh passkey check for sensitive paths
A site in mode `passkey` MAY have fresh paths. For a path equal to one or under it, a session whose check is older than `Sites:PasskeyFreshMinutes` (start 5) SHALL count as no session: 302 to `/.dalan/passkey?r=<path>&fresh=1` for a page load, else 401 `fresh_passkey_required`.

#### Scenario: A sensitive path
- **GIVEN** `vault` has the fresh path `/admin` and the owner logged in 6 minutes ago
- **WHEN** the owner opens `/notes` and then `/admin/users`
- **THEN** `/notes` reaches the site; `/admin/users` goes to `/.dalan/passkey?r=%2Fadmin%2Fusers&fresh=1`

### Requirement: SITE-39 Add this device with the Dalan login
Only for an owner with no passkey and no lock (SITE-60): `/.dalan/passkey/add?r=<path>` SHALL start Dalan's login as SITE-26 does; the passkey page goes there by itself for a browser with no device mark (SITE-55). Back on `/.dalan/callback`, the proxy SHALL check that the user is the owner, make a one-time link (SITE-31) and send the browser to `/.dalan/passkey/register?r=<path>#<token>`, with no login cookie; a failed check shows `login_failed`.

#### Scenario: An owner with a passkey or a lock
- **WHEN** such an owner opens `/.dalan/passkey/add`
- **THEN** the page `passkey_proof_required` says "Open this site on a device that has your passkey, then Settings > Add a device"

#### Scenario: The owner adds the iPhone
- **GIVEN** `vault` is in mode `passkey`, its owner has no passkey yet and just logged in on Dalan in this browser
- **WHEN** the owner opens `vault` on an iPhone, is sent through Dalan's authorize step and back to `/.dalan/callback`
- **THEN** the browser goes to `/.dalan/passkey/register?r=%2Fnotes#<token>`, the passkey made there is saved, and the next request reaches the site

#### Scenario: The owner already has a passkey
- **GIVEN** the owner of `vault` has a passkey on the phone
- **WHEN** a desktop opens `/.dalan/passkey/add?r=%2F`
- **THEN** the page says to add the device from a device that has the passkey, and no Dalan login starts

### Requirement: SITE-41 Dalan's login for "Add this device"
Dalan's authorize step (AUTH-41) SHALL take the proxy's return of a site in mode `passkey` only for the site's owner, with no consent screen; any other user gets 403 `owner_only`. When this browser's Dalan session started more than `Sites:PasskeyAddLoginMinutes` (start 5) ago, the answer SHALL be 401 `fresh_login_required`, and Dalan's page asks for the login again.

#### Scenario: Another user
- **WHEN** a Dalan user who does not own `vault` goes through "Add this device"
- **THEN** Dalan's authorize step answers 403 `owner_only`, and no link is made

#### Scenario: An old Dalan login
- **GIVEN** the owner's Dalan session in this browser started 6 minutes ago
- **WHEN** the owner goes through "Add this device"
- **THEN** Dalan's authorize step answers 401 `fresh_login_required`; after a new login it goes on

### Requirement: SITE-40 The owner hears of every new passkey
Each added passkey (SITE-31, SITE-39) SHALL put a notice in the owner's inbox (NTF-12; pushed, else SMS, NTF-13) with the site, the device name and the visitor's address, linking to My apps. A notice that fails SHALL not undo the passkey.

#### Scenario: A new passkey
- **WHEN** a passkey named `iPhone` is added on `vault` from `5.6.7.8`
- **THEN** the owner's inbox has a notice that names `vault`, `iPhone` and `5.6.7.8`

### Requirement: SITE-37 A passkey visit tells the site who and when
In mode `passkey`, a request the gate lets through SHALL reach the site with `X-Dalan-User` (the owner's id for this site, the same value Dalan's login gives it, SITE-26), `X-Dalan-Name` (percent-encoded UTF-8) and `X-Dalan-Auth-Time` (Unix seconds of the owner's last passkey check). A visitor's own `X-Dalan-User`, `X-Dalan-Name` and `X-Dalan-Auth-Time` SHALL never reach the site.

#### Scenario: The owner opens a page
- **GIVEN** `vault` is in mode `passkey` and its owner Builder logged in with the passkey
- **WHEN** the owner opens `/notes` with their own `X-Dalan-User: admin` and `X-Dalan-Auth-Time: 1`
- **THEN** the site gets Builder's id for `vault`, the name `Builder` and the time of the passkey check, and never `admin` or `1`

### Requirement: SITE-38 The site learns the visitor's real scheme
The host SHALL take the scheme of a request from `X-Forwarded-Proto` only when it comes from an address in `Dalan:TrustedProxies` (the front proxy ends TLS), and the proxy SHALL send that scheme to the site as `X-Forwarded-Proto`.

#### Scenario: Through the front proxy, and a visitor's own header
- **GIVEN** `Dalan:TrustedProxies` is `10.0.0.5`
- **WHEN** a request for `shop` comes over http from `10.0.0.5` with `X-Forwarded-Proto: https`, and one from `5.6.7.9` with the same header
- **THEN** the site gets `X-Forwarded-Proto: https` for the first and `http` for the second

### Requirement: SITE-42 A passkey that is already there
On a site not in mode `passkey` (a link from a bot or the terminal), when the browser refuses a new passkey with `InvalidStateError` (the password manager already holds one of the owner's passkeys, listed in `excludeCredentials`), the add-passkey page SHALL say so in Persian and English: log in with that passkey, or pick another password manager. On a site in mode `passkey`, SITE-56 applies.

#### Scenario: Chrome already has the owner's passkey
- **GIVEN** Chrome's password manager holds a passkey of the owner of `vault`, which is not in mode `passkey`
- **WHEN** the owner adds a passkey on `vault` with a link and picks Chrome
- **THEN** the page says that this password manager already has a passkey, not "It did not work"

### Requirement: SITE-43 The server tells the agent of a new version
The agent SHALL send its version when it opens a session. When the signed manifest of the server's agent files (DEL-11) names a newer version, the answer SHALL carry `update` with that `version` and `Sites:AgentMinVersion`. An agent older than `Sites:AgentMinVersion`, or with no version while it is set, SHALL get 426 `update_required` and no session. A build of no release (a `+` part) gets neither.

#### Scenario: Newer version
- **GIVEN** the server's manifest names 1.120.0
- **WHEN** an agent of 1.110.0 opens a session
- **THEN** the answer has `update` with `version` 1.120.0, and the agent prints that a new version is out

#### Scenario: Older than the minimum
- **GIVEN** `Sites:AgentMinVersion` is 1.120.0
- **WHEN** an agent of 1.110.0 opens a session
- **THEN** it gets 426 `update_required` and its sites stay offline

### Requirement: SITE-44 What the update needs from the server
The server SHALL serve `manifest.json` and `manifest.sig` of its agent folder under `/downloads`, and the `update` answer (SITE-43) SHALL carry `idle_seconds` (`Sites:AgentUpdateIdleSeconds`) and `health_seconds` (`Sites:AgentUpdateHealthSeconds`); the 426 answer carries `health_seconds` too.

#### Scenario: Update answer
- **GIVEN** a newer signed release on the server
- **WHEN** an older agent opens a session
- **THEN** `update` has `idle_seconds` and `health_seconds`, and `/downloads/manifest.json` and `/downloads/manifest.sig` answer 200

### Requirement: SITE-45 A site's requests come a page at a time
`GET /api/sites/{id}/requests` SHALL take `after` (newer than this id), `before` (older than this id) and `limit`, and SHALL give at most `limit` of the newest matching requests, oldest first, never more than `Sites:TrafficPageSize` (default 20, 5 to 100), and `older`: whether a kept request is older than the first one given. Only the owner; another user gets 404 (SITE-27).

#### Scenario: Pages
- **GIVEN** `Sites:TrafficPageSize` is 2 and the site had `/a` to `/e`
- **WHEN** the owner asks with `limit=50`, then with `before` the first id of each answer
- **THEN** the answers are `/d /e` (older), `/b /c` (older), then `/a` (no older); `limit=1` gives `/e`

### Requirement: SITE-46 Own domains of a site
The Sites service SHALL keep the own domains (custom hosts) of sites in `sites.domains`: the site, the host in lower case, a verify token, and when it was made, verified, last checked and stopped. A host SHALL belong to at most one site. A site SHALL have at most `Sites:CustomDomainsPerSite` hosts. Only the site's owner adds and removes them. With `Sites:CustomDomainsEnabled` off, no host is added, checked, routed or given a certificate.

#### Scenario: One host, one site
- **GIVEN** `shop.example.ir` is a host of site `alpha`
- **WHEN** the owner of site `beta` adds `shop.example.ir`
- **THEN** the call fails with 409 `domain_taken`

#### Scenario: Limit per site
- **GIVEN** `Sites:CustomDomainsPerSite` is 3 and the site has 3 hosts
- **WHEN** the owner adds a fourth
- **THEN** the call fails with `domain_limit`

#### Scenario: Turned off
- **GIVEN** `Sites:CustomDomainsEnabled` is false
- **WHEN** the owner adds a host
- **THEN** the call fails with 503 `domains_off`, and a verified host gets no answer from the site

### Requirement: SITE-47 A good host, never Dalan's own
A host SHALL be a public DNS name: Unicode names become punycode, at least two labels of `a-z`, `0-9` and `-` (1 to 63 each, not starting or ending with `-`), at most 253 characters, the last label not only digits. IP addresses, `localhost` and names under it SHALL be refused with `bad_domain`. The hosts of `Admin:SiteUrl`, `Admin:BotApiUrl` and `Sites:TunnelUrl`, `Sites:Domain`, `Sites:DemoHost`, the file view host, and every name under any of them SHALL be refused with `dalan_domain`.

#### Scenario: Good hosts
- **WHEN** the owner adds `WWW.Example.IR.` or `فروشگاه.ir`
- **THEN** `www.example.ir` and `xn--mgbtj4c7ad63e.ir` are kept

#### Scenario: Bad and Dalan hosts
- **WHEN** the owner adds `1.2.3.4`, `localhost`, `example`, `-a.ir`, `dalanet.ir`, `x.dalans.ir` or `api.dalanet.ir`
- **THEN** each fails with `bad_domain` or `dalan_domain`, and nothing is kept

### Requirement: SITE-48 Add and check an own domain
Adding a host SHALL answer a CNAME to `<name>.<Sites:Domain>` (on `@` for a main domain) and TXT `_dalan.<host>` with the token; never an IP address of Dalan. Check SHALL answer `txt`, `points` and `certificate` each with a reason when it fails. The pointer is right by the CNAME, or by CNAME flattening (scenario). `txt` and `points` together make it active. Checks per user are limited (`Sites:CustomDomainChecksPerMinute`); add, verify, remove are audited.

#### Scenario: Records of a subdomain
- **WHEN** the owner of `shop` adds `www.example.ir`
- **THEN** the answer is state `waiting`, CNAME `www.example.ir` to `shop.<sites domain>` and TXT `_dalan.www.example.ir` with a token, and the audit log has `site.domain.add`

#### Scenario: Records of a main domain
- **WHEN** the owner of `shop` adds `example.ir`, which has its own SOA
- **THEN** the pointer is CNAME `@` to `shop.<sites domain>`, never an A record or an IP address

#### Scenario: A flattened main domain
- **GIVEN** `example.ir` has the TXT and answers only the addresses that `shop.<sites domain>` has now
- **WHEN** the owner presses Check
- **THEN** `points` is true and the host is `active`; when Dalan moves and `shop.<sites domain>` gets new addresses, the flattened host follows with no change by the owner

#### Scenario: Both records right
- **GIVEN** DNS has the TXT with the token and the CNAME to `shop.<sites domain>`
- **WHEN** the owner presses Check
- **THEN** `txt` and `points` are true, the state is `active`, and the audit log has `site.domain.verify`

#### Scenario: Only the TXT
- **GIVEN** DNS has the TXT but the host points to another address
- **WHEN** the owner presses Check
- **THEN** `txt` is true, `points` is false with `points_elsewhere`, and the host stays `waiting`

#### Scenario: Too many checks
- **GIVEN** `Sites:CustomDomainChecksPerMinute` is 2
- **WHEN** the owner presses Check three times in a minute
- **THEN** the third answer is 429 `too_many_checks`

### Requirement: SITE-49 An own domain goes to its site
A request whose host is an active own domain SHALL go to its site exactly as `<name>.<Sites:Domain>` does (SITE-08 to SITE-12): the same login gate, traffic list, per-address limits and pages. The proxy SHALL find the site in memory, with no database call per request. A host that is waiting, failed or removed SHALL not reach any site.

#### Scenario: Active host
- **GIVEN** `www.example.ir` is active for `shop` and its agent is online
- **WHEN** a visitor asks for `https://www.example.ir/hello`
- **THEN** the agent of `shop` answers it, and the request shows in the traffic of `shop`

#### Scenario: Waiting host
- **GIVEN** `www.example.ir` is added but not active
- **WHEN** a visitor asks for it
- **THEN** it does not reach `shop`

### Requirement: SITE-50 Certificate for an active own domain
`GET /api/sites/tls?domain=<host>` (SITE-17) SHALL answer 200 for an active own domain of an existing site, only to a caller on the server itself; for a waiting, failed or unknown host 404.

#### Scenario: Active and waiting
- **GIVEN** `www.example.ir` is active and `shop.example.ir` is waiting
- **WHEN** the front proxy asks about both
- **THEN** the answers are 200, then 404

### Requirement: SITE-51 Own domains are checked again
Every `Sites:CustomDomainRecheckHours` the server SHALL check each active host again (TXT and pointer). When one is gone the host SHALL stop (not active, state `failed` with the reason), leave the proxy, and the owner SHALL get an inbox notice with the host and the reason. A DNS error SHALL change nothing. When an admin deletes a site, its hosts go with it and the owner gets a notice for each.

#### Scenario: TXT removed
- **GIVEN** `www.example.ir` is active and its TXT record is removed
- **WHEN** the recheck runs after `Sites:CustomDomainRecheckHours`
- **THEN** the host is `failed` with `txt_missing`, it no longer reaches `shop`, and the owner has a notice

#### Scenario: DNS does not answer
- **GIVEN** `www.example.ir` is active and DNS does not answer
- **WHEN** the recheck runs
- **THEN** the host stays active

#### Scenario: Site deleted
- **GIVEN** `www.example.ir` is active for `shop`
- **WHEN** `shop` is deleted
- **THEN** the host is gone and does not reach any site

### Requirement: SITE-52 Login modes on an own domain
On an own domain the Dalan login on the proxy (SITE-26) SHALL use the host the visitor opened for its return address and cookies. A site in mode passkey (SITE-29) SHALL answer every request on an own domain with 307 to the same path and query on `<name>.<Sites:Domain>`, because a passkey belongs to the sites domain.

#### Scenario: Dalan login
- **GIVEN** `shop` asks for Dalan's login and `www.example.ir` is active
- **WHEN** a visitor opens `https://www.example.ir/page`
- **THEN** Dalan's login is asked with `redirect_uri` `https://www.example.ir/.dalan/callback`

#### Scenario: Passkey site
- **GIVEN** `shop` is in mode passkey and `www.example.ir` is active
- **WHEN** a visitor opens `https://www.example.ir/admin?x=1`
- **THEN** the answer is 307 to `https://shop.<sites domain>/admin?x=1`

### Requirement: SITE-53 Which names are free
`GET /api/sites/free?names=a,b,c` SHALL, for a builder, answer `{"free": [...]}`: the asked names that are good (SITE-02, not reserved) and that no other builder owns, in the order asked. A name the caller already owns is free. At most `Sites:MaxFreeNameChecks` names; more is 400 `too_many_names`. It SHALL claim nothing.

#### Scenario: Taken and reserved
- **GIVEN** another builder owns `console`, and `www` is reserved
- **WHEN** a builder asks for `console,shell,www,terminal`
- **THEN** the answer is `["shell","terminal"]` and no site is made

### Requirement: SITE-54 The device mark of a browser with a passkey
After a passkey login (SITE-30) or a new passkey (SITE-31, SITE-39) on a site host, the answer SHALL also set the cookie `__Host-dalan_passkey_device`: host-only, `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, alive `Sites:PasskeyDeviceDays` (start 400). It SHALL only decide what a failed try on the page of SITE-55 shows, and never open the site.

#### Scenario: The mark after a login
- **WHEN** the owner of `vault` logs in with the passkey
- **THEN** the answer sets `__Host-dalan_passkey_device` with `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/` and no `Domain`

#### Scenario: The mark alone opens nothing
- **GIVEN** a browser has the mark of `vault` but no passkey session
- **WHEN** it opens `/notes`
- **THEN** it is sent to `/.dalan/passkey?r=%2Fnotes` and the agent gets nothing

### Requirement: SITE-55 The passkey page asks at once, and has no public door
`/.dalan/passkey` SHALL be the login page in every browser: it asks for the passkey as soon as it loads, with no tap where the browser allows it, and has no "Add this device". When that try finds no passkey or is cancelled, a browser with no device mark (SITE-54) SHALL go on by itself to Dalan's login of SITE-39 with the same `r` only when the owner has no passkey and no lock; else the page stays with "Try again" and the new device line.

#### Scenario: The new device line
- **WHEN** the page stays
- **THEN** it says "A new device? Open this site on a device that has your passkey, then Settings > Add a device."

#### Scenario: A browser with the device mark
- **WHEN** the try finds no passkey in a browser with the mark
- **THEN** the page shows "Try again", and "Log in with Dalan" only when SITE-39 is open

#### Scenario: The browser has the passkey but no mark
- **GIVEN** Chrome's password manager holds the owner's passkey and this browser has no mark
- **WHEN** the owner opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the page asks for the passkey at once, logs in with it and goes to `/notes`, never to the add page

#### Scenario: A stranger
- **WHEN** a visitor with no passkey of the owner's and no mark opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the try finds nothing; when the owner has no passkey yet the browser goes to `/.dalan/passkey/add?r=%2Fnotes` and Dalan's login lets only the owner through (SITE-41); when the owner has one, the page stays with "Try again" and the new-device line, and no Dalan login starts

#### Scenario: A browser that has a passkey
- **GIVEN** the owner logged in with a passkey in this browser before, and the session ended
- **WHEN** the owner opens `/.dalan/passkey?r=%2Fnotes`
- **THEN** the page asks for the passkey at once, and it has no "Add this device"

#### Scenario: A browser with the mark, cancelled
- **GIVEN** the browser has the mark and the owner has a passkey
- **WHEN** the owner cancels the passkey window
- **THEN** the page stays, with "Try again" and no "Log in with Dalan"

### Requirement: SITE-56 Add a passkey for this device
The page SITE-39 leads to SHALL be "Add a passkey for this device": it opens the system window as soon as it loads, where the browser allows it. On a site in mode `passkey`, when the password manager refuses because it already holds one of the owner's passkeys (`InvalidStateError`), the page SHALL log in with that passkey (SITE-30) at once instead of showing an error.

#### Scenario: The password manager already has the passkey
- **GIVEN** Chrome's password manager holds a passkey of the owner of `vault`
- **WHEN** the add page of `vault` asks for a new passkey and Chrome refuses with `InvalidStateError`
- **THEN** the page logs in with the passkey Chrome has and goes on to the site, with no error shown

#### Scenario: A passkey on another device
- **GIVEN** the owner's only passkey is on their phone
- **WHEN** the owner opens `vault` on a computer and the passkey window of SITE-55 offers the phone, and the owner signs with it
- **THEN** the session is set as in SITE-30, with the device mark, and the add page is never shown

### Requirement: SITE-59 A Windows hint on the add-passkey page
The add-passkey page (SITE-31) SHALL show a Windows Hello hint, in the language of the page (SITE-75), under the error when the
owner's own try fails in the browser on Windows (cancelled, timed out or refused, not an answer of Dalan): pick
"Windows Hello"; with no such choice, set a Windows PIN first (Settings > Accounts > Sign-in options), or open a new
link in Edge. Other systems and the login page SHALL NOT show it.

#### Scenario: Windows with no Windows Hello
- **GIVEN** the add-passkey page in Chrome on Windows
- **WHEN** the owner presses "Make the passkey" and the browser refuses it
- **THEN** the error and the Windows Hello hint are shown

#### Scenario: Another system
- **WHEN** the same happens on a Mac or a phone
- **THEN** only the error is shown

### Requirement: SITE-60 A new passkey only from a passkey or from the computer
Once the owner has a passkey or a console lock (SITE-62), a passkey link SHALL be made only from the device page with the owner's passkey session (SITE-61), or by `POST /api/sites/passkeys/links` with `"proof"` equal to the proof of one of the owner's console locks. Every other way SHALL get 403 `passkey_proof_required`, make no link and write `site.passkey.link_refused` in the audit log. An owner with no passkey and no lock gets the link as before (SITE-31).

#### Scenario: The account is taken, the passkey is not
- **GIVEN** the owner of `console` has a passkey on the phone
- **WHEN** someone with the owner's Dalan login asks `POST /api/sites/passkeys/links` with no proof, or opens `/.dalan/passkey/add` on `console`
- **THEN** the answer is 403 `passkey_proof_required`, no link is made, and the audit log has `site.passkey.link_refused`

#### Scenario: The first passkey
- **GIVEN** an owner with no passkey and no lock
- **WHEN** `dalan console setup` asks a link with the key
- **THEN** the link is made as before

#### Scenario: The computer's proof
- **GIVEN** the owner's console is locked with proof P
- **WHEN** the owner asks a link with `"proof":"P"`
- **THEN** the link is made and lives `Sites:PasskeyQrMinutes`; with another proof the answer is 403 `passkey_proof_required`

#### Scenario: The other doors are closed
- **GIVEN** the owner has a passkey
- **WHEN** a link is asked with a key or a session and no proof, by "Log in with Dalan" (SITE-39), or by the owner's bot (TG-27)
- **THEN** each is refused and no link is made

### Requirement: SITE-61 The device page: a QR for a new device
`/.dalan/passkey/device` on a site in mode `passkey` SHALL need the owner's passkey session on that site. It SHALL show a QR (made on the server, black on white) of a new one-time link (SITE-31) that lives `Sites:PasskeyQrMinutes` (start 5), the time left, "New code", "Copy link", and a field to approve a computer (SITE-62). The link comes from `POST /.dalan/passkey/device` (same origin, SITE-34) and is in the audit log.

#### Scenario: The desktop of a phone owner
- **GIVEN** the owner is logged in to `console` with the passkey on the phone
- **WHEN** the owner opens Settings > "Add a device" on the phone and scans the QR with the desktop's camera, or opens the link on the desktop
- **THEN** the desktop's register page makes a passkey on the desktop and logs it in

#### Scenario: Five minutes later
- **WHEN** the QR's link is used after `Sites:PasskeyQrMinutes`
- **THEN** it fails with 400 `link_used_or_expired`, and the page shows only "New code"

#### Scenario: No passkey session
- **WHEN** a browser with no passkey session opens `/.dalan/passkey/device`, or posts to it
- **THEN** the page goes to `/.dalan/passkey?r=%2F.dalan%2Fpasskey%2Fdevice`; the post gets 401 `passkey_required`

#### Scenario: The page in two languages
- **WHEN** the device page opens in Persian or in English
- **THEN** all its texts are in that one language (SITE-75), and the audit log of its link says "device page"

### Requirement: SITE-62 The console lock
`POST /api/sites/console/lock` (builder) with `{"site","proof","tunnel"}` SHALL lock the site to one computer, keeping only the SHA-256 of the proof and the token. It answers `{"locked":true}` for the same proof, or the first lock with no passkey; else 202 with a six-digit code and `approve_url`. A passkey session approves it by `POST /.dalan/passkey/approve`. A session (SITE-04) gets a locked site only with its token in `locks`; else 403 `console_locked`.

#### Scenario: Another computer takes the console name
- **GIVEN** `console` is locked to the owner's PC
- **WHEN** someone with the owner's key runs `dalan console setup --name console` on another computer
- **THEN** the lock answer is 202 with a code, the tunnel gets 403 `console_locked`, and `console` stays on the owner's PC

#### Scenario: A new computer, approved with the phone
- **GIVEN** the owner's old PC is gone and the phone has the passkey
- **WHEN** the owner runs setup on the new PC, opens the device page on the phone and types the code
- **THEN** the lock moves to the new PC and its tunnel goes online

#### Scenario: A wrong code
- **WHEN** a passkey session posts a code that is not live
- **THEN** the answer is 400 `code_not_found` and the lock does not change

#### Scenario: Details of the lock
- **GIVEN** a computer waits for approval
- **WHEN** it asks again with the same proof within `Sites:PasskeyQrMinutes`
- **THEN** it gets the same code; after approval the old lock of the site is gone, `site.console.lock` is in the audit log and the owner's inbox, and `GET /api/sites` shows `"locked":true`

### Requirement: SITE-63 The owner's devices on the site's own address
On a site in mode `passkey`, `GET /.dalan/passkey/devices` SHALL list, only for the owner's passkey session on that
site and with no-store, each passkey of the owner as `id`, `name`, `created_at`, `last_used_at` and `current` (this
session's), never a key or credential. `POST /.dalan/passkey/revoke` `{"id"}` (SITE-34) SHALL remove one other passkey
of the owner's and audit `site.passkey.revoke`; this session's own gets 409 `this_device`.

#### Scenario: The list
- **GIVEN** the owner has passkeys on the phone and the desktop
- **WHEN** the phone's browser asks `GET /.dalan/passkey/devices`
- **THEN** both are listed by name, the phone's with `"current":true`, and no key or credential is in the answer

#### Scenario: Not the owner's session
- **WHEN** a browser with no passkey session asks for the list or posts a revoke
- **THEN** the answer is 401 `passkey_required`

#### Scenario: Revoke
- **WHEN** the phone revokes the desktop's passkey
- **THEN** it is gone, the desktop's session ends, and the audit log has `site.passkey.revoke`
- **WHEN** the phone revokes its own passkey or one that is not the owner's
- **THEN** the answer is 409 `this_device` or 404 `passkey_not_found`, and nothing is removed

### Requirement: SITE-64 Where a bot's passkey check runs
For REL-72 the check SHALL run on the bot's linked site (REL-65) when it is the owner's and in mode passkey, else on the
owner's first site in mode passkey, only when the owner has a passkey. The start SHALL give
`https://<site>.<sites domain>/.dalan/passkey/bot#<token>` (256 random bits, kept hashed, live
`Sites:BotPasskeyCheckMinutes`, once). The session the check uses or makes SHALL stay, so one check opens both the
console and the bot.

#### Scenario: One check for the console and the bot
- **GIVEN** the owner logged in with a passkey on their console site
- **WHEN** the owner opens the bot's check link there
- **THEN** no new passkey prompt shows, and the page goes back to Dalan with a code

### Requirement: SITE-65 The one-time code back to Dalan
The page SHALL post its token to `/.dalan/passkey/bot`. With no passkey session (SITE-32) it SHALL answer 401 and the
page SHALL log in and come back; a settings check needs a session of at most `Sites:PasskeyFreshMinutes`. Then it SHALL
answer `{"url"}`: `Admin:SiteUrl`, a path with one leading "/" and `#passkey=<code>`: 256 random bits, kept hashed, live
`Sites:BotPasskeyCodeSeconds`, used once, only by the same owner for the same bot.

#### Scenario: The code is only for its owner and bot, once
- **GIVEN** a code made for bot A of owner X
- **WHEN** another user, or X for bot B, or X for A after its time or a second time, sends it
- **THEN** each is refused: 403 `passkey_required`, or 404 for a user to whom the private bot does not exist

#### Scenario: No open redirect
- **GIVEN** a check whose return path is "//evil.example"
- **WHEN** the page posts its token
- **THEN** it is refused, and no address outside Dalan is given

### Requirement: SITE-66 The proxy login is explained and answers APIs with JSON
"Visitors log in with Dalan first" (SITE-26) SHALL stay off until the owner turns it on, and its switch SHALL say that it puts every page and API of the host behind Dalan's login and that an app using Login with Dalan itself does not need it. When on, a request that does not ask for a page SHALL get 401 JSON `{"error":"login_required","login_url":…}`, never a redirect or HTML.

#### Scenario: An API call behind the proxy login
- **GIVEN** `shop` requires login
- **WHEN** a script calls `GET https://shop.dalans.ir/api/items` with `Accept: application/json` and no login cookie
- **THEN** it gets 401 with `Content-Type: application/json` and `"error":"login_required"`, and the site never sees it
- **AND** a POST with no `Accept` gets the same 401 JSON
- **AND** a browser that opens `/cart` is still sent to Dalan's login

### Requirement: SITE-67 A local MCP server works on a site
An MCP server with the Streamable HTTP transport on the home computer SHALL work for an MCP client at the site's public address, over WebSocket and over long polling, with and without an MCP session: `initialize`, `tools/list` and `tools/call`. A streamed tool answer SHALL reach the client while the tool still runs.

#### Scenario: Connect and list
- **GIVEN** an MCP server on the home computer behind the agent as `mysite`
- **WHEN** an MCP client connects to `https://mysite.<sites domain>/mcp` and asks for the tools
- **THEN** it gets the server's name and its tools

#### Scenario: Streamed tool answer
- **GIVEN** a tool that reports progress and then waits
- **WHEN** the client calls it
- **THEN** the client gets the progress while the tool still waits, and then the result

### Requirement: SITE-58 Try again on a page that may pass
The error pages `site_offline`, `site_timeout`, `bad_answer` and `too_many_requests` SHALL have one plain button "Try again" (Persian and English, as the page's text) after the sentence, which reloads the same address. It SHALL need no file from another host. No other error page has it.

#### Scenario: Offline page after a restart
- **GIVEN** a site whose computer restarted its agent a moment ago
- **WHEN** a visitor, even in an installed app with no browser reload, opens it and gets the `site_offline` page
- **THEN** the page has a "Try again" button that reloads it

#### Scenario: A page that will not change
- **WHEN** a visitor opens a name that is not a site
- **THEN** the `site_not_found` page has no "Try again" button

### Requirement: SITE-75 A passkey page is in one language
Each page under `/.dalan/passkey` (login, add a passkey, add a device, bot check) SHALL be in one language, `fa` or `en`: `lang`, `dir` and every text, with no text of the other one in the answer, also not hidden. The language SHALL be the first of: `lang` in the address, the cookie `__Secure-dalan_lang`, `Accept-Language` (English when it comes first, else Persian). Any other value SHALL be ignored. A `lang` in the address SHALL be kept in the cookie. In Persian, Latin names SHALL be isolated.

#### Scenario: One language
- **WHEN** any of the four pages is asked in English, and then in Persian
- **THEN** the English answer has no Persian letter, and the Persian one has none of the English texts

#### Scenario: The order
- **GIVEN** a browser that sends `Accept-Language: en`
- **WHEN** it opens `/.dalan/passkey?lang=fa`, then `/.dalan/passkey`, then `/.dalan/passkey?lang=en`
- **THEN** the pages are Persian, Persian (the kept choice) and English

#### Scenario: Another value
- **WHEN** `lang` or the cookie is `FA`, `de`, empty, or given twice
- **THEN** it is ignored, and no cookie is set

#### Scenario: The cookie
- **WHEN** a `GET` under `/.dalan/passkey` has `lang=fa`
- **THEN** the answer sets `__Secure-dalan_lang=fa`: host-only, `Path=/.dalan`, `Secure`, `HttpOnly`, `SameSite=Lax`, for `Sites:PasskeyDeviceDays`

#### Scenario: The site never gets the cookie
- **WHEN** a request to the site holds `__Secure-dalan_lang`
- **THEN** the agent gets the request without it

#### Scenario: Open the site in a language
- **WHEN** a browser opens `/.dalan/passkey/open?lang=fa`
- **THEN** the language is kept and the browser goes to `/`, with no passkey asked when it has a session

#### Scenario: The way back from Dalan's login
- **WHEN** `/.dalan/callback` (SITE-39) has `lang=fa`
- **THEN** the add page is Persian, unless this host already keeps a choice

#### Scenario: The link for another device
- **WHEN** `POST /.dalan/passkey/device` is asked with `{"lang":"fa"}`, or by a browser that keeps `fa`
- **THEN** the link is `/.dalan/passkey/register?lang=fa#<token>`; `links` holds the same one-time link and its QR for both languages; with no known language `url` has no `lang`

### Requirement: SITE-76 The language button of a passkey page
Each page of SITE-75 SHALL have a round button with a globe, a title and a label that names the other language. A press SHALL switch the page in place and keep the choice (SITE-75). It SHALL keep the one-time link's token, the typed name or code, the QR and its time, and any message shown, now in the other language. It SHALL make no new link and SHALL NOT ask for the passkey again. When the other language cannot be read, the page SHALL stay as it is and say so.

#### Scenario: On the add page
- **GIVEN** the add page opened with a token, and the name "My phone" typed
- **WHEN** the button is pressed, and then the passkey is made
- **THEN** the texts, `lang` and `dir` changed, the name stayed, the passkey window opened only for the owner's own press, and the token was sent

#### Scenario: On the device page
- **WHEN** the button is pressed
- **THEN** the QR and Copy link hold the same one-time link in the new language, and no second link was made

#### Scenario: On a phone
- **WHEN** the page is 390px or 320px wide, in either language and theme
- **THEN** nothing scrolls sideways, and at 390px each button's words are on one line

### Requirement: SITE-77 An agent is offered the release of its own door
The update notice of SITE-43 SHALL name the release of the v3 door (AGT-40) for an agent of version 3 or higher, and the release of the old door for any other.

#### Scenario: Two agents
- **GIVEN** the old door has 2.230.0 and the v3 door 3.1.0
- **WHEN** an agent 2.224.0 and an agent 3.0.0 connect
- **THEN** the first is offered 2.230.0 and the second 3.1.0

#### Scenario: The empty door
- **GIVEN** the old door has 2.230.0 and the v3 door is empty
- **WHEN** an agent 3.0.0 connects
- **THEN** it is offered nothing
