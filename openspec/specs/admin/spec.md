# admin Specification

## Purpose
What the platform keeps and offers its owner: the access log that answers legal complaints, the admin door, the settings the admin changes, the audit log, and the user and bot lists.

## Requirements

### Requirement: ADM-01 Access log
The server SHALL record who called from where, so the owner can answer a legal complaint. For every Bot API call with a valid token and every Client API call with a valid session it SHALL keep the caller (bot or user, with its id), the real client address (SEC-10), the source port when the proxy reported it, and the UTC time. A call SHALL NOT be served when its row cannot be written. A call without a known caller writes no row.

#### Scenario: Bot call
- **WHEN** a bot calls the Bot API from `203.0.113.7` port `51000`
- **THEN** one row holds this bot, `203.0.113.7`, `51000` and the time of the call

#### Scenario: User call
- **WHEN** a logged-in user calls the Client API from `198.51.100.9`
- **THEN** one row holds this user, `198.51.100.9` and the time of the call

#### Scenario: Wrong token
- **WHEN** a call arrives with a wrong bot token
- **THEN** no row is written

#### Scenario: No port
- **WHEN** the proxy reports an address without a port
- **THEN** the row has no port

#### Scenario: IPv4 written as IPv6
- **WHEN** the address arrives as `::ffff:203.0.113.7`
- **THEN** the row holds `203.0.113.7`

#### Scenario: The row cannot be written
- **GIVEN** the access log table cannot be written
- **WHEN** a bot calls the Bot API
- **THEN** the call fails, and the next call tries to write the row again

### Requirement: ADM-02 One row per caller and address in an interval
The access log SHALL hold at most one row for the same caller and address in each span of `Admin:AccessLogIntervalMinutes` (start: 60). A call from a new address SHALL be written at once.

#### Scenario: Same address inside the interval
- **GIVEN** a bot's call was recorded
- **WHEN** the bot calls again from the same address 59 minutes later
- **THEN** there is still one row

#### Scenario: Same address after the interval
- **GIVEN** a bot's call was recorded
- **WHEN** the bot calls again from the same address 60 minutes later
- **THEN** there are two rows

#### Scenario: New address
- **GIVEN** a bot's call was recorded
- **WHEN** the bot calls from another address one second later
- **THEN** there are two rows

### Requirement: ADM-03 Access log retention
The server SHALL delete access log rows older than `Admin:AccessLogRetentionDays` (start: 180) in a sweep that runs every `Admin:AccessLogSweepMinutes` (start: 60), and SHALL NOT delete a younger row.

#### Scenario: Old and young rows
- **GIVEN** one row of 181 days ago and one of 179 days ago
- **WHEN** the sweep runs
- **THEN** only the younger row is left

### Requirement: ADM-04 SMS code requests are recorded
For every login code that is sent by SMS the server SHALL keep an access log row with the phone number, the real client address (SEC-10) of the caller who asked for it, the source port when known, and the UTC time. Every sent SMS gets its own row. A request that sends no SMS writes no row. ADM-03 applies to these rows too.

#### Scenario: Code sent
- **WHEN** a caller at `203.0.113.7` port `51000` asks a login code for a number and the SMS is sent
- **THEN** one row holds that number, `203.0.113.7`, `51000` and the time of the call

#### Scenario: Two codes
- **WHEN** two codes are sent to the same number from the same address
- **THEN** there are two rows

#### Scenario: Refused request
- **WHEN** a caller asks a code too soon and gets 429 `sms_wait`
- **THEN** no new row is written

### Requirement: ADM-05 Admin door
Every call under `/api/admin/` SHALL need a session (AUTH-03) of a user who is an admin (AUTH-18). Without a session the answer SHALL be 401 `unauthorized`; with the session of another user 403 `not_admin`, and the call SHALL do nothing. Every admin call SHALL be recorded in the access log (ADM-01).

#### Scenario: No session
- **WHEN** a call to `GET /api/admin/settings` has no session
- **THEN** the answer is 401 `unauthorized`

#### Scenario: Not an admin
- **WHEN** a logged-in user whose phone is not in `Identity:AdminPhones` calls `GET /api/admin/settings`
- **THEN** the answer is 403 `not_admin`

#### Scenario: Admin
- **WHEN** an admin calls `GET /api/admin/settings` from `203.0.113.7`
- **THEN** the answer is 200 and the access log has a row for this user and `203.0.113.7`

### Requirement: ADM-06 List the settings
`GET /api/admin/settings` SHALL list each editable setting with `key`, `value`, `start` (file and environment), `changed`, `kind` (`number`, `switch`, `text`) and `restart` (read only at start). `changed` SHALL be true only when value and `start` differ by kind (a switch: `true` or `false`). Editable: every leaf under `Admin`, `Identity`, `Relay`, `Notification` and `Sites`, plus `Dalan:IpRequestLimit` and `Dalan:IpLimitWindowSeconds`. Secrets and start-only safety settings SHALL NOT show.

