# Dalan — Architecture

Short and current. `docs/DESIGN.md` says what we build and why. This file says how the code is shaped. Rules live in `openspec/specs/`.

## 1. Big picture

- One PostgreSQL database, one process in version 1.
- The code is split into **services**. Each service has its own projects, its own database schema and its own `DbContext`. Services talk only through contracts and events.
- Later, any service can run as its own process by giving it its own host. The code of the service does not change.

```
            Caddy (TLS, routing by domain)
                     │
           ┌─────────┴──────────┐
           │     Dalan.Host     │  one process, wires everything
           └─────────┬──────────┘
   ┌──────────┬──────┴─────┬──────────────┬──────────┐
Identity    Relay      Notification     Admin       Sites
(identity)  (relay)    (notification)   (admin)     (sites)    ← PostgreSQL schema
              ▲                                       ▲
        Telegram adapter (plugin, no data)      Dalan agent (agent/, on the home computer)
```

## 2. Services

| Service | Owns | Talks by |
|---|---|---|
| **Identity** | users, phone numbers, password hashes, TOTP, refresh tokens, builder approval | **sync** calls (a token is needed now) |
| **Relay** (core) | bots, memberships, messages, the in-memory queue of each bot | sync in; **async** out to bots (queue + long polling) |
| **Notification** | push subscriptions, inbox | **async**, except the login SMS (`ISmsSender`) and the subscription calls (`IWebPush`), which are sync. It gets "send this to this receiver by this channel" and knows no business. Channels: Web Push and SMS, later Email |
| **Admin** | settings the admin changed, audit log, access log; the one admin door `/api/admin/...` | sync. Other services write the access log and audit log through `IAccessLog` and `IAuditLog`; Admin calls `IUserAdmin` (Identity) and `IBotAdmin` (Relay) for users and bots |
| **Sites** (Layer 2) | site names (`sites.sites`), the open agent sessions and waiting requests (in memory, `TunnelHub`) | sync in (`/api/tunnel`, `/api/sites`); site hosts go through `SiteProxy` before anything else. Uses `IUserDirectory` and `IAccessLog` only. `.Contracts`: `ISiteAdmin` (sites online, for the admin overview) |

Relay has two thin HTTP doors, both inside Relay:

- **Client API** (`dalanet.ir`): the door for **people** (PWA). Send a message or button press (POST), live messages (SSE), history sync, file upload. It never runs bot logic; the bot at home does.
- **MCP door** (`/api/mcp`, inside the Client API group): an MCP server for builders' AI agents, stateless, with the official C# SDK. Its tools and the builder REST calls both call `BuilderBots`, so they share one set of rules.
- **Bot API** (`api.dalanet.ir`): the door for **bots**. Token auth, `getUpdates` long polling, `sendMessage` and the rest.

**Sites and the agent** (rules `openspec/specs/sites`, `openspec/specs/agent`):