#### Scenario: Limits are listed
- **WHEN** an admin lists the settings
- **THEN** the list holds `Admin:AccessLogRetentionDays` with value `180`, kind `number`, and `Relay:BotOnlineSeconds`, `Relay:ClientStatusRefreshSeconds`, `Relay:LatestCommandWins` (kind `switch`) and `Notification:Push:AllowedHosts` (kind `text`)

#### Scenario: Secrets are never listed
- **GIVEN** `Notification:SmsIr:ApiKey` is set
- **WHEN** an admin lists the settings
- **THEN** no entry has the key, `Identity:SigningKey`, `Notification:Push:PrivateKey`, `Dalan:TrustedProxies` or `Identity:AdminPhones`, and no value in the answer is the API key

#### Scenario: Start-only setting
- **WHEN** an admin lists the settings
- **THEN** `Notification:Push:Workers` has `restart` true and `Relay:MaxTextLength` has `restart` false

#### Scenario: The start value set again is not a change
- **GIVEN** `Identity:AutoBuilder` starts on, and `Relay:MaxTextLength` starts at 4096
- **WHEN** an admin sets the first to `true` and the second to `4096`
- **THEN** both have `changed` false, and the first has value and start `true`

### Requirement: ADM-07 Change a setting
`PUT /api/admin/settings/{key}` with `{"value"}` SHALL store the value in `admin.settings` and answer the entry. A stored value SHALL win over the file and environment, SHALL work without a restart (except `restart` settings) and SHALL hold after a restart. A number is a whole number from 1 to 2147483647, a switch `true` or `false`, a text at most `Admin:MaxSettingLength` (start 1000) characters; else 400 `bad_value`. A key not listed in ADM-06 SHALL get 404 `setting_not_found`.

#### Scenario: Takes effect at once
- **GIVEN** `Relay:MaxTextLength` is 4096
- **WHEN** an admin sets it to `10` and a user then sends a text of 11 characters
- **THEN** the send is refused with `text_too_long`

#### Scenario: Retention
- **WHEN** an admin sets `Admin:AccessLogRetentionDays` to `200` and the sweep runs
- **THEN** a row of 190 days ago is kept

#### Scenario: Survives a restart
- **GIVEN** an admin set `Relay:MaxTextLength` to `10`
- **WHEN** the server starts again
- **THEN** the setting is `10` before the first call is served

#### Scenario: Bad value
- **WHEN** an admin sets `Relay:MaxTextLength` to `0`, to `abc`, or `Relay:LatestCommandWins` to `yes`
- **THEN** the answer is 400 `bad_value` and the setting is unchanged

#### Scenario: Secret key
- **WHEN** an admin sets `Identity:SigningKey`
- **THEN** the answer is 404 `setting_not_found` and nothing is stored

### Requirement: ADM-08 Reset a setting
`DELETE /api/admin/settings/{key}` SHALL remove the stored value, so the start value holds again without a restart, and answer the entry. A key that is not listed SHALL get 404 `setting_not_found`.

#### Scenario: Reset
- **GIVEN** an admin set `Relay:MaxTextLength` to `10`
- **WHEN** the admin resets it
- **THEN** its value is `4096`, `changed` is false, and a text of 11 characters can be sent

### Requirement: ADM-09 Audit log
The server SHALL keep a row in `admin.audit_log` for every admin change (setting set or reset with old and new value, builder approved or refused, user or bot suspended or unsuspended) and for every bot created or token rotated. A row SHALL hold the user id, action, target, detail and UTC time, and never a token. `GET /api/admin/audit` SHALL list rows newest first, `Admin:PageSize` (start 100) at a time; `before=<id>` gives older rows.

#### Scenario: Setting change
- **WHEN** admin 1 sets `Relay:MaxTextLength` from `4096` to `10`
- **THEN** the newest audit row holds user 1, `setting.set`, `Relay:MaxTextLength`, the old value `4096` and the new value `10`

#### Scenario: Paging
- **GIVEN** `Admin:PageSize` is 2 and there are 3 audit rows
- **WHEN** an admin lists the audit log, then lists with `before` the id of the last row shown
- **THEN** the first answer has the 2 newest rows and the second the oldest one

### Requirement: ADM-10 Search the access log
`GET /api/admin/access-log` with exactly one of `user=<id>`, `bot=<id>`, `phone=<number>`, `email=<address>` or `address=<ip>` SHALL list the matching rows (actor, actor id, phone, email, address, port, UTC time), newest first, `Admin:PageSize` at a time, `before=<id>` for older ones. Phone in any Iranian form, email in any case, and IPv4 written as IPv6 SHALL match. No filter, more than one, or a bad value: 400 `bad_request`.

#### Scenario: By bot
- **GIVEN** bot 5 called from `203.0.113.7` port `51000` and bot 6 from `198.51.100.1`
- **WHEN** an admin searches with `bot=5`
- **THEN** the answer has one row: bot 5, `203.0.113.7`, `51000` and its time

#### Scenario: By address
- **GIVEN** a user and a bot both called from `203.0.113.7`
- **WHEN** an admin searches with `address=::ffff:203.0.113.7`
- **THEN** both rows are in the answer

#### Scenario: By phone
- **GIVEN** a login code was sent to `+989121234567` (ADM-04)
- **WHEN** an admin searches with `phone=09121234567`
- **THEN** that row is in the answer

#### Scenario: By email
- **GIVEN** a login code was sent to `sara@example.com` (ADM-16)
- **WHEN** an admin searches with `email=Sara@Example.com`
- **THEN** that row is in the answer

#### Scenario: No filter
- **WHEN** an admin searches with no filter
- **THEN** the answer is 400 `bad_request`

### Requirement: ADM-11 Users for the admin
`GET /api/admin/users?q=<text>` SHALL find users by exact id, phone (any form), email (any case), username or name start; with no `q`, every user. Newest first, `Admin:PageSize` a page, `before=<id>` the next. Each: id, phone, email, name, username, created, `builder`, `suspended`, `bots` (count), `last_active_at`. `?builder=requested`: open requests, oldest first. `POST .../{id}/builder` `{"approve"}` (AUTH-19), `.../{id}/suspend` `{"suspended"}` (AUTH-20). Unknown id: 404 `user_not_found`.

#### Scenario: Find by phone
- **GIVEN** a user with phone `+989121234567`
- **WHEN** an admin searches `q=0912 123 4567`
- **THEN** that user is in the answer with the phone

#### Scenario: Find by email
- **GIVEN** a user with email `sara@example.com` and no phone
- **WHEN** an admin searches `q=SARA@example.com`
- **THEN** that user is in the answer with the email and no phone

#### Scenario: Everyone, a page at a time
- **GIVEN** three users and a page size of 2
- **WHEN** an admin lists with no `q`, then with `before` the last id of that page
- **THEN** the first page has the two newest users and the second the oldest

#### Scenario: Bot count
- **GIVEN** user 7 owns two bots
- **WHEN** an admin lists users
- **THEN** user 7 has `bots` 2

#### Scenario: Requests
- **GIVEN** two users asked to become builders
- **WHEN** an admin lists `builder=requested`
- **THEN** both are in the answer, oldest request first

#### Scenario: Not myself
- **WHEN** an admin suspends their own account
- **THEN** the answer is 400 `bad_request` and nothing changes

### Requirement: ADM-12 Bots for the admin
`GET /api/admin/bots?q=<text>` SHALL find bots by exact id, username or owner id; with no `q`, every bot. Newest first, `Admin:PageSize` a page, `before=<id>` the next. Each: id, username, name, owner id, creation time, last seen time, `suspended` and `users` (people who started its chat). `POST /api/admin/bots/{id}/suspend` with `{"suspended": true|false}` SHALL suspend or unsuspend it (REL-38). An unknown id SHALL get 404 `bot_not_found`.

#### Scenario: Find by owner
- **GIVEN** user 7 owns two bots
- **WHEN** an admin searches `q=7`
- **THEN** both bots are in the answer

#### Scenario: Everyone
- **GIVEN** three bots
- **WHEN** an admin lists with no `q`
- **THEN** all three are in the answer, the newest first, each with `users`

#### Scenario: Suspend
- **WHEN** an admin suspends bot 5
- **THEN** the answer shows `suspended` true and the next Bot API call of bot 5 gets 403 `bot_suspended`

### Requirement: ADM-13 Showcase review
`GET /api/admin/showcase` SHALL list the `pending` entries, oldest change first, at most `Admin:PageSize`, each with the bot's id, username, name, owner id, `suspended`, description, category, `icon` and change time. `POST /api/admin/showcase/{bot id}` with `{"approve": true|false}` SHALL set the entry to `listed` or `refused` and record `showcase.approve` or `showcase.refuse` in the audit log. A bot with no entry SHALL get 404 `showcase_not_found`.

#### Scenario: Approve
- **GIVEN** a pending entry for bot 5
- **WHEN** an admin approves it
- **THEN** bot 5 is the last bot of the public showcase and the audit log has `showcase.approve`

#### Scenario: Approve a change of a listed bot
- **GIVEN** bot 5 was listed and waits for the review of a change
- **WHEN** an admin approves it
- **THEN** bot 5 keeps its place in the list; after a refusal it has none

#### Scenario: Refuse
- **GIVEN** a pending entry for bot 5
- **WHEN** an admin refuses it
- **THEN** bot 5 is not in the public showcase, the builder's list shows `refused`, and the request is gone from the pending list

#### Scenario: Not an admin
- **WHEN** a user who is not an admin lists the pending entries
- **THEN** the answer is 403

### Requirement: ADM-14 Numbers for the public pages
`GET /api/public/settings` SHALL need no session and give the current values of `Relay:HistoryMessages`, `Relay:HistoryDays`, `Admin:AccessLogRetentionDays`, `Relay:FileRetentionDays` and `Relay:UpdateExpirySeconds` as `history_messages`, `history_days`, `access_log_days`, `file_days` and `update_expiry_seconds`. A change in the admin panel SHALL show in the next answer.

#### Scenario: Visitor reads the numbers
- **WHEN** a visitor with no session asks for the public settings
- **THEN** the answer has the five numbers, for example `access_log_days` 180

#### Scenario: Panel change
- **WHEN** an admin sets `Relay:HistoryDays` to 60
- **THEN** the next public answer has `history_days` 60