- A request whose host is `<name>.<Sites:Domain>` leaves the pipeline right after the ready gate (`UseSites`), with only the per-address limit: no Dalan page, path or security header ever answers it. The sites domain is another registered domain (SITE-13).
- The agent (`agent/Dalan.Agent`, C# Native AOT, no package, decision 60) logs in with an access key, opens a session for its sites (`POST /api/tunnel/sessions`), then reads visitor requests over a WebSocket, or by long polling when WebSocket fails (decision 61), and answers each one. Bodies travel as base64 in JSON; size and time are capped (`Sites:MaxBodyMb`, `Sites:RequestTimeoutSeconds`).
- Demo links (SITE-17 to SITE-20, AGT-11): the host `Sites:DemoHost` (empty: off) also leaves the pipeline at `UseSites`. `/<id>/rest` goes to the demo as `/rest` and sets the cookie `dalan_demo`; other paths with the cookie go unchanged. The demo is a tunnel site called `demo:<id>`; its row in `sites.demos` stays after the end. A request looks the row up, so the end (owner call or time) works at once. Settings: `Sites:DemoHours`, `DemoIdLength`, `MaxDemosPerBuilder`. `Sites:DemoHost` is not editable in the admin screen: it takes every request of its host.
- Own domains (m112, SITE-46 to SITE-52): `sites.domains` keeps each builder's host of a site with a TXT token. The owner adds a CNAME to `<name>.<Sites:Domain>` (on `@` for a main domain, with CNAME flattening; never an IP of Dalan, so the server can move, m155) and `TXT _dalan.<host>`; Check asks DNS (`IDomainLookup`, DnsClient, no cache) and, when both are right, makes it active. Active hosts live in memory (`CustomDomains`), so `UseSites` and `/api/sites/tls` ask no database per request; the Caddyfile does not change (its catch-all on-demand block already takes every host). `DomainRecheck` checks active hosts again every `Sites:CustomDomainRecheckHours`; a definite no stops the host and tells its owner, a DNS error changes nothing. The Dalan login on the proxy returns to the host the visitor opened, and Identity accepts an active own domain through `SiteLoginInfo.OtherUrls` (AUTH-55); a passkey site on an own domain answers 307 to its Dalan address (the relying party is the sites domain).
- A newer session takes a site from an older one; a session with no read for `Sites:SessionIdleSeconds` is offline. With more than one server, `TunnelHub` becomes shared like the bot queue.

**Telegram adapter** is a plugin, not a service: no data, no domain. The host mounts it at `/bot<token>/<method>`, at the root like Telegram (the `Telegram.Bot` library keeps only the host of its base address). It turns Telegram-shaped calls into calls of `IBotGateway` (in `Dalan.Relay.Contracts`) and back. Rules in `openspec/specs/telegram`; it follows Telegram Bot API 10.4 and serves only what the core can do.

## 3. Projects

```
src/
  Dalan.Host/                         the one process: Program.cs, settings, /health, /ready
  Identity/Dalan.Identity(.Contracts)
  Relay/Dalan.Relay(.Contracts)
  Notification/Dalan.Notification(.Contracts)
  Admin/Dalan.Admin(.Contracts)
  Sites/Dalan.Sites(.Contracts)
  Plugins/Dalan.Telegram
agent/Dalan.Agent                     the program on the home computer (Native AOT, stands alone: ARC-06)
agent/Dalan.Agent/Console             the console's code; the agent names it only in ConsoleEntry.cs (ARC-07)
agent/Dalan.Console                   the same console as a program of its own, `console`, with nothing of Dalan's (CON-470)
tests/                                one test project per area
client/                               PWA, plain TypeScript
deploy/                               deploy.sh, server setup, systemd units, Caddyfile, backup, drill (docs/SERVER.md)
```

Inside a service, code is grouped by **feature folder** (endpoint + logic + data access side by side). No Repository, Mediator or extra layers.

Dependency rules (enforced by architecture tests, see `openspec/specs/architecture`):

- A service references only other services' `.Contracts`.
- `.Contracts` hold only interfaces and data types.
- Relay never mentions Telegram.
- Only the host references implementations and plugins.

## 4. Communication

- **Sync**: call the other service's contract interface. In one process this is a normal method call.
- **Async**: events through an **outbox table** in PostgreSQL. The event is written in the same transaction as the data, so they never disagree. A worker reads with `SELECT … FOR UPDATE SKIP LOCKED`. Survives restarts and works the same when services become separate processes.
- Events: `MessageChanged` (→ SSE, and Web Push for a new bot message); planned: `UserSuspended` (Identity → all).
- The login SMS is **not** an event: Identity calls `ISmsSender` (in `Dalan.Notification.Contracts`) and waits. A code lives 2 minutes, so a late retry is useless and the person must know at once when the SMS failed.
- Built so far: `relay.outbox` with `MessageCreated`. One worker in Relay takes the oldest rows, passes them to `IMessageNotifier`, and deletes them, all in one transaction (at least once). The writer wakes the worker in memory after its commit; a poll is the safety net.
- Relay learns a user's name from Identity through `IUserDirectory`. That profile has no phone number. `IUserDirectory.GetAccessAsync` says whether a user is admin, builder or suspended; it is asked on every admin and builder call, so a change works at once.
- Only Admin uses `IUserAdmin`, the one contract with phone numbers (AUTH-02).
- Account merge (m17): Identity writes `identity.merges` in the merge transaction (its outbox), then calls every `IUserMergeListener` (Identity.Contracts); `MergeFollowUp` tries again until all are done. Relay moves and joins the chats, sets `relay.moved_chats`, queues a `chat_moved` update and moves push subscriptions (`IWebPush.MoveAsync`). Which account is kept comes from every `IUserHoldings` (Relay, Sites).
- Push: `MessageChanged` has a `new` flag. For each new bot message the outbox worker calls `IWebPush.Send` (Notification.Contracts), which only puts the push in an in-memory queue; a few workers in Notification send it. A push lost in a restart is not sent again; the message arrives by sync.
- Inbox (m38): `IInbox.AddAsync` (Notification.Contracts) stores a notice in `notification.inbox` and returns; the push goes through the same queue, and its worker reports how many devices took it. None (no device, push off, queue full, every device failed or timed out) means one SMS to the user's phone (`IUserPhones`, only Notification uses it), at most `Notification:InboxSmsPerDay` in 24 hours, recorded in the access log. Sites calls it for every admin (`IUserDirectory.AdminIdsAsync`) when a site name is made (SITE-25), once for a builder and a name (`sites.site_notices`). The bell reads `/api/inbox?unread=true` on each screen change and marks only what it showed read (`ids`, NTF-14); the inbox page `/dashboard/inbox` (m65) lists all, marks read or unread, deletes one (`DELETE /api/inbox/{id}`) or clears up to the newest shown (`DELETE /api/inbox?up_to=`).

## 5. Data

- One PostgreSQL database, one schema per service, no foreign key or join across schemas. Each schema can later move to its own database.
- EF Core 10 with the official PostgreSQL provider `Npgsql.EntityFrameworkCore.PostgreSQL` 10.x (version 11 of the provider was only a release candidate on 2026-11-16; upgrade when stable). Message content in `jsonb`. Table and column names are snake_case.
- Each service has its own EF Core migrations and its own history table in its schema. The server applies them at start (`/ready` is 503 until then), so the Iran server needs no tool.
- New migration: `dotnet ef migrations add <Name> --project src/Relay/Dalan.Relay --startup-project src/Dalan.Host --context RelayDb --output-dir Data/Migrations` (the same for Identity with `IdentityDb` and Admin with `AdminDb`).

## 6. Bot queue and delivery

- One in-memory queue per bot behind `IUpdateQueue`: a small sorted list with a lock (not a `Channel`, because an update must stay until it is confirmed and can be removed from the middle). Rules in `openspec/specs/bot-queue`.
- Every user message is saved in the database first. Its row id is the update id, so a bot's offset stays valid after a restart. On start, the server reloads undelivered, unexpired messages into the queues, so a deploy or restart loses nothing.
- A message counts as **delivered** only after the bot confirms it with the next `getUpdates` offset, like Telegram. Delivery is at least once. An offset confirms only updates the bot was really given.
- The first time an update is handed to the bot, its message becomes **received** (two ticks, m97). A received message never becomes "not delivered"; on a restart a received, unconfirmed one is offered again.
- An update is offered to the bot until its expiry. After that a message the bot never got is "not delivered"; a late confirm of an update the bot already got still counts.
- "Not delivered" and "received" take the next version of the chat and an event, so the user sees the mark live and after a sync. "Delivered" (the confirm) is a quiet update (`DeliveryMarks`).
- A chat action ("typing", REL-62) is not stored: it goes straight to the user's open streams as an `action` event, and the client shows it for `Relay:ChatActionSeconds`.
- Bot status: every get-updates call, through any door, passes `BotPresence` (in memory: calls running, last call). `relay.bots.last_seen_at` is written at most once per `Relay:BotOnlineSeconds`. A long wait since the last call, or between the last two, is "slow" (`Relay:BotSlowSeconds`). With more than one server it becomes shared, like the queue.
- Core Bot API, token in `Authorization: Bearer`: `GET /v1/updates`; `POST /v1/messages` (text, keyboards, a file); `PATCH` and `DELETE /v1/messages/{user}/{id}`; `PUT` and `DELETE /v1/chats/{user}/pin`; `POST /v1/chats/{user}/action`; `POST /v1/callbacks/{id}/answer`; `PUT` and `GET /v1/commands`; `GET /v1/files/{id}`.
- A button press is an update like a message, but it is not stored: a press waiting during a restart is lost, and the user presses again.
- Files live on the local disk in `Relay:FileFolder` (production: `/var/lib/dalan/files`), with a row in `relay.files`, and are deleted after `Relay:FileRetentionDays`. To grow past one server, this folder moves to shared storage.
- Every bot door (core and Telegram) is a thin HTTP layer over `IBotGateway`: token check, limit per bot, long poll, send. So both doors share one queue and one set of rules.
- The bot token is part of the Telegram path, so no request path may be written to the log (`TG-10`).
- Rate limits: per client address in the host, in front of every service; per bot and per user in Relay.

## 7. Identity and sessions

- JWT access token + refresh token. The only server state is one row per logged-in device (`identity.sessions`).
- The access token is kept in the cookie `__Host-dalan_session`: `HttpOnly`, `Secure`, `SameSite=Strict` (only a storage place; JavaScript cannot read it). Signed with ES256; the key is the secret setting `Identity:SigningKey`.
- Identity registers the standard JWT bearer handler. Other services only ask ASP.NET Core who the user is (`sub` claim) and need no Identity code.
- Development login (`Identity:DevLogin`) works only in the Development environment; with the setting on anywhere else the server refuses to start.
- Refresh token: random, in the cookie `__Host-dalan_refresh`, stored as SHA-256, replaced on every use (`POST /api/auth/refresh`). The row keeps the hash of the current token and of the one before it. An older token that comes back after a short grace time deletes the row (that device is logged out); inside the grace it only gets 401, because two tabs can refresh at the same moment.
- Ways to log in: GitHub, Google or email code (level 1), SMS code (level 2), password, development login. All end in the same place: one session row and two cookies. The access token says how the session started (`amr`).
- SMS login: `POST /api/auth/challenge` → the browser solves a small proof of work → `POST /api/auth/sms` → `POST /api/auth/sms/verify`. The challenge needs no server state (a MAC ties it to the phone and an expiry). The rows of `identity.sms_codes` of the last 24 hours are the counters of the SMS limits (per number, per address, whole server), so they survive a restart.
- Email login: the same steps with `email` (`/api/auth/challenge`, `/api/auth/email`, `/api/auth/email/verify`). `identity.email_codes` counts apart from `identity.sms_codes`; both are `LoginCode` rows handled by one generic `LoginCodes<T>`. A user has a phone, an email, or both; **level 2 = has a phone**. `POST /api/account/phone` adds a phone with an SMS code. Email senders live in Notification behind `IEmailSender`; setting `Notification:EmailProvider` (`smtp`, `log`, or empty).
- GitHub login: `GET /api/auth/github` sets a state cookie (`__Host-dalan_github`, `SameSite=Lax`) and sends the browser to GitHub; `GET /api/auth/github/callback` checks the state, calls GitHub with `HttpClient` (no package; a call with no answer is sent again, `Identity:GitHub:Tries`), finds the user by `github_id`, else by the primary verified email, else makes one, writes the access log row and sends the browser to `/`. Errors go to `/?login_error=<code>`. On when `Identity:GitHub:ClientId` and `ClientSecret` are set; the callback URL is a setting (`Identity:GitHub:CallbackUrl`).
- Passwords: Argon2id in PHC text form; only a few hashes run at once. Password tries are limited per login name and per client address, in memory.
- Keys for the MACs (proof of work, SMS codes) are derived from `Identity:SigningKey`, so there is no second secret.
- SMS providers live in Notification behind `ISmsSender`; setting `Notification:SmsProvider` (`smsir`, `log` for Development or `Notification:LogSmsPhones` only, or empty).
- Security events (login, failed login, SMS sent or refused, refresh reuse, password change) are log lines until the audit table comes with Admin.
- **Admins** are the users whose phone is in `Identity:AdminPhones` (file or environment only, never the panel).
- **Builders**: `identity.users.builder` is `none`, `requested` or `approved`; the admin approves. Only a user with a phone may ask (`phone_required`).
- **Access keys** (for terminals and AI agents): `identity.access_keys`, one row per key with its SHA-256. The `AccessKey` scheme reads `Authorization: Bearer dalan_...`. Only the policy `SessionOrKey` (name in `Dalan.Identity.Contracts`) accepts it: the builder calls and the MCP door. Every other call takes only the session cookie; the session handler never reads the `Authorization` header. Keys are made and deleted only with a session.
- **Blocking is by user id.** A suspend deletes the user's sessions and puts the id in an in-memory deny list (`SuspendedUsers`, loaded at start) that the JWT handler checks, so an unexpired token stops at once; Admin then asks Relay to end the user's live streams. With more than one server this becomes a `UserSuspended` event.
- Access token lifetime is an admin setting.
- **Login with Dalan** (AUTH-40 to AUTH-43): Dalan is an OpenID Connect provider for its own sites. Client id = site name (owner asked of Sites through `ISiteDirectory` at each use), secret kept as SHA-256; code flow with PKCE S256 only; opaque, rotated refresh tokens (m316, AUTH-62), revocation (AUTH-63) and RP-Initiated Logout (AUTH-64). The root key is `Identity:OAuthSigningKey`, else a key the server makes once in `$STATE_DIRECTORY/oauth-signing-key`; it signs session tokens and the first ID tokens. `sub` is pairwise: HMAC of site and user id, with a key derived from the root key, so the root key must never change. ID token keys rotate (AUTH-65, `identity.oauth_keys`, sealed with a key derived from the root); the root key does not. Consent per user and site; the phone is never given.
- **Proxy login** (SITE-26): the site proxy is Dalan's own client of a site. It sends the visitor through `/oauth/authorize` and swaps the code that comes back to `/.dalan/callback` inside the process (`IProxyLogin`, no secret). The login is a host-only `__Host-dalan_login` cookie (Data Protection, the site name inside); the site gets `X-Dalan-User` and `X-Dalan-Name` (a passkey visit also `X-Dalan-Auth-Time`, SITE-37), and a visitor's own headers of these names are always dropped.
- **Passkey login** (SITE-29 to SITE-36): a site in mode `passkey` is only for its owner. The gate in the proxy runs before anything reaches the tunnel; the passkey page and calls are under `/.dalan/passkey` on the site's own host. WebAuthn by Fido2NetLib: relying party = the sites domain (one passkey for all the owner's sites; Dalan's own domain cannot be the relying party of `*.dalans.ir`), origin = exactly the site's address, user verification and a discoverable key required, no attestation. Tables `sites.passkeys`, `sites.passkey_users` (a random user handle per owner, kept across a revoke) and `sites.passkey_links` (one-time links, SHA-256 of the token). The session cookie `__Host-dalan_passkey` holds the site, the owner, the passkey and the check time (Data Protection); the ids of the passkeys that exist are in memory, so a revoke ends sessions at once. Every site shares the sites domain, so `SameSite` does not stop a sibling site: the gate refuses an unsafe call or an upgrade from another `Origin`. Passkey calls are limited per address in memory (`Sites:PasskeyCallsPerMinute`); every try is in the audit log, a login in the access log. The passkey page asks for the passkey at once in every browser (SITE-55); the cookie `__Host-dalan_passkey_device` (SITE-54, `Sites:PasskeyDeviceDays`) only decides what a failed try shows: with no mark the browser goes on to Dalan's login, so no visitor sees an "Add this device" door. On the add page, a password manager that already has the owner's passkey (`InvalidStateError`) logs in instead (SITE-56). The script is `Passkeys/passkey.js`, which the browser tests run with a virtual authenticator. "Add this device" (SITE-39) reuses the proxy login: `/.dalan/passkey/add` starts it with the purpose "passkey" in the state cookie; `/oauth/authorize` takes the proxy's return of a passkey site only for its owner, with no consent and a Dalan session newer than `Sites:PasskeyAddLoginMinutes`; the callback makes a one-time link and sets no login cookie. Each new passkey goes to the owner's inbox (SITE-40). Once the owner has a passkey or a console lock, that door and the bot's link are closed (SITE-60): a new device comes from the device page `/.dalan/passkey/device` of a browser with the passkey (a QR of a link that lives `Sites:PasskeyQrMinutes`, SITE-61) or from the console's computer with its proof. **Console lock** (SITE-62, AGT-35): `dalan console setup` gets a random proof that only root reads (`/etc/dalan/console/<site>.key`, through sudo) and a tunnel token in the user's config; `sites.console_locks` keeps their SHA-256. The proof makes passkey links (AGT-36); the token is the only way the locked site goes online. A new computer gets a six-digit code (`sites.console_lock_asks`) that a passkey session approves on the device page.

## 7a. Settings the admin changes

- `admin.settings` holds only the values the admin changed. The host adds them as the last configuration source (`AddAdminSettings`), loaded before traffic; Admin starts first.
- A change reloads that source; every service reads settings through `IOptionsMonitor`, so it applies at once. A few settings are read only at start and are marked "after restart".
- Not in the panel: secrets, `Identity:DevLogin`, `Identity:AdminPhones`, `Dalan:TrustedProxies`, `Notification:SmsProvider`, `Notification:SmsIr:BaseUrl`, `Relay:FileFolder` and the other `Dalan` keys. Change those in `/etc/dalan/dalan.env`.
- With more than one server, each one must reload on a shared signal.

## 8. Scale

- Design and load-test target for version 1: **100 bots, 100,000 users, about 10,000 online at once, about 500 messages per second**, on one 2-core server.
- First-year real load is far lower (about 10 users, 1,000 to 10,000 requests a day).
- To grow past one process: give a service its own host, and swap the in-memory bot queue and the SSE notifier for shared ones (PostgreSQL `LISTEN/NOTIFY`, or Redis if ever needed). The outbox already works across processes.
- A load balancer in front (for example Envoy) must be listed in `Dalan:TrustedProxies`, or every client gets its address: section 11.
- Container-ready from day one: settings from environment, logs on stdout, `/health` and `/ready`, graceful shutdown, a `Dockerfile`. Production in Iran still runs one binary under systemd (Docker Hub refuses Iranian IP addresses).

## 9. Live messages and the client

- Client API paths are under `/api`: Identity owns `/api/me`, `/api/logout`, `/api/auth/...` (no session needed), `/api/account/...` and the development login; Relay owns `/api/bots...`, `/api/events`, `/api/settings`, `/api/push...` (the door; the subscriptions live in Notification) and `/api/builder/...`; Admin owns `/api/admin/...`. Rules in `openspec/specs/relay` and `openspec/specs/live-updates`.
- `GET /api/events` is one SSE stream per user for all of that user's chats, behind `IMessageNotifier` (the second seam; in memory now). A stream ends at session expiry, at server stop, when it is too slow, or when the user opens too many; the client then reconnects.
- The client never trusts the stream alone: every time it opens, the client asks for the changes after the highest `version` it has. Every new message and every edit, delete or pin takes the next version of its chat, so a sync sees changes too.
- **A user deletes a message or clears a chat** (m403, REL-74 to REL-76, Q-10): `DELETE /api/bots/{id}/messages/{message}` leaves the same empty stub as the bot's delete; `DELETE /api/bots/{id}/messages?up_to=N` removes the rows and leaves one stub with `cleared`, so it is one event and one version. The transaction holds the chat's row, and also blanks the quotes and expires the files this user sent, but not one that another message still carries. After the commit the queue forgets the messages; a send or a press checks its message again after it is queued, so one of the two always finds a delete at the same moment. Every history answer has `oldest`, and a client drops all below it. What the bot's own program saved is outside Dalan.
- The PWA (`client/`) is plain TypeScript compiled to ES modules, no bundler. `client/dist` is embedded in `Dalan.Host`, so the release is still one file. Only `/` and `/@<bot>` return the page.
- Every response carries a Content-Security-Policy that allows only our own origin.

### On-device speech (CLI-215 to CLI-220)

`client/src/speech.ts` exports `Speech`. Construct it with `app.speech` when enabled, await `load(progress)` once, then call `start("fa" | "en", receive, failed)` per session. Await `session.push(pcm)` for each owned 16 kHz mono Float32Array (its buffer transfers). Append commit words, replace the open span with each partial’s open and tail, and keep listening across eou. Await `finish()` to flush or call `cancel()` to discard. Reuse the loaded instance until `close()`. Microphone capture uses 40 ms pieces. Audio stays in the browser.

`client/src/speech-file.ts` reads a file for the same `Speech`: `audioPackets(source, limits, signal, moved)` yields 16 kHz mono pieces of 40 ms, one at a time, so awaiting each `push` holds the decoder back. [Mediabunny](https://mediabunny.dev) (MPL-2.0, `/speech/mediabunny.js`, loaded on the first press) reads the container and WebCodecs decodes. A codec that the browser has only in Web Audio is decoded whole, so it needs more memory. No other engine and no server job. `pageSpeech()` gives the one instance of the page (CLI-222); `dictation.ts` runs one job at a time, and a chat change or a hidden page ends the job, not the engine. Logout or `Relay:SpeechIdleSeconds` without use ends the worker. `Relay:SpeechFileMb` and `Relay:SpeechFileSeconds` bound a file. A caption still ends at `Relay:MaxCaptionLength`.

Release builds cache and verify the [TinyASR source revision](https://github.com/dkaraush/tinyasr/tree/8bdecc4d2bdd3eb53f3c7961372f8b102ea86dd0) files with `node scripts/speech-pack.mjs` after the client build. Run that step for local dictation too. The host serves the pack and [licence notices](/client/public/speech/NOTICE.txt) under `/speech/`. TinyASR and its language model use GPL-3.0-or-later with an app store exception. Silero VAD uses MIT. Preserve the upstream source link, corresponding source availability and notices when redistributing. Only the dedicated worker may compile WASM. It verifies the local IndexedDB copy on each load.

## 10. Decisions log

| # | Date | Decision |
|---|---|---|
| 1 | 2026-11-16 | Scale target: 100 bots, 100k users, ~10k online, ~500 msg/s |
| 2 | 2026-11-16 | EF Core + official PostgreSQL provider |
| 3 | 2026-11-16 | Queue in memory, reloaded from the database on start |
| 4 | 2026-11-16 | Separate service code, one process in version 1 |
| 5 | 2026-11-16 | Delivered to bot only after offset confirm (at least once) |
| 6 | 2026-11-16 | JWT + refresh token; blocking by user id |
| 7 | 2026-11-16 | Async events through a PostgreSQL outbox |
| 8 | 2026-11-16 | Every spec rule has an ID; test first; CI checks coverage |
| 9 | 2026-11-16 | Specs with OpenSpec 2.0 |
| 10 | 2026-11-16 | Bot queue is a sorted list behind `IUpdateQueue`, not a `Channel` |
| 11 | 2026-11-16 | Update id = id of the stored message row; an offset never confirms an update the bot did not get |
| 12 | 2026-11-16 | Bot token secret is stored as SHA-256 (long random secret, checked on every call) |
| 13 | 2026-11-16 | Migrations run at start in the background; `/ready` and all traffic wait for them |
| 14 | 2026-11-16 | Section 18 starting values are used as defaults without asking; the admin panel changes them later |
| 15 | 2026-11-16 | Session checked by the standard JWT bearer handler, token in a `__Host-` cookie; development login needs the setting and the Development environment |
| 16 | 2026-11-16 | Per-address rate limit lives in the host and covers every endpoint |
| 17 | 2026-11-16 | One SSE stream per user; over the stream limit the newest wins |
| 18 | 2026-11-16 | Client is embedded in the host binary; no bundler, no framework |
| 19 | 2026-11-16 | Reply keyboard lives in the message content; the client takes it from the newest bot message that has one |
| 20 | 2026-11-17 | Login SMS is a sync call through `ISmsSender`, not an outbox event |
| 21 | 2026-11-17 | One session row per device with the current and the previous refresh token hash; reuse after a grace time ends that session |
| 22 | 2026-11-17 | Proof of work is stateless (MAC over phone and expiry); SMS limits are counts over `identity.sms_codes` |
| 23 | 2026-11-17 | Argon2id through the package `Konscious.Security.Cryptography.Argon2`; hash stored as PHC text |
| 24 | 2026-11-17 | First SMS provider is Kavenegar; TOTP is left out of milestone 4 and comes as its own change |
| 25 | 2026-11-17 | Client address from `X-Forwarded-For` only behind the proxies in `Dalan:TrustedProxies`; no PROXY protocol |
| 26 | 2026-11-17 | Access log in Admin: address, port and time per user and bot, one row per address per interval, kept 180 days |
| 27 | 2026-11-17 | Every bot door calls one contract, `IBotGateway`; the Telegram adapter is a plugin on top of it |
| 28 | 2026-11-17 | Telegram calls at the root (`/bot<token>/<method>`), not under `/tg`; snapshot Telegram Bot API 10.4 |
| 29 | 2026-11-17 | Adapter serves only what the core has; formatting (`parse_mode`) is ignored until the core stores entities |
| 30 | 2026-11-17 | Sync by a per-chat `version`, not the sequence number, so edits, deletes and pins reach a syncing client; a delete keeps a stub |
| 31 | 2026-11-17 | One pinned message per chat (Telegram allows several) |
| 32 | 2026-11-17 | Button presses are not stored; their answers go straight to the live stream, not through the outbox |
| 33 | 2026-11-17 | Files on the local disk with expiry; a user upload is the raw body with an `X-File-Name` header (SEC-05 holds) |
| 34 | 2026-11-17 | Downloaded files never run as a page: `CSP: sandbox`, `nosniff`, `attachment` unless a safe image, audio or video |
| 35 | 2026-11-17 | Every new bot message is pushed; the service worker hides it when the chat is in front (a locked phone keeps its connection open) |
| 36 | 2026-11-17 | Push door in Relay's Client API, subscriptions and sender in Notification behind `IWebPush`; pushes wait in memory |
| 37 | 2026-11-17 | Push only to hosts in `Notification:Push:AllowedHosts` (no request to an address a user chose) |
| 38 | 2026-11-17 | Web Push through `Lib.Net.Http.WebPush` (built-in .NET crypto), not our own RFC 8291 code |
| 39 | 2026-11-17 | Unread = bot messages after `memberships.last_read_seq`; the read position only moves forward |
| 40 | 2026-11-17 | Bot status in memory, asked by the client every few seconds; no live status event (it would go to every user of a bot) |
| 41 | 2026-11-17 | "Not delivered" makes a new version and an event; "delivered" stays quiet |
| 42 | 2026-11-17 | Admin settings are a configuration source read from `admin.settings`, added last, so `IOptionsMonitor` sees changes with no service code |
| 43 | 2026-11-17 | Editable settings are computed from the configuration minus a fixed list of secrets and start-only safety settings |
| 44 | 2026-11-17 | One admin door in the Admin service; Identity and Relay keep their data behind `IUserAdmin` and `IBotAdmin` |
| 45 | 2026-11-17 | Admins by phone number in `Identity:AdminPhones`; no role in the session token, access asked on each call |
| 46 | 2026-11-17 | Builder needs only admin approval for now (no email) |
| 47 | 2026-11-17 | Suspended users and bots are kept in memory sets loaded at start, so the hot paths need no extra query |
| 48 | 2026-11-17 | Public pages (landing, privacy, FAQ, showcase) live in the PWA; the host serves the same page at their addresses |
| 49 | 2026-11-17 | The numbers the public pages print come from `GET /api/public/settings` in Admin, never from the text |
| 50 | 2026-11-17 | Showcase entries in `relay.showcase`; every builder change goes back to review; icons (PNG, JPEG, WebP, no SVG) kept in the row |
| 51 | 2026-11-17 | Anonymous public endpoints write no access log row (they know no caller); the per-address limit holds |
| 52 | 2026-11-17 | History kept per chat by a sweeper (`Relay:HistoryMessages`, `Relay:HistoryDays`); sequence numbers keep counting |
| 53 | 2026-11-17 | Terminals and AI agents use an access key (`dalan_...`, SHA-256 stored, expires), a second auth scheme in Identity that only the builder doors accept |
| 54 | 2026-11-17 | MCP door `/api/mcp` with the official C# SDK (`ModelContextProtocol.AspNetCore`), stateless; tools call the same `BuilderBots` class as REST |
| 55 | 2026-11-17 | CLI is one Node file with no packages, served by Dalan at `/dalan.mjs`; `/llms.txt` served by Admin with the addresses from settings |
| 56 | 2026-11-18 | Two levels: email code login (level 1, use bots) and a verified phone (level 2, may become a builder). SMTP through `System.Net.Mail` (no package); replaces decision 46 |
| 57 | 2026-11-18 | Login emails from our own server: Postfix (send only, loopback only) plus OpenDKIM, set up by `setup.sh`; no outside mail service |
| 58 | 2026-11-18 | "Log in with GitHub" (OAuth web flow, no package) on a one-card login screen like ngrok; a verified GitHub email is needed and the same email is the same user. No Google for now |
| 59 | 2026-11-19 | Faster CI and deploy: one build job keeps the release and the built tests as run files; each test project runs on its own machine in parallel; the deploy reuses that release and sends only the changes with rsync |
| 60 | 2026-11-20 | The Layer 2 site Agent is written in C# with Native AOT: one file per OS, no .NET install, the same language as the server (owner chose it over Go and Rust) |
| 61 | 2026-11-20 | The site Agent talks to the server over WebSocket first and falls back to long polling by itself when WebSocket does not work (like SignalR). User sites live on their own registered domain, not under `dalanet.ir` (filtering of one site must not block Dalan; cookies; phishing) |
| 62 | 2026-11-20 | Sites is its own service and schema. A site is a name the first builder claims; the agent opens one session for many sites (each its own local port); the newest session of a site wins |
| 63 | 2026-11-20 | The agent logs in with an access key (builders only, like bots); a browser code login comes later. It shares no code with the server; end-to-end tests run it against the test server |
| 64 | 2026-11-20 | Dalan serves the agent files and the one-line install scripts itself (users in Iran may have no GitHub). Caddy gets a certificate for each site name on its first visit, after Dalan says the name is real; no wildcard certificate yet (needs a DNS challenge) |
| 65 | 2026-11-21 | GitHub Actions minutes ran out: the gate is `scripts/ci.sh` on the owner's computer (the same steps as `ci.yml`, which now runs only by hand); the server builds main itself every minute (`git ls-remote` of main only); the Windows agent comes from a CI run by hand |
| 66 | 2026-11-21 | The repository is public (the owner cannot pay GitHub; public repositories run Actions free). A CI run by hand builds the Windows and macOS agents (`macos-26`, `macos-26-intel`) with Native AOT, each on its own system |
| 67 | 2026-11-22 | A demo link is a path on one shared host (`dalans.ir/<id>/`) with a cookie for the app's own links, not a new subdomain: no new name to claim and no new certificate per demo. The price is one shared origin, so demos are for tests only |
| 68 | 2026-11-24 | The SMS provider is SMS.ir, not Kavenegar (its licence steps were too hard); Kavenegar code removed. Plain `HttpClient`, not the `IPE.SmsIR` package. Sent = HTTP 200 and `status` 1 |
| 69 | 2026-11-24 | Site answers stream: the agent sends parts as the app writes them, with a window of parts and an ack per part over WebSocket (a POST that returns after the write over long polling), and the server tells the agent to stop when the visitor leaves. Needed for Server-Sent Events (PocketBase realtime, OAuth). WebSocket from visitors is still left out |
| 70 | 2026-11-25 | Account merge: only after the proof, only when one side has no products (bots, sites, keys), which never move; chats join in time order with ids after the largest old one; bots get `chat_moved` (Telegram door: `migrate_to_chat_id`) |
| 71 | 2026-11-27 | An HTML file of a chat opens from `view.<Sites:Domain>` (or `Relay:FileViewHost`), a registered domain other than Dalan's, like GitHub's `githubusercontent.com`: its script runs, but it cannot set Dalan's cookies or touch its page. A sandboxed frame plus `CSP: sandbox` (no same origin), `connect-src 'none'`. The link is a Data Protection token (user, bot, file, end time) good for 10 minutes; no table, no cookie. The host routes the view host before the sites |
| 72 | 2026-11-27 | Every signed-in page but a bot's chat is in one dashboard at `dalanet.ir/dashboard/...`, a path, not a subdomain (owner, 2026-11-25): the session cookies stay host-only and `SameSite=Strict`, and the PWA, push and local settings stay one origin. The old addresses move there in the page. Admin pages are hidden for others, but the server is the gate (SEC-14); an admin needs TOTP on every login way (SEC-15) |
| 73 | 2026-11-27 | One wildcard certificate for the sites (OPS-18), so a site made in an internet shutdown still has HTTPS: Let's Encrypt with a DNS challenge at ArvanCloud by lego (one file, downloaded by install.sh with its checksum, like Caddy), daily `dalan-cert.timer`, renewed at 30 days left. Caddy cannot reload (`admin off`), so lego's deploy hook copies the certificate (key `root:dalan-cert 640`, Caddy in that group) and restarts Caddy only when it is new. The Caddyfile imports `wildcard*.caddy`, which the hook writes: a glob with no match is no error, so Caddy starts before the first certificate. The ArvanCloud key is root-only, never in `dalan.env` |
| 74 | 2026-11-28 | "Login with Dalan" is standard OpenID Connect (code + PKCE, ES256, discovery, JWKS, pairwise `sub`), so every library works; no refresh tokens (a site keeps its own session). A login on the proxy (like ngrok's) is built on it: the proxy is Dalan's own client of the site and gives the app the user in headers. A server that `setup.sh` has not seen makes its signing key itself in its state folder, because the deploy cannot write `/etc/dalan/dalan.env` |
| 75 | 2026-11-28 | "Don't ask for the code on this device" (AUTH-44): a random token in its own HttpOnly cookie `__Host-dalan_trusted`, only its hash in `identity.trusted_devices`, bound to one user, `Identity:TrustedDeviceDays` (30). `SameSite=Lax`, not Strict, so it also comes back from GitHub; alone it makes no session. It also skips the code for an admin (SEC-15); 0 days turns it off for all |
| 76 | 2026-11-28 | "Log in with Google" (AUTH-54) works like GitHub: OAuth web flow with `HttpClient`, no package, off until `Identity:Google:ClientId` and `ClientSecret` are set. The verified Google email is the same user; `identity.users.google_sub` keeps the Google id. Google can be cut off from Iran, so email and SMS stay |
| 77 | 2026-11-29 | Caddy reloads, never restarts, for a new wildcard certificate (OPS-18, m66; replaces the restart in 73): its admin API is on only a Unix socket in `/run/caddy` (mode 700, `RuntimeDirectory`), no TCP port, and `caddy.service` `ExecReload` runs `caddy reload --force` there (`--force`: a renewal changes only the files). A restart refused every connection for a few seconds. A deploy never touches Caddy |
| 78 | 2026-11-29 | A deploy restarts the one Dalan process behind a proxy that waits (OPS-22, m73), not two processes side by side (blue-green): the bot queue, the live-update notifier, `TunnelHub` and `BotPresence` are in memory (decisions 3 and 4), so a message taken by one process would be missing from the other's queue. Caddy checks `/ready` every second on the upstream address and holds requests up to `DALAN_UPSTREAM_WAIT` (60s), so a visitor gets a slow answer, not 502 or `not_ready`. The server's own build has a memory cap and is killed before Dalan (OPS-23): on 2026-11-29 a build froze the whole 4 GB server, SSH too |
| 79 | 2026-11-29 | The server moves from webdade to an ArvanCloud cloud server after a hardware fault at the host (m74); DNS was already at Arvan. Every server with no swap gets `SWAP_MB` swap (OPS-09), not only a small one: the build still may not use it (OPS-23), but Dalan and PostgreSQL get room in a peak. Backups on the same server are lost with it: keep a downloaded copy elsewhere |
| 80 | 2026-11-29 | Owner-only sites use passkeys (m78, SITE-29 to SITE-36): the relying party is the sites domain, not Dalan's domain (WebAuthn allows only a suffix of the page's own host), and the passkey page lives on each site's host under `/.dalan/passkey`, so the session cookie stays host-only. No open registration: a one-time link from the CLI or from the owner's own bot (`sendPasskeyLink`), which sends it into the owner's chat so the bot never sees it. Fido2NetLib, not a hand-written verifier |
| 81 | 2026-11-30 | An app behind Dalan can trust what reaches it (m80, SITE-37, SITE-38, AGT-20 to AGT-23): a passkey visit carries the owner's id, name and check time; the host takes `X-Forwarded-Proto` from trusted proxies only; the proof that a request came through the owner's own agent is a header the agent adds from a local file, never one the server adds (one secret fewer to leak). The agent's WebSocket gets a connect timeout and a keep-alive timeout, and a proxy setting |
| 82 | 2026-11-30 | A passkey is added on the device itself (m82, SITE-39 to SITE-41, CLI-142): "Add this device" proves the owner with the Dalan login (fresh, owner only), as on GitHub, where a passkey comes after the password. The terminal link stays for bots and terminals. A passkey made in Chrome on Linux lives in Google Password Manager, not iCloud, so each device makes its own; a notice for each new passkey makes an unwanted one seen. |
| 83 | 2026-12-01 | Ticks and "typing" like Telegram (m97, REL-62, REL-63): two ticks at the first hand-out to the bot, not at the confirm, so a slow bot still shows them at once; this "received" mark takes a version and an event (decision 41 now covers it). A chat action is not stored, only an event. |
| 84 | 2026-12-01 | Ready for a private repository (m99, DEL-10): GitHub minutes then cost money (Free: $12 a month, Mac 10 times Linux), so a CI run is Linux only, a docs-only branch runs only the checks, and Mac, Windows and ARM agents are built only in a release. Environment secrets are ignored in a private repository on GitHub Free, so every secret lives at the repository level. The server keeps its read-only deploy key over SSH port 443, which reads a private repository; user installs already come only from the Dalan server (DEL-09) |
| 85 | 2026-12-02 | A bot can be private (m101, REL-64), the first step of the Dalan console (m100): only its builder finds it, writes to it and sees its QR code; to anyone else it does not exist (404, never 403, so a name cannot be probed). Making it private stops the others' chats like REL-58 and takes it out of the showcase. Its app manifest and icon stay public so the builder can install it. |
| 86 | 2026-12-02 | A bot can be linked to a site of its builder (m102, REL-65), so the Dalan console (m100) opens from the bot's chat. Relay keeps only the name and asks Sites through `ISiteDirectory` at each read, so a deleted name taken again by another user is never shown as the link. |
| 87 | 2026-12-02 | `dalan start` (the service) is a launcher (m107, AGT-25): it runs `versions/<version>/dalan run` from local app data and starts it again after a crash (1 to 30 s), on Windows too. The launcher is the same file, so there is still one file per system; it is the base for updates with rollback (m100 stage 2). |
| 88 | 2026-12-02 | The agent updates itself only under the launcher (m110, AGT-26, AGT-30): `dalan run` downloads and checks the signed release from its own Dalan server, waits until no visitor request for `Sites:AgentUpdateIdleSeconds`, writes `versions/pending` and exits 75; the launcher switches and goes back when the new version does not write `healthy` (its tunnel opened) in `Sites:AgentUpdateHealthSeconds`. `dalan http` never replaces itself. |
| 89 | 2026-12-02 | Agent update reports (m113, AGT-28, ADM-30, ADM-31) keep six fields only in `sites.agent_reports`. The launcher has no key, so it leaves notes in `versions/report` for the next `dalan run`; the new version reports its own success. A version over `Sites:AgentHaltFailurePercent` after `Sites:AgentHaltMinReports` reports is no longer offered until an admin starts it again. |
| 90 | 2026-12-02 | Beta versions of the agent (m114, ADM-32), as the owner set it: a user turns them on in the Access keys section; each release goes only to them until an admin presses Make public on the overview. No success gate; a halt (ADM-31) still stops a version. The session answer names the channel and the agent reports with it. |
| 91 | 2026-12-02 | Own domains (m112): the builder proves a host with a TXT record and points it at the site; no DNS moves to Dalan and no Caddyfile change. A host becomes active only when both are right, is checked again every day, and is kept in memory for routing. Passkey sites stay on the sites domain (the passkey's relying party). DnsClient is the one new package: .NET cannot ask for TXT records. |
| 92 | 2026-12-03 | Passkey login as on GitHub (m124, SITE-54 to SITE-56): a browser that used a passkey gets the system window at once; a new device first proves the owner with Dalan's login and then gets "Add a passkey for this device". The device mark is only a hint, per site host; the owner check stays on the server (SITE-41). |
| 93 | 2026-12-03 | The passkey is tried first in every browser (m125, SITE-54 to SITE-56): after m124 Chrome on a Mac, which had the passkey but not the new mark, went to the add page and showed an error. The mark now only picks what a failure shows; an add page that meets an existing passkey logs in with it. |
| 94 | 2026-12-04 | CI by changed area and the agent's own release (m133, DEL-14 to DEL-18): `pr-checks` (was `ci`) runs only the parts a branch changes (Web, Server, Agent; always specs and scripts) and one `result` check; the site reaches the server only by the server's own build; `agent-release` builds, signs and puts the agent on the server when a merge changes `agent/`, with a second try for a system with no machine; the agent has its own version (`agent/VERSION`, 2.x). Why: a text change took 1 to 2 hours and often failed on a macOS machine that never came, and the agent's version moved with every site commit. |
| 95 | 2026-12-05 | Automatic PR checks, automation first (m144, DEL-01, DEL-17, DEL-19): `pr-checks` starts by itself for each pull request to main and each new commit, a newer commit cancels the older run, and `scripts/pr-merge.sh` merges only a finished green run of the head commit. Change-based parts (DEL-14) keep the cost low. Why: the owner never wanted a manual start; no routine CI/CD step may need them. |
| 96 | 2026-12-07 | A new passkey only from a passkey or from the console's computer (m173, SITE-60 to SITE-62): a Dalan login (one SMS code) must not reach the terminal of the owner's computer. The device page shows a QR for five minutes; on the computer `dalan passkey link` asks for sudo, because the proof is a root-only file. A console is locked to its computer, and a new computer is approved with a code from a device that has the passkey. Not a sudo check on the server: the server cannot see sudo, so the proof file is the check. |
| 97 | 2026-12-25 | The admin keeps the showcase (m379, ADM-36 to ADM-40, REL-43): sites and games are rows of `admin.showcase_items` with their pictures (PNG, JPEG or WebP by content, no SVG); the migration puts in the three old entries once, so a removed one never comes back. A listed bot has a place in `relay.showcase.position`; Admin moves and removes it through `IBotAdmin`. A move changes places with the present neighbour under a table lock, so a stale page or a second admin loses nothing. The server never opens an entered address. |
| 98 | 2026-12-25 | A showcase picture for each language (m383, ADM-41, ADM-42, REL-73): an entry has one picture for both languages or one for each; the server gives each language the address of its own, else of the other one. `admin.showcase_items.picture` always holds a picture (`picture_lang` says whose), so an older program still works; `picture_en` is the second. The admin's picture of a bot is in `relay.showcase_pictures`, apart from the bot's own icon, and goes with its showcase entry. A change names every picture it wants, new or kept, so switching between one and two is one save. |
| 99 | 2026-12-25 | The console's own lock needs the agent's proof and the passkey time on every request (m384, CON-85, CON-467, AGT-37): no Linux exception for the same OS user, the agent connects to exactly 127.0.0.1 for the console, and `dalan passkey off` closes the next request. A console run by hand (`serve`) works only with `auth proxy` |
| 100 | 2026-12-25 | The console is a child process of `dalan run`, still from the same file (m385, AGT-38, AGT-39, CON-468, CON-469, DEL-22): the two talk only through contract v1 (docs/CONSOLE-CONTRACT.md): stdin, stdout events, headers, exit codes. The first step to a console of its own; not a second service, because that needs more work on each system and breaks the launcher's rollback |
| 101 | 2026-12-25 | The console also builds as a program of its own (m386, ARC-07, CON-470 to CON-473, DEL-23): `agent/Dalan.Console` compiles the console's code with its own launcher, signed update and login for this computer only. The agent names the console in one file. The folder does not move now: it moves once, to its own repository. The update stays off until that repository and its key exist |
| 102 | 2026-12-25 | Two download doors for the agent (m388, AGT-40, AGT-41, SITE-77, DEL-25, DEL-26): `/downloads` stays on 2.x for ever, because an installed `dalan` reads only that and would lose its console by a jump to the slim 3.x; `/downloads/v3` is for 3.x. An empty v3 door answers with the old door's signed release: the agent's strict check reads only a signed manifest that is not newer as "up to date", and the server cannot sign. The signed version picks the folder, not an option |
| 103 | 2026-12-25 | The bridge to the console of `bezzad/console` (m391, AGT-42 to AGT-45, DEL-27), off by default: `dalan` keeps the console inside it, and with `console_outside` on it gets the signed one from GitHub, changes to it when it is idle and goes back by itself when it does not hold. A `dalan` with no console (3.x, the v3 door) comes only after that one works. No jump at once: with GitHub closed a user would lose the console |
| 104 | 2026-12-27 | A change of only the site does not build the SDK, and the other way round (m395, DEL-14, DEL-22): `src/Sites/` no longer starts the Native AOT jobs, because the contract test plays the server itself, and `build` compiles only the .NET test projects that run. Why one workflow and not two: one **Result** stays the only check a merge reads, and a change of both parts needs no second gate. `Dalan.Sites.Tests` is not split: the tunnel tests need both sides |
| 105 | 2026-12-30 | A clear removes the rows and leaves one stub, and a sync carries `oldest` (m403, REL-16, REL-75): a stub for each message would be hundreds of events and close every stream. No notice to the bot: Telegram has none for a private chat, so no stock library expects it |
| 106 | 2026-12-30 | Bot button icons (m404, REL-77 to REL-81). Messages store a name so replacements work without editing history. A bot row lock protects the count and version. Only a fresh random URL points to each converted PNG. The systemd socket runs one isolated renderer per file (SEC-18). The additive migration leaves old message JSON and old inserts valid. For rollback leave the table and defaulted version column in place. Old servers ignore the new button fields and may lose them on edit. |
| 107 | 2027-01-01 | The icon of a button is in the message (m406, REL-79, REL-82 to REL-88): a bot sends the SVG itself with only its token, and the message keeps each different SVG once in its `jsonb` content, with a key on the buttons. So an old message never changes, and a clear, a delete and an account merge need no second table. The server reads no drawing: it checks type and size, and the client draws safely. The same menu in each message made the history big, so a page has a size (`more`) and only that answer is compressed: a middleware for all would hold back the live stream. The named icons of 106 still work and go in a later step |

## 11. Client address and access log

The owner must be able to tell the cyber police from which address a user or a bot worked (`docs/DESIGN.md` section 10). Two things can silently break that: a proxy that hides the client, and a client that fakes its address. Rules `SEC-10`, `SEC-11`, `ADM-01` to `ADM-04`.

- **One source of the address.** The host makes `HttpContext.Connection.RemoteIpAddress` and `RemotePort` the real client's (`ClientAddress.cs`, the framework's forwarded-headers middleware). All other code reads the connection and never the `X-Forwarded-For` header.
- **The header is believed only from `Dalan:TrustedProxies`** (addresses or CIDR ranges, comma separated; read at start). The header is read from the right until the first address that is not trusted, so one proxy or several work the same, and what a client wrote is never believed.
- **Caddy replaces the header** with the client's `address:port` (`header_up X-Forwarded-For {remote}`).
- **Adding a load balancer or a second proxy:** (1) add its address or range to `Dalan:TrustedProxies` on every instance; (2) make the first hop from the internet write the client's `address:port` and drop the client's own header (Envoy: set `X-Forwarded-For` to `%DOWNSTREAM_REMOTE_ADDRESS%`); (3) a proxy behind it must keep that header (Caddy: list the balancer in `trusted_proxies` and remove the `header_up` line). If step 1 is forgotten the server logs a warning that names the proxy (SEC-11).
- **Access log:** table `admin.access_log` (actor `User`, `Bot`, `Phone` or `Email`, actor id, phone, email, address, port, time). Relay's two door filters call `IAccessLog` for every accepted call, so a new endpoint in those groups (also the MCP door `/api/mcp`) is covered with no extra code. The access key calls of Identity write a row too. A new door that knows its caller must call `IAccessLog` too. The tunnel and "My sites" doors of Sites write a row for the builder (SITE-14). The anonymous public endpoints (`/api/public/settings`, `/api/showcase`, `/llms.txt`, the page counter `/api/views`) and the visitors of a site know no caller and write no row. A row is written for a new address at once and for a known one after `Admin:AccessLogIntervalMinutes`; "last written" is in memory per instance. A call whose row cannot be written fails.
- **SMS and email codes:** Identity calls `IAccessLog.RecordSmsAsync` / `RecordEmailAsync` for every login code that was sent: actor `Phone` or `Email`, the number or address, and the address of the caller who asked. A logged-in email user is recorded by user id like everyone else.
- **Retention:** a sweep deletes rows older than `Admin:AccessLogRetentionDays`.
- **Site statistics (ADM-23 to ADM-25):** only counts: `admin.page_views` (day, path, views) and `admin.site_days` (day, visitors). A visitor is known for one day by an HMAC of the address with a random key that lives only in memory; neither is stored. Identity, Relay and Sites count their own new rows per day through their admin contracts.
- **Admin screen:** the access log tab searches by user, bot, phone, email or address (`GET /api/admin/access-log`, ADM-10), with times in UTC. Plain SQL still works: `SELECT address, port, at FROM admin.access_log WHERE actor = 'Bot' AND actor_id = 5 ORDER BY at`.