### Requirement: ADM-15 Public addresses and llms.txt
`Admin:SiteUrl` (start `https://dalanet.ir`) and `Admin:BotApiUrl` (start `https://api.dalanet.ir`) SHALL be admin settings. `GET /api/public/settings` SHALL also give them as `site_url` and `bot_api_url`. `GET /llms.txt` SHALL need no session and give a plain text page (`text/plain; charset=utf-8`) in English for AI agents that explains how to connect a bot, access keys, the MCP door, the CLI and Dalan Console, with the two addresses of the settings at that time.

#### Scenario: Read llms.txt
- **WHEN** a visitor with no session asks for `/llms.txt`
- **THEN** the answer is 200 `text/plain` and names `https://api.dalanet.ir`, `/api/mcp`, `dalan.mjs` and access keys

#### Scenario: Panel change
- **WHEN** an admin sets `Admin:BotApiUrl` to `https://bots.example.ir`
- **THEN** the next `/llms.txt` and `/api/public/settings` use `https://bots.example.ir`

#### Scenario: The console for an AI agent
- **WHEN** a visitor with no session asks for `/llms.txt`
- **THEN** it has a part "Dalan Console" with `{site}/console`, the install lines of each system, `dalan login`, `dalan console setup --name <name>`, that a person must make the passkey, and "Secure Connection"; it does not say "VPN"

### Requirement: ADM-16 Email code requests are recorded
For every login code that is sent by email the server SHALL keep an access log row (actor `email`) with the email address, the real client address (SEC-10) of the caller who asked for it, the source port when known, and the UTC time. Every sent email gets its own row. A request that sends no email writes no row. ADM-03 applies to these rows too.

#### Scenario: Code sent
- **WHEN** a caller at `203.0.113.7` port `51000` asks a login code for `sara@example.com` and the email is sent
- **THEN** one row holds that address, `203.0.113.7`, `51000` and the time of the call

#### Scenario: Refused request
- **WHEN** a caller asks a code too soon and gets 429 `email_wait`
- **THEN** no new row is written

### Requirement: ADM-17 Contact messages

`POST /api/contact` SHALL create a support conversation through the same submission path as the bubble and return 201 with its identifier. It SHALL derive any account ID from the session and prefer the account's verified email over a submitted address. Visitors SHALL provide a valid email and satisfy SUP-02. The server SHALL keep the sender reference, real client address, port and time. The existing public maximum length and per-address submission limit SHALL still apply.

#### Scenario: Visitor sends a question
- **WHEN** a visitor with a valid challenge sends a trimmed question and valid email
- **THEN** the endpoint returns 201 and the conversation waits for email proof

#### Scenario: Visitor without email
- **WHEN** a visitor sends a question without a valid email address
- **THEN** the endpoint returns 400 `bad_email` and creates no conversation

#### Scenario: Logged-in user with an email
- **WHEN** an account with a verified email submits a different email with a question
- **THEN** the conversation uses the session user ID and the account's verified address and records access under ADM-01

#### Scenario: Logged-in user with no email
- **WHEN** a phone-only account submits a question with a contact email
- **THEN** the server stores the account ID and treats the address as pending proof before sending reply copies

#### Scenario: Limits
- **WHEN** a caller submits empty or overlong text or exceeds the per-address limit
- **THEN** the endpoint returns 400 `bad_text` or 429 `too_many_messages` as appropriate and adds no conversation

#### Scenario: Max length is public
- **WHEN** a visitor reads public settings
- **THEN** the response still includes `contact_max_length`

### Requirement: ADM-18 Admin reads contact messages

The admin Messages page SHALL list conversations newest activity first with subject, sender, preview and unread state. An admin SHALL be able to open the full chronological history and send a reply. The existing contact list and read endpoints SHALL remain usable for legacy records, with audit logging. All admin lists, reads and writes SHALL require admin access.

#### Scenario: Existing message after update
- **WHEN** the admin opens the inbox after the update
- **THEN** an existing contact message appears once with its previous state and a read action is audited

#### Scenario: Read mark
- **WHEN** an admin marks a conversation or existing contact message read
- **THEN** the list reflects the latest read state and the action is recorded in the audit log

#### Scenario: Only the admin reads
- **WHEN** a normal account attempts an admin contact or conversation action
- **THEN** the endpoint returns 403 and changes no state

### Requirement: ADM-19 Described settings with ranges
`GET /api/admin/settings` SHALL give each setting's group, name and help in Persian and English, unit, `min` and `max` of a number, `risky`, and `control`: `text`, `url`, `email`, `list`, `choice` or `flags` (with `options`) for a text, `id` for an id number. A setting with no description SHALL show its key as the name. `PUT` of a number outside its range SHALL get 400 `out_of_range` and change nothing. `GET /api/admin/overview` SHALL give the counts of CLI-82. Both need an admin (ADM-05).

#### Scenario: Described
- **WHEN** an admin reads the settings
- **THEN** `Admin:AccessLogRetentionDays` has group "Admin", a name and help in both languages, unit "days" and a `min` and `max`

#### Scenario: Out of range
- **GIVEN** `Admin:AccessLogRetentionDays` has `min` 30
- **WHEN** an admin sets it to 5
- **THEN** the answer is 400 `out_of_range` and the value stays

#### Scenario: Every key described
- **WHEN** the tests list the catalog's keys
- **THEN** each has a description, or the test names the missing ones

#### Scenario: Controls
- **WHEN** an admin reads the settings
- **THEN** `Identity:DeleteConfirmWords` has control `list`, and `Identity:SignupFields` has control `flags` with the options `username`, `password` and `contact`, named in both languages

### Requirement: ADM-20 One user or bot for the admin
`GET /api/admin/users/{id}` SHALL give `{"user", "bots"}`: the user as in ADM-11 and every bot they own as in ADM-12. `GET /api/admin/bots/{id}` SHALL give `{"bot", "owner"}`: the bot as in ADM-12 and its owner as in ADM-11. Unknown ids get 404 `user_not_found` or `bot_not_found`. Each call is in the access log, like every admin call.

#### Scenario: A user with bots
- **GIVEN** user 7 owns bots 5 and 6
- **WHEN** an admin asks `GET /api/admin/users/7`
- **THEN** the answer has user 7 and bots 5 and 6

#### Scenario: A bot and its owner
- **WHEN** an admin asks `GET /api/admin/bots/5`
- **THEN** the answer has bot 5 and user 7 as its owner

### Requirement: ADM-21 Backups for the admin
`GET /api/admin/backups` SHALL list the archives of `Admin:BackupFolder` and its `uploads`, newest first (name, size, time, uploaded), whether a backup or restore waits, and both status files. `POST /api/admin/backups` SHALL write the backup request (202). `GET /api/admin/backups/{name}` SHALL send that archive; any other name SHALL get 404. Each request and download SHALL be in the audit log. If the server cannot write there, a backup, upload or restore SHALL answer 503 `backup_not_ready`.

#### Scenario: Make and download
- **WHEN** the admin posts a backup request, then downloads `dalan-2026-11-28-070000.tar.gz`
- **THEN** the request file exists, the download is the archive's bytes, and the audit log has `backup.start` and `backup.download`

#### Scenario: A path as a name
- **WHEN** the admin asks for `..%2Fdalan.env`
- **THEN** the answer is 404

#### Scenario: A folder the server cannot write
- **GIVEN** `Admin:BackupFolder` is a file, not a folder
- **WHEN** the admin posts a backup request or uploads an archive
- **THEN** each answer is 503 `backup_not_ready` and the audit log has no backup line

### Requirement: ADM-22 Restore by the admin
`POST /api/admin/backups/upload` SHALL save a gzip body of at most `Admin:BackupMaxUploadMb` (start 2048) as `uploads/dalan-upload-<UTC date and time>.tar.gz`. `POST /api/admin/backups/{name}/restore` with `{"confirm": "RESTORE"}` SHALL write the restore request with the name (202). Any other confirm SHALL get 400, a body that is not gzip 400, a larger body 413. Each upload and restore SHALL be in the audit log.

#### Scenario: Restore an upload
- **WHEN** the admin uploads an archive and restores it with `RESTORE`
- **THEN** the upload is in the list as uploaded, the restore request holds its name, and the audit log has `backup.upload` and `backup.restore`

#### Scenario: No confirm
- **WHEN** the admin restores without `RESTORE`
- **THEN** the answer is 400 and there is no request file

### Requirement: ADM-23 Page views without personal data
`POST /api/views` with `{"path"}` SHALL need no session, answer 204 and add one view to today's row (day, path) of `admin.page_views`; today is the date in `Admin:StatsTimeZone` (start `Asia/Tehran`). The path is made lower case and SHALL start with `/`, have at most `Admin:PagePathMaxLength` (start 100) characters of `a-z 0-9 / @ . _ : -`; else 400 `bad_path`. Past `Admin:PagePathsPerDay` (start 500) paths in a day, a new path counts as `/other`.

#### Scenario: Three views
- **WHEN** one caller sends `/` and `/Guide`, and another sends `/`
- **THEN** today's page views are `/` 2 and `/guide` 1

#### Scenario: A bad path
- **WHEN** a caller sends `guide` or a path of 101 characters
- **THEN** the answer is 400 `bad_path` and nothing is counted

#### Scenario: Too many paths in a day
- **GIVEN** `PagePathsPerDay` is 2 and today has `/` and `/guide`
- **WHEN** a caller sends `/faq`
- **THEN** `/other` gets one view and `/faq` has no row

### Requirement: ADM-24 Daily visitors without personal data
The first view (ADM-23) of the day from a client address SHALL add one to `visitors` of the day in `admin.site_days`. The server SHALL know a seen address only by a keyed hash whose random key lives in memory and is new each day. No address, hash, cookie or user id SHALL be stored for a view, and a view is not in the access log: the call does not know its caller.

#### Scenario: Two people
- **WHEN** address A sends three views and address B one
- **THEN** today has 2 visitors

#### Scenario: Nothing personal is kept
- **WHEN** a signed-in user sends a view
- **THEN** `admin.page_views` and `admin.site_days` have only days, paths and numbers, and the access log has no new row

#### Scenario: A new day
- **WHEN** address A sends a view today and again after midnight in Tehran
- **THEN** each of the two days has 1 visitor

### Requirement: ADM-25 Site statistics for the admin
`GET /api/admin/stats?days=N` (1 to `Admin:StatsMaxDays`, start 365; default 30; else 400 `bad_days`) SHALL need an admin (ADM-05) and give `time_zone`, `today`, `days`, `totals` and `top_pages`. `days`: each of the last N days, today last, with `views`, `visitors`, and the `users`, `bots`, `sites` and `demos` made that day, which each service counts through its contract. `totals`: the same for all time. `top_pages`: at most `Admin:StatsTopPages` (start 20) paths of the range, most views first.

#### Scenario: A week
- **GIVEN** a user made today and one made 3 days ago, a bot and a demo made today, and three views today
- **WHEN** the admin asks for `days=7`
- **THEN** `days` has 7 entries with today last; today has users 1, bots 1, demos 1, views 3; 3 days ago has users 1; `totals.users` counts every user

#### Scenario: Tehran's day
- **GIVEN** a user made at 2026-11-27T21:00Z
- **WHEN** the admin asks for the stats
- **THEN** the user counts on 2026-11-28 (00:30 in Tehran)

#### Scenario: Wrong range or not an admin
- **WHEN** the admin asks for `days=0`, or a common user asks for `/api/admin/stats`
- **THEN** the answer is 400 `bad_days`, or 403 `not_admin`

### Requirement: ADM-26 Start funnel for the admin
`GET /api/admin/funnel?days=N` (N as in ADM-25, else 400 `bad_days`) SHALL need an admin and give `steps`, each `{"step", "users"}`, for the users who joined in the last N days: `joined`, `phone` (has a verified phone, which is enough to build with `Identity:AutoBuilder`), `made` (owns a bot, site or demo), `connected` (a bot of theirs polled, or their agent opened a site or demo), `used` (another person chatted with their bot). Each service answers for its own data through its contract.

#### Scenario: Counts
- **GIVEN** three new users: one with only an email, one with a phone who made a bot that never polled, and one with a phone whose bot polled and has a chat with another person
- **WHEN** the admin asks for the funnel of 7 days
- **THEN** the steps are joined 3, phone 2, made 2, connected 1, used 1

#### Scenario: Old users are not in it
- **GIVEN** a user who joined 40 days ago
- **WHEN** the admin asks for 30 days
- **THEN** that user is in no step

### Requirement: ADM-27 Users stuck at a step
`GET /api/admin/funnel?days=N&step=S` SHALL also give `stuck`: the users of the range who reached step S but not the next one, newest first, at most `Admin:PageSize`, each as in ADM-11. An unknown step or `used` (the last) SHALL get 400 `bad_step`.

#### Scenario: Stuck after making
- **GIVEN** the users of ADM-26's first scenario
- **WHEN** the admin asks for `step=made`
- **THEN** `stuck` is the user whose bot never polled

### Requirement: ADM-28 Delete a backup
`DELETE /api/admin/backups/{name}` SHALL write the empty file `requests/delete-<name>` for an archive of the folder or its uploads (202); any other name SHALL get 404. `GET /api/admin/backups` SHALL list the names that wait for delete in `deleting`. Each delete SHALL be in the audit log as `backup.delete`. If the server cannot write there, the answer SHALL be 503 `backup_not_ready`.

#### Scenario: Delete an archive
- **WHEN** the admin deletes `dalan-2026-11-28-070000.tar.gz`
- **THEN** the answer is 202, `requests/delete-dalan-2026-11-28-070000.tar.gz` exists, the list has the name in `deleting` and the audit log has `backup.delete`

#### Scenario: A path as a name
- **WHEN** the admin deletes `..%2Fdalan.env`
- **THEN** the answer is 404 and there is no request file

### Requirement: ADM-29 How many backups to keep
`PUT /api/admin/backups/retention` with `{"keep": "count", "value": N}` (keep the newest N) or `{"keep": "days", "value": D}` (keep the last D days), N and D from 1 to 9999, SHALL write the line `count N` or `days D` to `requests/retention` (204); anything else SHALL get 400 `bad_retention`. `GET /api/admin/backups` SHALL return it as `retention` (`{keep, value}`), or null when there is none or the file does not hold such a line. Each change SHALL be in the audit log as `backup.retention`.

#### Scenario: Keep the newest 5
- **WHEN** the admin puts `{"keep": "count", "value": 5}`
- **THEN** `requests/retention` is `count 5`, the list has `retention` `{"keep": "count", "value": 5}` and the audit log has `backup.retention`

#### Scenario: A bad value
- **WHEN** the admin puts `{"keep": "count", "value": 0}` or `{"keep": "weeks", "value": 2}`
- **THEN** the answer is 400 `bad_retention` and there is no file

### Requirement: ADM-30 Update reports in the admin panel
`POST /api/agent/reports` (an access key or session of a builder) SHALL save the six fields of AGT-28 only, and tell the owner on `blocked`. The admin overview SHALL show for each version and channel: tries, successes, and the failure rate (failure, rollback and blocked over all tries).

#### Scenario: Rate
- **GIVEN** 18 successes and 2 rollbacks of 1.130.0 in stable
- **WHEN** an admin opens the overview
- **THEN** 1.130.0 stable shows 20 tries and a failure rate of 10%

### Requirement: ADM-31 The rollout stops by itself
When a version has at least `Sites:AgentHaltMinReports` reports and its failure rate is over `Sites:AgentHaltFailurePercent`, the server SHALL stop offering it (no `update`) and tell the admins in their inbox. An admin MAY start it again.

#### Scenario: Halt
- **GIVEN** `Sites:AgentHaltMinReports` 20 and `Sites:AgentHaltFailurePercent` 5
- **WHEN** the 20th report of a version makes its rate 10%
- **THEN** no agent gets `update` for it any more, until an admin starts it again

### Requirement: ADM-32 Beta and public versions
A user who turned on beta SHALL be in channel `beta` and be offered every release; anyone else SHALL be in `stable` and be offered a release only after an admin made it public. The session answer SHALL say the channel. A halted version (ADM-31) SHALL not be offered to either.

#### Scenario: Beta first
- **GIVEN** release 1.130.0 that is not public, and Sara with beta on
- **WHEN** Sara's agent and Ali's agent open a session
- **THEN** only Sara's gets `update`, and after an admin makes 1.130.0 public, Ali's gets it too

### Requirement: ADM-33 Own domains for the admin
The admin SHALL see every own domain of every site (host, site, owner id, state, last check) on the admin overview, and SHALL remove any of them (with the second factor, SEC-15). A removal SHALL leave the proxy at once and be in the audit log as `site.domain.remove` with detail `admin`. Others SHALL get 403.

#### Scenario: Admin removes a host
- **GIVEN** `www.example.ir` is active for a builder's site
- **WHEN** the admin removes it
- **THEN** it no longer reaches the site and the audit log has the removal

#### Scenario: Not an admin
- **WHEN** a builder asks for the admin list of own domains
- **THEN** the answer is 403

### Requirement: ADM-34 The admin hears of each contact message

A stored user message or a newly verified guest conversation SHALL add a notice for each admin. The notice SHALL identify the sender as an account or visitor and link to the exact conversation in the admin Messages page. Support notices SHALL use the bell and enabled push. Pending or refused messages SHALL NOT add notices. A failed notice SHALL NOT undo a stored message.

#### Scenario: A visitor writes
- **WHEN** a guest proves their email for the first time
- **THEN** each admin gets one notice with a link that opens the correct history

#### Scenario: A user writes
- **WHEN** user 7, Sara, sends an accepted message
- **THEN** the admin bell notice shows her sender reference and opens her conversation

#### Scenario: Refused
- **WHEN** a submission is pending proof, refused or the same proof is replayed
- **THEN** it creates no additional admin notice

### Requirement: ADM-35 Sitemap and robots
`GET /sitemap.xml` SHALL need no session and list the public pages of CLI-203 with full addresses from `Admin:SiteUrl`. `GET /robots.txt` SHALL need no session, name that sitemap, and ask search engines to stay out of `/dashboard`, `/api/` and `/oauth/`.

#### Scenario: Sitemap
- **WHEN** a visitor asks for `/sitemap.xml`
- **THEN** the answer is 200 `application/xml`, valid XML, and has `<site>/`, `<site>/console` and `<site>/guide/console`, and no address of the dashboard or of a chat

#### Scenario: Robots
- **WHEN** a visitor asks for `/robots.txt`
- **THEN** the answer is 200 `text/plain` with `Sitemap: <site>/sitemap.xml` and `Disallow: /dashboard`

#### Scenario: Another site address
- **WHEN** an admin changes `Admin:SiteUrl`
- **THEN** the next `/sitemap.xml` and `/robots.txt` use it

### Requirement: ADM-36 Showcase sites and games
Admin SHALL keep the sites and games of the public showcase, each with its texts in Persian and English, its pictures (ADM-41) and a place. `GET /api/public/showcase` SHALL need no session and give each kind in its order; `GET /api/public/showcase/{id}/picture` SHALL give a picture with its own type and at most five minutes of cache. Levelwise, Hubertus Pilates and Valorians SHALL be moved in once, with the same texts, Persian pictures and order.

#### Scenario: The three entries after the move
- **WHEN** a visitor asks for the showcase of a new or updated server
- **THEN** the sites are Levelwise and Hubertus Pilates and the game is Valorians, in this order, with their pictures

#### Scenario: Removed for good
- **GIVEN** an admin removed Valorians
- **WHEN** the server starts again
- **THEN** Valorians is not in the list

### Requirement: ADM-37 Changing the sites and games
Under `/api/admin/showcase`, `POST /entries` SHALL add an entry at the end of its kind, `PUT /entries/{id}` change it (no `pictures` keeps the present ones, a new kind puts it at the end there), `POST /entries/{id}/move` with `{"up": true|false}` change places with its neighbour of that moment, and `DELETE /entries/{id}` remove it. Each SHALL answer with the fresh list and be in the audit log. An unknown id SHALL get 404 `showcase_not_found`.

#### Scenario: Add and edit
- **WHEN** an admin adds a site with its texts and picture, then changes its name with no picture
- **THEN** it is the last site on the public page at once, with the new name and the same picture
- **AND** the audit log has `showcase.add` and `showcase.edit`

#### Scenario: A stale page
- **GIVEN** two admins who see the same list
- **WHEN** one removes an entry and the other moves the entries around it
- **THEN** each remaining entry is in the list once, and moving the removed one gets 404

### Requirement: ADM-38 What a showcase entry may hold
An address SHALL be `https`, with a host name that has a dot and no user or password, once in the list (409 `showcase_exists`); the server SHALL never fetch it. A picture SHALL be a PNG, JPEG or WebP by its bytes, never SVG, within `Admin:ShowcasePictureMaxKb` and `Admin:ShowcasePictureMaxSide`. No text SHALL be empty; a name is at most `Admin:ShowcaseNameMaxLength`, every other text and the address `Admin:ShowcaseTextMaxLength` characters.

#### Scenario: Not a picture
- **WHEN** an admin sends an SVG, a text named .png, a picture over a limit or a header with no size
- **THEN** the answer is 400 `bad_picture` and nothing changes

#### Scenario: Not an https address
- **WHEN** the address is `http:`, `javascript:`, `data:`, has a user name or no host name with a dot
- **THEN** the answer is 400 `bad_site_address`

#### Scenario: A text over its limit
- **WHEN** a text is empty or longer than its limit
- **THEN** the answer is 400 `bad_showcase_text`

### Requirement: ADM-39 The admin's order of the showcase bots
`GET /api/admin/showcase/listed` SHALL give the sites and games, and every listed bot in the public order, suspended ones marked. `POST /api/admin/showcase/bots/{bot id}/move` with `{"up": true|false}` SHALL change places with the listed neighbour of that moment and write `showcase.move` to the audit log. Removing a bot is the refusal of ADM-13, so its builder sees `refused`.

#### Scenario: Move
- **GIVEN** listed bots A, B and C
- **WHEN** the admin moves C up twice
- **THEN** the public order is C, A, B, and one more up changes nothing

### Requirement: ADM-40 Adding the admin's own bot to the showcase
`POST /api/admin/showcase/bots` with a bot id, description and category SHALL list a bot at the end at once and write `showcase.add` to the audit log, only when the admin owns it and it is public, not suspended, not deleted and not listed; else 404 `bot_not_found`. `GET /api/admin/showcase/listed` SHALL name these bots. A bot of another builder enters only through ADM-13.

#### Scenario: Another builder's bot
- **WHEN** the admin adds a public bot of another user by its id
- **THEN** the answer is 404 `bot_not_found` and the bot is not listed

#### Scenario: Own bot
- **WHEN** the admin adds their own public bot
- **THEN** it is the last bot of the public list, with no request to approve

### Requirement: ADM-41 A showcase picture for each language
A site or game SHALL have one picture for both languages, or one for Persian and one for English. In both lists each language SHALL hold the address of its picture, else of the other one; `pictures` SHALL name the present ones (`both`, or `fa` and `en`). A change SHALL send in `pictures` new bytes (`data`, ADM-38) or a present one (`keep`) for each one it wants; one it does not name is gone. No picture at all SHALL get 400 `bad_picture`.

#### Scenario: Two pictures
- **WHEN** an admin saves a Persian and an English picture
- **THEN** the Persian texts have the address of the first and the English texts that of the second

#### Scenario: One is missing
- **WHEN** an admin saves only an English picture for "each language"
- **THEN** both languages have the address of the English picture, and `pictures` is `en`

#### Scenario: Back to one
- **GIVEN** an entry with two pictures
- **WHEN** the admin saves `both` with `keep` of the English one
- **THEN** both languages show it and the Persian one is gone

#### Scenario: The entries that were there
- **GIVEN** Levelwise and Valorians with the picture they came with
- **WHEN** the server is updated
- **THEN** they have an English picture beside the Persian one, and Hubertus Pilates keeps one for both
- **AND** an entry whose picture the admin changed, or that was removed, stays as it is

### Requirement: ADM-42 The admin's picture of a showcase bot
`PUT /api/admin/showcase/bots/{bot id}/pictures` SHALL set the showcase picture of a listed bot like ADM-41, within the limits of ADM-38, with a picture text in Persian and in English, and write `showcase.edit` to the audit log. An empty `pictures` SHALL take it away, so the bot's icon shows again. It SHALL never change the bot's own icon. A bot that is not listed SHALL get 404 `showcase_not_found`.

#### Scenario: Set and take away
- **WHEN** the admin sets a picture for a listed bot, then sends none
- **THEN** the public list has the picture in both languages, then none, and the bot's icon is the same all the time

#### Scenario: Refused input
- **WHEN** the picture is an SVG or over a limit, or a picture has no text
- **THEN** the answer is 400 `bad_picture` or `bad_showcase_text` and nothing changes
