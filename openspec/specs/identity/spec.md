# identity Specification

## Purpose
Who the users are, and the little that other services and bots may learn about them.

## Requirements

### Requirement: AUTH-01 Identity owns the users
Identity SHALL keep users in the PostgreSQL schema `identity`. A user has a numeric id that never changes, a phone number or an email address or both, a display name, an optional username and an optional GitHub account id. A phone number SHALL belong to one user only, an email address SHALL belong to one user only (it is stored in lower case), a GitHub account id SHALL belong to one user only, and a username SHALL be unique without regard to letter case.

#### Scenario: Schema after start
- **WHEN** the server has started on an empty database
- **THEN** the table `identity.users` exists

#### Scenario: Same phone number twice
- **GIVEN** a user with phone number `+989121234567`
- **WHEN** a second user with the same number is saved
- **THEN** the save fails

#### Scenario: Same email twice
- **GIVEN** a user with email `sara@example.com`
- **WHEN** a second user with the same email is saved
- **THEN** the save fails

#### Scenario: Same GitHub account twice
- **GIVEN** a user with GitHub account id `42`
- **WHEN** a second user with the same GitHub account id is saved
- **THEN** the save fails

#### Scenario: Same username in another case
- **GIVEN** a user with username `Sara`
- **WHEN** a second user with username `sara` is saved
- **THEN** the save fails

### Requirement: AUTH-02 Other services learn only the public profile
Other services SHALL read a user only through the contract `IUserDirectory`, which gives the user's id, display name and username, what the user may do (admin, builder, suspended), and the ids of the admins (SITE-25). The contract SHALL NOT carry the phone number. Only the Admin service SHALL use `IUserAdmin`, which carries it for legal complaints (ADM-11). Only the Notification service SHALL use `IUserPhones`, which gives one user's phone for a notice SMS (NTF-13).

#### Scenario: Known user
- **WHEN** a service asks for an existing user
- **THEN** it gets the id, display name and username

#### Scenario: Unknown user
- **WHEN** a service asks for a user id that does not exist
- **THEN** it gets nothing

#### Scenario: No phone in the contract
- **WHEN** the types of `Dalan.Identity.Contracts` other than `IUserAdmin`, `AdminUser` and `IUserPhones` are inspected
- **THEN** none has a member with "phone" in its name

#### Scenario: Admin ids
- **GIVEN** `Identity:AdminPhones` lists the phone of one user
- **WHEN** a service asks for the admins
- **THEN** it gets that user's id and no other

### Requirement: AUTH-03 Session cookie
A login SHALL give the browser a cookie named `__Host-dalan_session` with the flags `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/` and a `Max-Age` equal to the token lifetime. Its value SHALL be a JWT signed with ES256 that carries the user id and expires after `Identity:AccessTokenMinutes` (start 15). A missing, expired, changed or wrongly signed token SHALL NOT be accepted.

#### Scenario: Cookie flags
- **WHEN** a user logs in
- **THEN** the response sets `__Host-dalan_session` with `HttpOnly`, `Secure`, `SameSite=Strict` and `Path=/`

#### Scenario: Token is ES256
- **WHEN** a user logs in
- **THEN** the cookie value is a JWT whose header says `ES256` and whose `sub` is the user id

#### Scenario: Expired
- **GIVEN** a logged-in user whose refresh cookie is gone
- **WHEN** the lifetime passes and the user calls `GET /api/me`
- **THEN** the response is 401 `unauthorized`

#### Scenario: Changed token
- **WHEN** a call carries a session cookie whose user id was changed
- **THEN** the response is 401 `unauthorized`

### Requirement: AUTH-04 Who am I
`GET /api/me` SHALL return the `id`, `name`, `username`, `email`, `has_password` and `has_phone` of the logged-in user, and never the phone number or the password hash. Without a session it SHALL answer 401 `unauthorized`.

#### Scenario: Logged in
- **WHEN** a logged-in user calls `GET /api/me`
- **THEN** the response is 200 with the user's id and name, and the body does not contain the phone number

#### Scenario: Not logged in
- **WHEN** a call to `GET /api/me` has no session cookie
- **THEN** the response is 401 `unauthorized`

#### Scenario: Has a password
- **GIVEN** a user who set a password
- **WHEN** the user calls `GET /api/me`
- **THEN** `has_password` is true, and the body holds no hash

#### Scenario: Email user
- **GIVEN** a user who logged in by email code and has no phone
- **WHEN** the user calls `GET /api/me`
- **THEN** `email` is the address and `has_phone` is false

### Requirement: AUTH-05 Logout
`POST /api/logout` SHALL remove the session cookie and the refresh cookie from the browser and SHALL end this device's session on the server, so its refresh token stops working. Other devices of the user stay logged in.

#### Scenario: Log out
- **GIVEN** a logged-in user
- **WHEN** the user calls `POST /api/logout` and then `GET /api/me`
- **THEN** the second response is 401

#### Scenario: Refresh token is dead after logout
- **GIVEN** a user who kept a copy of the refresh token and logged out
- **WHEN** the copy is sent to `POST /api/auth/refresh`
- **THEN** the response is 401 `unauthorized`

#### Scenario: Other device stays
- **GIVEN** a user logged in on two devices
- **WHEN** the first device logs out
- **THEN** the second device can still refresh

### Requirement: AUTH-06 Development login is only for development
`POST /api/dev/login` with `phone` (an Iranian mobile number like `09121234567`) and `name` SHALL find or create the user with that number and start a session, with no SMS. It SHALL exist only when the setting `Identity:DevLogin` is on (it is off by default) and the server runs in the Development environment. With the setting on in any other environment the server SHALL refuse to start.

#### Scenario: Setting is off
- **WHEN** `Identity:DevLogin` is off and a client calls `POST /api/dev/login`
- **THEN** the response is 404

#### Scenario: Setting is on outside Development
- **WHEN** the server starts in the Production environment with `Identity:DevLogin` on
- **THEN** it does not start, and the error says why

#### Scenario: New number
- **GIVEN** development login is on
- **WHEN** a client posts `{"phone":"09121234567","name":"Sara"}`
- **THEN** a user with phone `+989121234567` and name "Sara" exists and the response sets the session cookie

#### Scenario: Same number again
- **GIVEN** a user logged in with a number
- **WHEN** a client logs in with the same number again
- **THEN** the same user id is used and no second user is stored

#### Scenario: Not a mobile number
- **WHEN** a client posts a phone that is not an Iranian mobile number, or no name
- **THEN** the response is 400 with error code `bad_request`

### Requirement: AUTH-07 Signing key comes from settings
The key that signs sessions SHALL come from the secret setting `Identity:SigningKey` (a P-256 private key, PKCS#8, base64). Without it the server SHALL make a temporary key at start and log a warning; sessions then end when the server restarts.

#### Scenario: Same key, two servers
- **GIVEN** two server instances with the same `Identity:SigningKey`
- **WHEN** a session made by the first is sent to the second
- **THEN** it is accepted

#### Scenario: No key
- **GIVEN** two server instances without `Identity:SigningKey`
- **WHEN** a session made by the first is sent to the second
- **THEN** the response is 401

### Requirement: AUTH-08 Refresh cookie
Every login (SMS code, password, development) SHALL also set a cookie named `__Host-dalan_refresh` with the flags `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/` and a `Max-Age` of `Identity:RefreshTokenDays` (start 30). Its value SHALL be a random token of at least 256 bits. The server SHALL store only a SHA-256 hash of it, in `identity.sessions`, one row per logged-in device.

#### Scenario: Cookie flags
- **WHEN** a user logs in
- **THEN** the response sets `__Host-dalan_refresh` with `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/` and `Max-Age` of 30 days

#### Scenario: Stored hashed
- **WHEN** a user logs in
- **THEN** `identity.sessions` has one row for the user, and the token itself is in no column

### Requirement: AUTH-09 Refresh replaces the token
`POST /api/auth/refresh` with a valid refresh cookie SHALL set a new session cookie and a new refresh cookie, and the old refresh token SHALL stop working. The new refresh token lives `Identity:RefreshTokenDays` from that moment. A missing, unknown or expired refresh token, or one of a user that no longer exists, SHALL get 401 `unauthorized`.

#### Scenario: Session goes on after the access token ends
- **GIVEN** a logged-in user whose access token has expired
- **WHEN** the browser calls `POST /api/auth/refresh` and then `GET /api/me`
- **THEN** both succeed and the user id is the same

#### Scenario: Token is replaced
- **WHEN** a refresh succeeds
- **THEN** the refresh cookie has a new value and the database row holds the hash of the new one

#### Scenario: No cookie
- **WHEN** `POST /api/auth/refresh` is called without a refresh cookie
- **THEN** the response is 401 `unauthorized`

#### Scenario: Expired
- **GIVEN** a logged-in user
- **WHEN** `Identity:RefreshTokenDays` pass with no refresh, and then the browser calls `POST /api/auth/refresh`
- **THEN** the response is 401 `unauthorized`

#### Scenario: Each refresh adds life
- **GIVEN** a user who refreshed on day 20
- **WHEN** the browser refreshes again on day 45
- **THEN** it succeeds

### Requirement: AUTH-10 Reuse of an old refresh token ends that session
When a refresh token that was already replaced is sent again later than `Identity:RefreshReuseGraceSeconds` (start 10) after it was replaced, the server SHALL delete that device's session, so the newest token stops working too, and SHALL answer 401. Inside the grace time the server SHALL answer 401 and keep the session, because two tabs can refresh at the same moment.

#### Scenario: Stolen token used later
- **GIVEN** a refresh token A that was replaced by B more than the grace time ago
- **WHEN** A is sent to `POST /api/auth/refresh`
- **THEN** the response is 401, and a refresh with B is 401 too

#### Scenario: Two tabs at the same moment
- **GIVEN** a refresh token A that was replaced by B a moment ago
- **WHEN** A is sent again inside the grace time
- **THEN** the response is 401, and a refresh with B still succeeds

#### Scenario: Other devices are not touched
- **GIVEN** a user with sessions on two devices
- **WHEN** an old token of the first device is reused after the grace time
- **THEN** the second device can still refresh

### Requirement: AUTH-11 Ask for an SMS code
`POST /api/auth/sms` with `phone`, `challenge` and `nonce` (SEC-06) SHALL make a random code of `Identity:SmsCodeDigits` digits (start 6), store only a keyed hash of it, send it through `ISmsSender` (NTF-01), and answer 200 with `expires_in`, `retry_in` and `code_digits`, the same for a known and an unknown number. A phone that is not an Iranian mobile number SHALL get 400 `bad_phone`. A failed send SHALL get 503 `sms_unavailable` and SHALL NOT count toward any limit.

#### Scenario: Code is sent
- **WHEN** a client asks a code for `09121234567` with a valid proof
- **THEN** one SMS with a 6-digit code goes to `+989121234567` and the response is 200 with `expires_in` 120 and `retry_in` 60

#### Scenario: Code is not stored in clear
- **WHEN** a code was sent
- **THEN** no column of `identity.sms_codes` holds the code

#### Scenario: Not a mobile number
- **WHEN** a client asks a code for `02112345678`
- **THEN** the response is 400 `bad_phone` and no SMS is sent

#### Scenario: Sender fails
- **GIVEN** the SMS sender fails
- **WHEN** a client asks a code
- **THEN** the response is 503 `sms_unavailable`, and a new try right after it is not refused by the limit per minute

### Requirement: AUTH-12 Log in with the SMS code
`POST /api/auth/sms/verify` with `phone` and `code` SHALL log the user of that number in when the code is the newest one sent to the number, is younger than `Identity:SmsCodeSeconds` (start 120), was not used, and had fewer than `Identity:SmsCodeTries` (start 5) wrong tries. Any other case SHALL get 400 `wrong_code`. A number with no user yet SHALL need a `name`: without it the answer SHALL be 400 `name_required` and the code SHALL stay valid; with it a new user SHALL be made.

#### Scenario: Known user
- **GIVEN** a user with the number and a code that was just sent
- **WHEN** the client posts the number and the code
- **THEN** the response is 200 with the user's profile and sets both cookies

#### Scenario: Wrong code
- **WHEN** the client posts a wrong code
- **THEN** the response is 400 `wrong_code` and no cookie is set

#### Scenario: Expired code
- **GIVEN** a code sent more than `Identity:SmsCodeSeconds` ago
- **WHEN** the client posts it
- **THEN** the response is 400 `wrong_code`

#### Scenario: Too many tries
- **GIVEN** 5 wrong tries on a code
- **WHEN** the client posts the right code
- **THEN** the response is 400 `wrong_code`

#### Scenario: Used once
- **GIVEN** a code that logged the user in
- **WHEN** the same code is posted again
- **THEN** the response is 400 `wrong_code`

#### Scenario: Only the newest code
- **GIVEN** two codes were sent to a number
- **WHEN** the client posts the first one
- **THEN** the response is 400 `wrong_code`

#### Scenario: New number without a name
- **GIVEN** a number with no user
- **WHEN** the client posts the right code without a name
- **THEN** the response is 400 `name_required` and no user is made

#### Scenario: New number with a name
- **GIVEN** a number with no user, and the answer `name_required`
- **WHEN** the client posts the same code again with the name "Sara"
- **THEN** a user "Sara" with that number exists and the response sets both cookies

#### Scenario: Known user keeps the name
- **GIVEN** a user named "Sara"
- **WHEN** the user logs in by code and the call carries the name "Other"
- **THEN** the user's name is still "Sara"

### Requirement: AUTH-13 Set a password
`POST /api/account/password` with `password` SHALL store an Argon2id hash (PHC text, own salt and cost) and answer 204. A password shorter than `Identity:PasswordMinLength` (start 8) or longer than `Identity:PasswordMaxLength` (start 128) SHALL get 400 `weak_password`. When the user has a password and the session did not start with an SMS or email code, the right `current_password` is needed, else 403 `wrong_password`. A change SHALL end every other session of the user.

#### Scenario: First password
- **GIVEN** a logged-in user with no password
- **WHEN** the user posts a password of 8 characters
- **THEN** the response is 204 and `identity.users.password_hash` starts with `$argon2id$`

#### Scenario: Too short
- **WHEN** the user posts a password of 7 characters
- **THEN** the response is 400 `weak_password`

#### Scenario: Change needs the current password
- **GIVEN** a user logged in by password
- **WHEN** the user posts a new password without `current_password`, or with a wrong one
- **THEN** the response is 403 `wrong_password` and the old password still works

#### Scenario: Change with the current password
- **GIVEN** a user logged in by password
- **WHEN** the user posts a new password with the right `current_password`
- **THEN** the response is 204 and only the new password works

#### Scenario: Forgot the password
- **GIVEN** a user with a password, logged in by SMS code
- **WHEN** the user posts a new password without `current_password`
- **THEN** the response is 204

#### Scenario: Forgot the password, email user
- **GIVEN** a user with a password, logged in by email code
- **WHEN** the user posts a new password without `current_password`
- **THEN** the response is 204

#### Scenario: Other devices are logged out
- **GIVEN** a user logged in on two devices
- **WHEN** the first device changes the password
- **THEN** the first device stays logged in and a refresh on the second device is 401

#### Scenario: Not logged in
- **WHEN** the call has no session
- **THEN** the response is 401 `unauthorized`

### Requirement: AUTH-14 Log in with a password
`POST /api/auth/password` with `login` (the phone number, the email address or the username) and `password` SHALL log the user in (AUTH-03, AUTH-08) when the password is right. An unknown login, a user with no password and a wrong password SHALL all get the same answer: 401 `wrong_login`.

#### Scenario: By phone
- **GIVEN** a user with phone `+989121234567` and a password
- **WHEN** the client posts `{"login":"09121234567","password":"<right>"}`
- **THEN** the response is 200 with the user's profile and sets both cookies

#### Scenario: By email, any letter case
- **GIVEN** a user with email `sara@example.com` and a password
- **WHEN** the client posts the login `Sara@Example.com` with the right password
- **THEN** the response is 200

#### Scenario: By username, any letter case
- **GIVEN** a user with username `Sara_1` and a password
- **WHEN** the client posts the login `sara_1` with the right password
- **THEN** the response is 200

#### Scenario: Wrong password
- **WHEN** the client posts a wrong password
- **THEN** the response is 401 `wrong_login` and no cookie is set

#### Scenario: Unknown login and no password look the same
- **WHEN** the client posts an unknown login, or the login of a user who never set a password
- **THEN** the response is 401 `wrong_login`

### Requirement: AUTH-15 Set a username
`POST /api/account/username` with `username` SHALL set the user's username and answer 200 with the profile. A username SHALL be 5 to 32 characters of `a-z`, `A-Z`, `0-9` and `_`, and start with a letter; anything else SHALL get 400 `bad_username`. A username another user has, in any letter case, SHALL get 409 `username_taken`.

#### Scenario: Set
- **WHEN** a logged-in user posts the username `Sara_1`
- **THEN** the response is 200 and `GET /api/me` shows `Sara_1`

#### Scenario: Bad shape
- **WHEN** the user posts `ab`, `1sara`, or `sara!`
- **THEN** the response is 400 `bad_username`

#### Scenario: Taken
- **GIVEN** another user has the username `Sara_1`
- **WHEN** the user posts `sara_1`
- **THEN** the response is 409 `username_taken`

### Requirement: AUTH-16 Login settings for the client
`GET /api/auth/settings` SHALL need no session and SHALL return `dev_login`, `email_login` (NTF-10), `github_login` (AUTH-27), `password_min_length`, `name_max_length` and `next_seconds` (the longer of `Identity:GitHub:StateSeconds` and `Identity:Google:StateSeconds`, CLI-186), so the client hard-codes none of them.

#### Scenario: Read
- **WHEN** a client with no session calls `GET /api/auth/settings`
- **THEN** the response is 200 with `dev_login`, `email_login`, `github_login`, `password_min_length` 8, `name_max_length` 64 and `next_seconds` 600

#### Scenario: GitHub on
- **GIVEN** `Identity:GitHub:ClientId` and `Identity:GitHub:ClientSecret` are set
- **WHEN** a client calls `GET /api/auth/settings`
- **THEN** `github_login` is true; with either one empty it is false

### Requirement: AUTH-17 Security events are logged
The server SHALL write a log line for each login, failed login, sent SMS or email code, refused SMS or email code, reuse of an old refresh token, password change and added phone, with the event name and the user id when it is known. No log line SHALL hold a login code, a password, a token, a whole phone number or a whole email address. The only exceptions are the `log` senders (NTF-01, NTF-10), which exist for tests.

#### Scenario: Login is logged
- **WHEN** a user logs in by SMS code
- **THEN** the log has a line with the event `login` and the user id

#### Scenario: Failed login is logged
- **WHEN** a client posts a wrong password
- **THEN** the log has a line with the event `login_failed`

#### Scenario: No secret in the log
- **WHEN** a user asks a code, logs in with it and sets a password
- **THEN** no log line holds the code, the password or the whole phone number

#### Scenario: No email in the log
- **WHEN** a user asks an email code and logs in with it, with a real email sender
- **THEN** no log line holds the code or the whole email address

### Requirement: AUTH-18 Admins
A user SHALL be an admin when the user's phone number is in `Identity:AdminPhones` (comma separated, any Iranian form). The setting SHALL be read from the file or environment only (never from the panel). `GET /api/me` SHALL say `admin: true|false`. A change of the setting takes effect at once for the admin door.

#### Scenario: Admin phone
- **GIVEN** `Identity:AdminPhones` is `09121234567`
- **WHEN** the user with phone `+989121234567` calls `GET /api/me`
- **THEN** the answer has `admin` true

#### Scenario: Other user
- **WHEN** another user calls `GET /api/me`
- **THEN** the answer has `admin` false

### Requirement: AUTH-19 Builder request
`POST /api/account/builder` SHALL set the builder state: with `Identity:AutoBuilder` on, `none` and `requested` to `approved`, `refused` stays (AUTH-39); off, `none` and `refused` to `requested`; `approved` stays. It answers the profile. No phone (level 1): 403 `phone_required`, nothing changes. `GET /api/me` SHALL say `builder`: `none`, `requested`, `approved` or `refused`. An admin's approval sets `approved`, a refusal `refused`. Admins SHALL count as builders.

#### Scenario: Ask
- **GIVEN** `Identity:AutoBuilder` is off
- **WHEN** a user asks to become a builder
- **THEN** `GET /api/me` says `builder` `requested`

#### Scenario: Ask with auto builder
- **GIVEN** `Identity:AutoBuilder` is on and a user with a phone in state `none`
- **WHEN** the user asks to become a builder
- **THEN** `GET /api/me` says `builder` `approved`

#### Scenario: No phone
- **GIVEN** a user who logged in by email and has no phone
- **WHEN** the user asks to become a builder
- **THEN** the answer is 403 `phone_required` and `builder` stays `none`

#### Scenario: Approved
- **GIVEN** a user asked
- **WHEN** an admin approves
- **THEN** `GET /api/me` says `builder` `approved`, and the user can create a bot at once (REL-36)

#### Scenario: Refused
- **GIVEN** a user asked
- **WHEN** an admin refuses
- **THEN** `GET /api/me` says `builder` `refused`; with `Identity:AutoBuilder` off a new request waits for the admin, with it on the state stays `refused`

### Requirement: AUTH-20 Suspended user
When an admin suspends a user, the server SHALL delete all of the user's sessions, SHALL refuse every call with the user's session token at once with 401 `unauthorized` (even before the token expires), SHALL close the user's live streams (LIVE-01), and SHALL answer SMS and password login of that user with 403 `suspended` without sending an SMS. After unsuspend the user SHALL be able to log in again.

#### Scenario: Session stops at once
- **GIVEN** a logged-in user
- **WHEN** an admin suspends the user
- **THEN** the user's next `GET /api/me` and `POST /api/auth/refresh` get 401

#### Scenario: Live stream closes
- **GIVEN** a user has an open `GET /api/events`
- **WHEN** an admin suspends the user
- **THEN** the stream ends

#### Scenario: No login, no SMS
- **GIVEN** a suspended user
- **WHEN** someone asks a login code for the user's phone, or logs in with the user's password
- **THEN** the answer is 403 `suspended` and no SMS is sent

#### Scenario: Unsuspend
- **GIVEN** a suspended user
- **WHEN** an admin unsuspends the user
- **THEN** the user can log in with the password again

### Requirement: AUTH-21 Make an access key
With a session, `POST /api/account/keys` with a `name` of 1 to 64 characters SHALL answer 201 with `id`, `name`, `key`, `created_at` and `expires_at`, else 400 `bad_request`. The key SHALL be `dalan_` and 43 base64url characters, shown only here; only its SHA-256 hash is stored. It expires after `Identity:AccessKeyDays` (start 90) days. At most `Identity:MaxAccessKeys` (start 10) per user, else 409 `key_limit`. The audit log gets `key.create`.

#### Scenario: Make a key
- **WHEN** a logged-in user makes a key named `laptop`
- **THEN** the answer is 201 with a key that matches `^dalan_[A-Za-z0-9_-]{43}$`, `expires_at` 90 days from now, and the audit log has `key.create`

#### Scenario: Only the hash is stored
- **WHEN** a key is made
- **THEN** no column of `identity.access_keys` contains the key, and the list shows the name but not the key

#### Scenario: Too many keys
- **GIVEN** `Identity:MaxAccessKeys` is 1 and the user has one key
- **WHEN** the user makes another
- **THEN** the answer is 409 `key_limit`

### Requirement: AUTH-23 List and delete access keys
With a session, `GET /api/account/keys` SHALL list the user's keys (`id`, `name`, `created_at`, `expires_at`) without the key. `DELETE /api/account/keys/{id}` SHALL delete one of the user's keys, else 404 `key_not_found`; the audit log gets `key.delete`. The three key calls SHALL NOT accept an access key.

#### Scenario: Delete
- **GIVEN** a user with a key
- **WHEN** the user deletes it
- **THEN** it is not in the list, a call with it gets 401, and the audit log has `key.delete`

#### Scenario: Another user's key
- **WHEN** user B deletes user A's key
- **THEN** the answer is 404 `key_not_found` and the key still works

#### Scenario: A key cannot make keys
- **WHEN** `POST /api/account/keys` is called with only an access key
- **THEN** the answer is 401

### Requirement: AUTH-22 Where an access key works
A call with `Authorization: Bearer <access key>` SHALL be served as the key's user only at the builder calls (`/api/builder/...`) and the MCP door (`/api/mcp`). Any other call with only a key SHALL get 401 `unauthorized`. An unknown, deleted or expired key, or a key of a suspended user, SHALL get 401 `unauthorized`. The session token SHALL be read only from its cookie, never from the `Authorization` header.

#### Scenario: Builder call
- **GIVEN** an approved builder's key
- **WHEN** `GET /api/builder/bots` is called with it
- **THEN** the answer is 200 with the builder's bots

#### Scenario: Not a builder door
- **WHEN** `GET /api/me` or `GET /api/chats` is called with only a key
- **THEN** the answer is 401

#### Scenario: Expired
- **GIVEN** a key made 91 days ago
- **WHEN** it is used
- **THEN** the answer is 401

#### Scenario: Suspended user
- **GIVEN** a builder's key
- **WHEN** an admin suspends the builder
- **THEN** the next call with the key gets 401

#### Scenario: Session token in the header
- **WHEN** a valid session token is sent as `Authorization: Bearer` with no cookie
- **THEN** the answer is 401

### Requirement: AUTH-24 Ask for an email code
`POST /api/auth/email` with `email`, `challenge` and `nonce` (SEC-06) SHALL make a random code of `Identity:EmailCodeDigits` digits (start 6), store only a keyed hash of it, send it through `IEmailSender` (NTF-10), and answer 200 with `expires_in`, `retry_in` and `code_digits`. An address not like `name@host.tld`, or over 254 characters, SHALL get 400 `bad_email`. A failed send SHALL get 503 `email_unavailable` and not count. A suspended user gets 403 `suspended`.

#### Scenario: Code is sent
- **WHEN** a client asks a code for `Sara@Example.com ` with a valid proof
- **THEN** one email with a 6-digit code goes to `sara@example.com` and the response is 200 with `expires_in` 600 and `retry_in` 60

#### Scenario: Code is not stored in clear
- **WHEN** a code was sent
- **THEN** no column of `identity.email_codes` holds the code

#### Scenario: Not an email
- **WHEN** a client asks a code for `sara.example.com`
- **THEN** the response is 400 `bad_email` and no email is sent

#### Scenario: Sender fails
- **GIVEN** the email sender fails
- **WHEN** a client asks a code
- **THEN** the response is 503 `email_unavailable`, and a new try right after it is not refused by the wait

### Requirement: AUTH-25 Log in with the email code
`POST /api/auth/email/verify` with `email` and `code` SHALL log the user of that address in under the rules of AUTH-12, with `Identity:EmailCodeSeconds` (start 600) and `Identity:EmailCodeTries` (start 5); any other case gets 400 `wrong_code`. An address with no user yet SHALL need a `name` (else 400 `name_required`, and the code stays valid); with it a new user with that email and no phone SHALL be made. A suspended user SHALL get 403 `suspended`.

#### Scenario: New address with a name
- **GIVEN** an address with no user, and the answer `name_required`
- **WHEN** the client posts the same code again with the name "Sara"
- **THEN** a user "Sara" with that email and no phone exists and the response sets both cookies

#### Scenario: Known user
- **GIVEN** a user with the address and a code that was just sent
- **WHEN** the client posts the address and the code
- **THEN** the response is 200 with the user's profile

#### Scenario: Wrong code
- **WHEN** the client posts a wrong code
- **THEN** the response is 400 `wrong_code` and no cookie is set

#### Scenario: Expired code
- **GIVEN** a code sent more than `Identity:EmailCodeSeconds` ago
- **WHEN** the client posts it
- **THEN** the response is 400 `wrong_code`

#### Scenario: Used once
- **GIVEN** a code that logged the user in
- **WHEN** the same code is posted again
- **THEN** the response is 400 `wrong_code`

### Requirement: AUTH-26 Add a phone number (level 2)
With a session, `POST /api/account/phone` with `phone` and `code` SHALL check the SMS code (asked with `POST /api/auth/sms`, rules of AUTH-12). A right code SHALL save a free phone on the user (200 with the profile, `has_phone` true), or make a pending merge (AUTH-31, 409 `merge_needed`) for a phone of another account. A wrong code SHALL get 400 `wrong_code`; a user who has a phone, 409 `has_phone`. No access key.

#### Scenario: Add a phone
- **GIVEN** an email user with no phone, and an SMS code sent to `09121234567`
- **WHEN** the user posts the number and the code
- **THEN** the answer is 200 with `has_phone` true, and the user can now log in by SMS code with that number

#### Scenario: Wrong code
- **WHEN** the user posts a wrong code
- **THEN** the answer is 400 `wrong_code` and the user still has no phone

#### Scenario: Phone of another user
- **GIVEN** another account has the number
- **WHEN** the user posts the number and the right code
- **THEN** the answer is 409 `merge_needed`, a pending merge exists, and nothing else has changed

#### Scenario: Already has a phone
- **GIVEN** a user with a phone
- **WHEN** the user posts another number and its right code
- **THEN** the answer is 409 `has_phone`

### Requirement: AUTH-27 Start the GitHub login
When GitHub login is on (AUTH-16), `GET /api/auth/github` SHALL set the cookie `__Host-dalan_github` (`HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, `Max-Age` `Identity:GitHub:StateSeconds`, start 600) to a new random state of 256 bits, and answer 302 to `<Identity:GitHub:WebUrl>/login/oauth/authorize` with `client_id`, `redirect_uri` (`Identity:GitHub:CallbackUrl`), `scope=user:email` and the same `state`. When GitHub login is off it SHALL answer 404.

#### Scenario: Go to GitHub
- **WHEN** a browser opens `/api/auth/github`
- **THEN** the answer is 302 to GitHub's authorize address with the client id, the callback URL, scope `user:email` and a state equal to the new cookie

#### Scenario: Off
- **GIVEN** no GitHub client id is set
- **WHEN** a browser opens `/api/auth/github`
- **THEN** the answer is 404

### Requirement: AUTH-28 Come back from GitHub
`GET /api/auth/github/callback` with `code` and the right `state` (AUTH-29) SHALL read the GitHub user and its primary verified email, and log in (AUTH-03) the user with that GitHub id; else the user with that email, saving the GitHub id on it; else a new user with that email, GitHub id and GitHub name (or login), and no phone. It SHALL record the caller in the access log (ADM-01) and answer 302 to `/`. The GitHub token SHALL NOT be stored.

#### Scenario: New user
- **GIVEN** a GitHub account 42 named "Sara Rad" with the primary verified email `Sara@Example.com`, and no Dalan user with it
- **WHEN** the browser comes back with a code and the right state
- **THEN** the answer is 302 to `/` with both session cookies, and a user "Sara Rad" with email `sara@example.com`, GitHub id 42 and no phone exists

#### Scenario: Same email as an email user
- **GIVEN** a user who logged in by email code with `sara@example.com`
- **WHEN** GitHub account 42 with that verified email comes back
- **THEN** that same user is logged in and now has GitHub id 42

#### Scenario: Known GitHub account
- **GIVEN** a user with GitHub id 42, and GitHub now says the email is `new@example.com`
- **WHEN** GitHub account 42 comes back
- **THEN** that same user is logged in and no new user is made

#### Scenario: Access log
- **WHEN** GitHub account 42 logs in from `203.0.113.7` port `51000`
- **THEN** the access log has a row for that user with `203.0.113.7` and `51000`

### Requirement: AUTH-29 GitHub login failures
The callback SHALL delete the state cookie on every call. Each failure SHALL answer 302 to `/?login_error=<code>` and set no session: `github_state` (no state, or not equal to the cookie), `github_denied` (the person said no at GitHub), `github_no_email` (no primary verified email), `github_unavailable` (no answer after `Identity:GitHub:Tries` tries, start 3, of `Identity:GitHub:TimeoutSeconds` each, start 10, or the code was refused), `suspended`.

#### Scenario: Wrong state
- **WHEN** the browser comes back with a state that is not the cookie's, or with no cookie
- **THEN** the answer is 302 to `/?login_error=github_state`, GitHub is not called and no session cookie is set

#### Scenario: Person said no
- **WHEN** the browser comes back with `error=access_denied`
- **THEN** the answer is 302 to `/?login_error=github_denied`

#### Scenario: No verified email
- **GIVEN** a GitHub account whose emails are not verified
- **WHEN** it comes back
- **THEN** the answer is 302 to `/?login_error=github_no_email` and no user is made

#### Scenario: GitHub cannot be reached
- **GIVEN** GitHub does not answer (international links are cut)
- **WHEN** the browser comes back
- **THEN** the answer is 302 to `/?login_error=github_unavailable`

#### Scenario: Suspended
- **GIVEN** the user of GitHub account 42 is suspended
- **WHEN** it comes back
- **THEN** the answer is 302 to `/?login_error=suspended` and no session cookie is set

#### Scenario: The link stalls once
- **GIVEN** the first call to GitHub gets no answer and the next one does
- **WHEN** the browser comes back
- **THEN** the user is logged in

#### Scenario: GitHub answers with an error
- **GIVEN** GitHub refuses the code
- **WHEN** the browser comes back
- **THEN** GitHub is called once for the token and the answer is 302 to `/?login_error=github_unavailable`

### Requirement: AUTH-30 Link an email or GitHub
With a session, `POST /api/account/email` (`email`, `code` from `POST /api/auth/email`) and `GET /api/account/github` (the GitHub login of AUTH-27, whose callback links instead of logging in) SHALL save a free email or GitHub account on the user. One of another account SHALL make a pending merge (AUTH-31). A way the user already has SHALL be refused. No access key.

#### Scenario: Link a free email
- **GIVEN** a phone user with no email, and an email code sent to `sara@example.com`
- **WHEN** the user posts the address and the right code
- **THEN** the answer is 200 and the user can now log in by email code with that address

#### Scenario: Link GitHub
- **GIVEN** a phone user with no GitHub id, and GitHub account 42 that no Dalan user has
- **WHEN** the user links GitHub and GitHub comes back
- **THEN** the answer is 302 to `/account`, the user has GitHub id 42, and the session is the same user

#### Scenario: Email of another account
- **GIVEN** another account has `sara@example.com`
- **WHEN** the user posts it with the right code
- **THEN** the answer is 409 `merge_needed` and a pending merge exists

#### Scenario: GitHub of another account
- **GIVEN** another account has GitHub id 42
- **WHEN** the user links GitHub and GitHub account 42 comes back
- **THEN** the answer is 302 to `/account?merge=1` and a pending merge exists

#### Scenario: Already has an email or GitHub
- **GIVEN** a user with an email and a GitHub id
- **WHEN** the user posts another email, or opens `/api/account/github`
- **THEN** the answer is 409 `has_email`, or a redirect to `/account?link_error=has_github`

### Requirement: AUTH-31 Proof first, then the merge question
A pending merge SHALL be made only after the proof that the person owns the other account's way (right SMS code, right email code, or the GitHub callback); without the proof no caller SHALL learn that a way belongs to another account. A session SHALL have at most one pending merge, which ends after `Identity:MergeSeconds` (start 600). `GET /api/account/merge` SHALL show it (404 when none), `POST` SHALL do it and `DELETE` SHALL drop it.

#### Scenario: No proof, no answer
- **GIVEN** another account has `09121234567`
- **WHEN** the user posts the number with a wrong code
- **THEN** the answer is 400 `wrong_code`, the same as for a free number, and no pending merge exists

#### Scenario: The question
- **GIVEN** a pending merge with an account that has 2 bots
- **WHEN** the user asks `GET /api/account/merge`
- **THEN** the answer has the way, which account is kept (AUTH-32), the bots, sites and chats of each side, and any refusal (AUTH-32, AUTH-33)

#### Scenario: A new proof replaces it
- **GIVEN** a pending merge for a phone
- **WHEN** the user proves an email of a third account
- **THEN** the only pending merge is the one for the email

#### Scenario: Cancel
- **WHEN** the user sends `DELETE /api/account/merge`
- **THEN** `GET /api/account/merge` answers 404 and both accounts are unchanged

#### Scenario: Expired
- **GIVEN** a pending merge older than `Identity:MergeSeconds`
- **WHEN** the user posts `/api/account/merge`
- **THEN** the answer is 404 and nothing changes

### Requirement: AUTH-32 The account with products is kept
Products SHALL be bots not deleted, sites, demos and access keys. An admin's account (SEC-14) SHALL always be kept; else, when only one account has products, that account; else (products on both sides or on neither) the current session's. Products SHALL NOT stop a merge: they move to the kept account (AUTH-46).

#### Scenario: The other account has bots
- **GIVEN** Sara's phone account has no products and her email account has a bot
- **WHEN** she merges them
- **THEN** the email account is kept with its bot and gets the phone

#### Scenario: Admin
- **GIVEN** the admin's phone account and an email account of the same person with no products
- **WHEN** the merge is done with the admin's TOTP code (SEC-15)
- **THEN** the admin's account is kept and gets the email; the email account is deleted

#### Scenario: Neither has products
- **WHEN** two accounts with no products are merged
- **THEN** the account of the current session is kept

#### Scenario: Both have products
- **GIVEN** each account has a bot
- **WHEN** the user posts `/api/account/merge`
- **THEN** the answer is 200, the current session's account is kept, and it owns both bots

### Requirement: AUTH-33 Only empty fields are taken
The kept account SHALL take the phone, email, GitHub id, password and username of the other account only where its own is empty, and the higher builder state (`Approved` over `Requested` over `None`). When both accounts have a different phone, a different email or a different GitHub id, the merge SHALL be refused with 409 `merge_conflict` and the field. The display name of the kept account SHALL stay.

#### Scenario: Fields
- **GIVEN** the kept account has a phone and no email, and the other has an email and a password
- **WHEN** the merge is done
- **THEN** the kept account has its phone, the email and the password

#### Scenario: Two emails
- **GIVEN** both accounts have a different email
- **WHEN** the user posts `/api/account/merge`
- **THEN** the answer is 409 `merge_conflict` with field `email` and nothing changes

### Requirement: AUTH-34 After the merge
After a merge the other account SHALL be deleted with its sessions, and the person SHALL be logged in as the kept account (a new session when the kept account is not the current one). The audit log SHALL get `user {from} merged into user {into}` with the way. Rows of the access log (ADM-01) SHALL NOT be changed. A `UserMerged` event SHALL go to the other services (REL-55, AUTH-46). The other account's OAuth codes and tokens SHALL end.

#### Scenario: Logged in as the kept account
- **GIVEN** the current account is merged into the phone account that has bots
- **WHEN** the merge is done
- **THEN** the answer is 200 with new session cookies of the phone account, and the old account and its sessions are gone

#### Scenario: Logs
- **WHEN** user 9 is merged into user 4
- **THEN** the audit log has `user 9 merged into user 4`, and the access log rows of user 9 are unchanged

### Requirement: AUTH-39 A verified phone makes a builder
With `Identity:AutoBuilder` on (start true), every user SHALL be a builder (`approved`) with no request or approval, except `refused` by an admin: bots need no phone (owner, 2026-11-28). Sites need a proven phone (SITE-28). With it off, `POST /api/account/builder` SHALL ask as before, and needs a proven phone (403 `phone_required`).

#### Scenario: New SMS user
- **WHEN** a new user logs in by SMS
- **THEN** `GET /api/me` says `builder` `approved`

#### Scenario: Old states
- **GIVEN** users in the states `none`, `requested` and `refused`
- **WHEN** this change is installed
- **THEN** the first two are `approved`, and the refused one stays `refused`

#### Scenario: Phone added
- **GIVEN** `Identity:AutoBuilder` is on and an email user who is already a builder
- **WHEN** the user adds a phone (AUTH-26)
- **THEN** `GET /api/me` still says `builder` `approved`

#### Scenario: New email user
- **WHEN** a new user logs in by email code
- **THEN** `GET /api/me` says `builder` `approved`, and the user can make a bot

#### Scenario: Refused stays refused
- **GIVEN** `Identity:AutoBuilder` is on and a refused user
- **WHEN** the user logs in by SMS code
- **THEN** `GET /api/me` says `builder` `refused`

#### Scenario: Off
- **GIVEN** `Identity:AutoBuilder` is off
- **WHEN** a new person logs in by SMS code
- **THEN** `GET /api/me` says `builder` `none`

### Requirement: AUTH-37 Second factor
A user with a password, or an admin, SHALL be able to turn on TOTP: `POST /api/account/totp` gives a secret, an `otpauth://` address and its QR as SVG; the first right code turns it on and gives `Identity:RecoveryCodes` one-time recovery codes, shown once and kept hashed. Then a password login SHALL also need a TOTP code or an unused recovery code. Turning it off SHALL need a code. SMS, email and GitHub logins of a common user SHALL NOT ask for it.

#### Scenario: Turn on
- **WHEN** the user sends the first right code
- **THEN** TOTP is on and ten recovery codes come back once

#### Scenario: Password login
- **GIVEN** TOTP is on
- **WHEN** the user logs in with the right password and no code
- **THEN** the answer is `{"totp_required": true, "ticket": ...}` with no session, and `POST /api/auth/totp` with the ticket and a right code makes the session

#### Scenario: Code window
- **WHEN** a code of the step before or after now comes (`Identity:TotpStepSeconds` 30, `Identity:TotpWindowSteps` 1)
- **THEN** it is taken; a code used once is refused the second time

#### Scenario: Recovery code
- **WHEN** the user sends an unused recovery code instead of a TOTP code
- **THEN** the login goes on and that recovery code cannot be used again

#### Scenario: Ticket
- **WHEN** a ticket older than `Identity:TotpTicketMinutes` (5) comes, or a wrong code comes `Identity:TotpMaxTries` (5) times
- **THEN** the answer is 401 and the user logs in again

#### Scenario: Turn off
- **WHEN** a common user sends a right code to `POST /api/account/totp/off`
- **THEN** TOTP is off and the recovery codes are gone

#### Scenario: Guessing the code to turn it off
- **WHEN** wrong codes come to `POST /api/account/totp/off` `Identity:PasswordTries` times in its window
- **THEN** the next try, even with a right code, gets 429 `rate_limited`

#### Scenario: Code step stays
- **WHEN** an admin tries to change `Identity:TotpStepSeconds` in the panel
- **THEN** the answer is 400 `out_of_range`: the phones keep the step of their set-up

### Requirement: AUTH-35 Sessions
With a session, `GET /api/account/sessions` SHALL list the user's live sessions: id, browser and system (from the user agent), address, created, last used, and `current` for the caller's own. `DELETE /api/account/sessions/{id}` SHALL end one; `DELETE /api/account/sessions` SHALL end all but the caller's. An ended session's refresh SHALL fail. Each end SHALL be in the audit log.

#### Scenario: List
- **GIVEN** the user is logged in on a phone and a laptop
- **WHEN** the laptop asks for the list
- **THEN** it has two sessions, and only the laptop's has `current` true

#### Scenario: Log out the others
- **WHEN** the laptop ends all other sessions
- **THEN** the phone's next refresh fails with 401, and the laptop stays logged in

### Requirement: AUTH-36 Delete my account
With a session, `POST /api/account/delete` with the password (or, for a user with no password, a fresh SMS or email code) and the confirm word (one of `Identity:DeleteConfirmWords`) SHALL delete the account: profile, ways to log in, keys and sessions. It SHALL be refused with 409 `owns_things` while the user owns a bot or a site, and with 400 for a wrong proof or word. The access log and the sent-code records SHALL stay for their retention time. The delete SHALL be in the audit log.

#### Scenario: Owns a bot
- **GIVEN** the user owns one bot
- **WHEN** the user asks to delete the account
- **THEN** the answer is 409 `owns_things` and nothing is deleted

#### Scenario: No password
- **GIVEN** a user with no password
- **WHEN** the user asks `POST /api/account/delete/challenge`, solves it and calls `POST /api/account/delete/code`
- **THEN** a code goes to the account's own phone (else its email), and that code with the word deletes the account

#### Scenario: Admin
- **WHEN** an admin asks to delete the account
- **THEN** the answer is 403 `admin_delete`: admins come only from the server's environment

#### Scenario: Deleted
- **GIVEN** the user owns no bot or site
- **WHEN** the user sends the right password and word
- **THEN** the account is gone, its sessions fail, its access log rows stay, and the same phone can sign up again

### Requirement: AUTH-38 Address limits on access keys
An access key MAY have up to `Identity:MaxKeyAddresses` addresses or ranges (IPv4 or IPv6, CIDR). A call with that key from another address SHALL get 403 `key_address_refused`, recorded in the access log. A key with no list SHALL work from any address, as today.

#### Scenario: Set the list
- **WHEN** the owner sends `PUT /api/account/keys/{id}/addresses` with `["80.244.7.0/24", "2a01::1"]`
- **THEN** the key lists them; a bad address gets 400 `bad_address`, more than the limit 400 `too_many_addresses`

#### Scenario: Refused
- **GIVEN** a key limited to `80.244.7.0/24`
- **WHEN** a call with it comes from `5.6.7.8`
- **THEN** the answer is 403 `key_address_refused`, and the access log has the call

### Requirement: AUTH-40 A site's login client
The owner of a site (SITE-16) SHALL turn on "Login with Dalan" for it and get a client id (the site name) and a secret, shown once and kept only as a hash; a new secret SHALL replace the old one. Allowed return addresses SHALL be on the site's own host, `https://<name>.<Sites:Domain>/...`, on an active own domain of the site (AUTH-55), or `http://localhost:<port>/...` for tests. Turning it off, or deleting the site, SHALL end it. Each change SHALL be in the audit log.

#### Scenario: Turn on
- **WHEN** the owner of `shop` turns on Login with Dalan
- **THEN** the answer has client id `shop` and a secret, once; the list shows it on, with no secret

#### Scenario: A foreign return address
- **WHEN** a login asks to return to `https://other.dalans.ir/cb` with client `shop`
- **THEN** it is refused on Dalan's page and nothing goes to that address

### Requirement: AUTH-41 Authorize
`GET /oauth/authorize` with `response_type=code`, `client_id`, `redirect_uri`, `scope` (`openid`, optional `profile` and `email`), `state`, `nonce` and a PKCE `code_challenge` (S256, required) SHALL show Dalan's login when there is no session, then, the first time for that site, a consent screen naming the site and what it gets. On Allow it SHALL return to `redirect_uri` with `code` (one use, `Identity:OAuthCodeSeconds`, start 60) and `state`; on Deny with `error=access_denied`.

#### Scenario: First login on a site
- **GIVEN** Sara is logged in on Dalan and never used `shop`
- **WHEN** `shop` sends her to authorize with `openid profile`
- **THEN** she sees the consent screen with `shop.dalans.ir` and her name; Allow returns her to the site with a code and the same `state`

#### Scenario: No PKCE
- **WHEN** the request has no `code_challenge`
- **THEN** it returns to the site with `error=invalid_request`

### Requirement: AUTH-42 Token, user info and discovery
`POST /oauth/token` (`authorization_code`, the client secret by Basic auth or form, `code_verifier`) SHALL give an ID token (signed JWT, ES256, `iss` the site URL, `aud` the client, `sub`, `nonce`, the agreed claims) and an access token for `GET /oauth/userinfo`, both `Identity:OAuthTokenMinutes` (start 10). `/.well-known/openid-configuration` and its JWKS SHALL describe it. A wrong secret, verifier or used code: 400 `invalid_grant`.

#### Scenario: Code for tokens
- **GIVEN** a code from AUTH-41
- **WHEN** the site sends it with its secret and verifier
- **THEN** the answer has an ID token whose signature checks with the JWKS key and whose `aud` is `shop`

#### Scenario: Code used twice
- **WHEN** the same code is sent again
- **THEN** the answer is 400 `invalid_grant`

### Requirement: AUTH-43 What a site may know
A site SHALL NOT get the phone number. Its `sub` SHALL be a stable id made for that site, so two sites cannot match their users. `name` and `preferred_username` come with `profile`; `email` and `email_verified` only with `email` and when the user ticked it on the consent screen. "Login and security" SHALL list the sites the user allowed; removing one SHALL make the next login ask again. Every authorize and token call SHALL be in the access log.

#### Scenario: Two sites
- **WHEN** Sara logs in on `shop` and on `blog`
- **THEN** the two `sub` values differ, and neither site gets her phone

#### Scenario: Email not ticked
- **GIVEN** `shop` asks for `email` and Sara leaves it unticked
- **WHEN** the site reads the ID token and userinfo
- **THEN** there is no `email`

### Requirement: AUTH-44 Trust this device
`POST /api/auth/totp` with `"trust": true` and a right code SHALL also set the cookie `__Host-dalan_trusted` (HttpOnly, Secure, SameSite Lax, Path `/`, lasting `Identity:TrustedDeviceDays`) with 256 random bits; only its SHA-256 SHALL be kept, with the user and an end time. A later login of the same user that would ask for the code (AUTH-37, SEC-15) SHALL make the session at once when this browser sends a live trusted token of that user. `Identity:TrustedDeviceDays` 0 SHALL turn trust off.

#### Scenario: Trust
- **GIVEN** TOTP is on
- **WHEN** the user finishes a password login with a right code and `trust` true, then logs in with the password again on that browser
- **THEN** the first answer sets `__Host-dalan_trusted` (HttpOnly, Secure, SameSite Lax), the table has only its hash, and the second login makes the session with no `totp_required`

#### Scenario: Not trusted
- **WHEN** the code is sent without `trust`, or another browser logs in, or another user sends the token
- **THEN** no trusted cookie is set, and the login asks for the code

#### Scenario: Ends
- **WHEN** the token is older than `Identity:TrustedDeviceDays` (30)
- **THEN** the login asks for the code

#### Scenario: Off
- **GIVEN** `Identity:TrustedDeviceDays` is 0
- **WHEN** a code comes with `trust` true
- **THEN** no trusted cookie is set

### Requirement: AUTH-45 Trusted devices
`GET /api/account/trusted-devices` SHALL list the user's live trusted browsers (id, browser, system, address, created, ends, `current`); `DELETE /api/account/trusted-devices/{id}` SHALL forget one and `DELETE /api/account/trusted-devices` all, each in the audit log. Turning the second factor on or off SHALL forget all; setting the password and "Log out other devices" SHALL forget all but this browser's.

#### Scenario: Forget
- **GIVEN** two trusted browsers
- **WHEN** the user lists them, then forgets the other one
- **THEN** the list has two with `current` true for the caller's; after the forget, that browser's login asks for the code

#### Scenario: Password or second factor changes
- **WHEN** the user sets the password, or turns the second factor off and on again
- **THEN** other browsers' trust is gone; after the second factor changes, this browser's too

### Requirement: AUTH-46 Everything moves to the kept account
A merge SHALL move every owned row of the other account to the kept one: bots with their tokens, sites, demos, access keys, OAuth apps and consents, chats, files and notices. Identity SHALL move its rows in the merge transaction; each other service in one transaction of its own on `UserMerged`, called again until done. No token SHALL name a user. The other account's id SHALL never be given again; `identity.merges` keeps where it went.

#### Scenario: Both have products
- **GIVEN** the current account has a bot, and the other account has a bot, a site, an access key and an OAuth app
- **WHEN** the merge is done
- **THEN** the current account owns both bots, the site, the key and the app, and the other bot's old token still works

#### Scenario: An admin is kept
- **GIVEN** the admin's account and another account of the same person with a bot
- **WHEN** the merge is done with the admin's code (SEC-15)
- **THEN** the admin's account is kept and owns the bot

#### Scenario: The old id is closed
- **GIVEN** user 9 was merged into user 4
- **WHEN** a new account is made
- **THEN** its id is larger than 9, and `identity.merges` has 9 into 4

### Requirement: AUTH-47 Name and national id
With a session, `PUT /api/account/profile` with `first_name`, `last_name` and `national_id` SHALL save them. A name SHALL have 1 to `Identity:MaxPersonNameLength` (start 50) characters; a national id SHALL be 10 digits with a right Iranian check digit (Persian digits are read too), else 400 `bad_person_name` or `bad_national_id`. An empty field SHALL clear it. `GET /api/me` SHALL show them. A bot SHALL never get the national id or the last name.

#### Scenario: Save
- **WHEN** the user sends first name `سارا`, last name `رضایی` and national id `۰۰۱۲۳۴۵۶۷۹`
- **THEN** `GET /api/me` has them, the national id as `0012345679`

#### Scenario: Bad national id
- **WHEN** the user sends `1234567890`
- **THEN** the answer is 400 `bad_national_id` and nothing changes

### Requirement: AUTH-48 Proven and unproven phone and email
`phone` and `email` SHALL hold only proven values, with `phone_verified_at` and `email_verified_at`. A value written but not proven SHALL be kept in `unverified_phone` or `unverified_email`: not unique, never a way to log in, never sent anything but its proof. Proving it SHALL move it to `phone` or `email` (or make a pending merge, AUTH-31). `GET /api/me` SHALL say `phone_verified`, `email_verified`, `unverified_phone` and `unverified_email`. Values from before this change are proven.

#### Scenario: Before this change
- **GIVEN** a user who logged in by SMS before this change
- **WHEN** the change is installed
- **THEN** `GET /api/me` says `phone_verified` true

#### Scenario: Not a way to log in
- **GIVEN** user A has `sara@example.com` only as `unverified_email`
- **WHEN** someone logs in by email code with `sara@example.com`
- **THEN** that login does not reach user A

### Requirement: AUTH-49 An email is proven by a link
With a session, `POST /api/account/email` with only `email` SHALL keep it as `unverified_email` and send one email with a link to `/verify-email?token=` (256 random bits, only the hash kept, live `Identity:EmailLinkHours`, start 48), within the email code limits. `POST /api/auth/email/link` with `token` SHALL prove it: free, it becomes the email; of another account, a pending merge in a session of this user (else 409 `log_in_to_merge`). Used or old: 400 `bad_link`.

#### Scenario: Prove
- **GIVEN** the user asked for a link to `sara@example.com`
- **WHEN** the link is opened
- **THEN** `GET /api/me` says `email` `sara@example.com` and `email_verified` true

#### Scenario: Old link
- **WHEN** a link older than `Identity:EmailLinkHours` is opened
- **THEN** the answer is 400 `bad_link` and the email stays unproven

### Requirement: AUTH-50 National id check hook
Identity SHALL ask `IIdentityCheck` whether a national id belongs to the owner of a phone: `match`, `no_match` or `unknown`. The built-in check SHALL say `match` for all; a real provider is a later plugin. With `Identity:NationalIdCheck` on (start off) a site (SITE-28) SHALL need a national id with a `match`; the answer and its time SHALL be kept on the user, and a change of phone or national id SHALL ask again.

#### Scenario: Off
- **GIVEN** `Identity:NationalIdCheck` is off
- **WHEN** a user with a proven phone and no national id claims a site
- **THEN** the claim works

#### Scenario: No match
- **GIVEN** the check is on and says `no_match`
- **WHEN** the user claims a site
- **THEN** the answer is 403 `national_id_mismatch`

### Requirement: AUTH-51 Sign-up at the first code login
When a right SMS or email code is for a phone or email of no account, the call SHALL also need, besides `name`, the fields of `Identity:SignupFields` (start `username,password,contact`): a free `username` (AUTH-15), a `password` (AUTH-13), and the other way (`email` after an SMS code, `phone` after an email code). Missing: 400 `signup_required`; bad: the error of that field. Each keeps the code try. The other way SHALL be kept unproven (AUTH-48); an email gets its link (AUTH-49).

#### Scenario: New by SMS
- **WHEN** a new number sends the right code with name, username `sara_r`, a password and `sara@example.com`
- **THEN** the account has the proven phone, the username, the password, `unverified_email` `sara@example.com`, and one link went to it

#### Scenario: Fields missing
- **WHEN** a new number sends the right code with only the name
- **THEN** the answer is 400 `signup_required`, no account is made, and the same code works on the next call

#### Scenario: Known account
- **GIVEN** an account with this number
- **WHEN** it sends the right code with nothing else
- **THEN** it logs in as before

### Requirement: AUTH-52 An unproven phone
With a session, `POST /api/account/phone` with only `phone` and no `code` SHALL keep the number as `unverified_phone` and send no SMS. A user who has a proven phone: 409 `has_phone`. Proving it later with a code (AUTH-26) SHALL make it the phone.

#### Scenario: Keep
- **GIVEN** an email user with no phone
- **WHEN** the user posts `09121234567` with no code
- **THEN** `GET /api/me` says `unverified_phone` `+989121234567` and `phone_verified` false

### Requirement: AUTH-53 GitHub sign-up goes to the profile
The first GitHub login that makes a new account SHALL end at `/dashboard/profile?signup=1`, so the person adds a username, a password and a phone (CLI-122). A known account SHALL end at `/` as before.

#### Scenario: New
- **WHEN** a GitHub account with an email of no Dalan account logs in
- **THEN** the callback redirects to `/dashboard/profile?signup=1`

### Requirement: AUTH-54 Login with Google
`GET /api/auth/google` SHALL start the Google OAuth web flow with a 256-bit state in a cookie, and `/api/auth/google/callback` SHALL check the state, get the user info and forget the token. A known Google id or verified email SHALL be that account; else a new account is made (AUTH-53). Failures SHALL redirect to `/?login_error=google_...`. Off (404) until `Identity:Google:ClientId` and `ClientSecret` are set; `GET /api/auth/settings` gives `google_login`.

#### Scenario: New Google user
- **WHEN** a person comes back from Google with a verified email no account has
- **THEN** a new account with that proven email is made, logged in and sent to `/dashboard/profile?signup=1`

#### Scenario: Known email
- **GIVEN** an account with the email `sara@example.com`
- **WHEN** a person logs in with the Google account of that email
- **THEN** it is that account, with its name, and the Google id is saved on it

#### Scenario: Failures
- **WHEN** the state is wrong, the person said no, the email is not verified, or Google cannot be reached
- **THEN** the code is `google_state`, `google_denied`, `google_no_email` or `google_unavailable`

### Requirement: AUTH-55 An own domain is a return address too
An active own domain of a site (SITE-48) SHALL be an allowed return address of the site's login, as `https://<host>/...` with the same checks as the site's own host (AUTH-40), also for the proxy's `/.dalan/callback` (SITE-52). A waiting or removed host SHALL not be.

#### Scenario: Active own domain
- **GIVEN** `www.example.ir` is active for `shop`, which has Login with Dalan on
- **WHEN** a login of client `shop` asks to return to `https://www.example.ir/cb`
- **THEN** it is allowed

#### Scenario: Waiting own domain
- **GIVEN** `www.example.ir` is added to `shop` but not active
- **WHEN** a login of client `shop` asks to return to `https://www.example.ir/cb`
- **THEN** it is refused with `invalid_redirect_uri`

### Requirement: AUTH-73 RS256 ID tokens
Dalan SHALL sign ID tokens with RS256 or ES256, chosen per client (`id_token_alg`): RS256 for a new client (OIDC Core 15.1), ES256 kept for a client made before this rule. Discovery SHALL list both, RS256 first; the JWKS SHALL hold the published keys of both. RSA keys (2048 bit) SHALL rotate and be sealed like EC keys (AUTH-65). A generic OIDC library SHALL need only the issuer, client id and secret.

#### Scenario: A new client gets RS256
- **GIVEN** a client made after this rule
- **WHEN** Sara logs in and the app swaps the code
- **THEN** the ID token header has `"alg":"RS256"` and a `kid` of an RSA key in the JWKS, and a generic library checks it with the discovery alone

#### Scenario: An old client keeps ES256
- **GIVEN** a client made before this rule
- **WHEN** the migration runs and Sara logs in
- **THEN** its ID token is still ES256, until the owner picks RS256

#### Scenario: The owner picks the algorithm
- **WHEN** the owner saves `id_token_alg` `ES256`, then `RS256`
- **THEN** the next ID token uses it; any other value is 400 `invalid_id_token_alg` and nothing changes

#### Scenario: Both kinds in the JWKS and discovery
- **WHEN** a library reads the discovery and the JWKS
- **THEN** `id_token_signing_alg_values_supported` is `["RS256","ES256"]` and the JWKS has an `RSA` and an `EC` key, never a private part

### Requirement: AUTH-74 The callback URLs Dalan accepts are shown exactly
The dashboard SHALL show each client's issuer and discovery address as discovery gives them, and the callback URLs Dalan really accepts: an app's registered addresses (exact; loopback `http` on any port), or a site client's `https://<host>/<any path>` per host (never `/.dalan/`) and `http://localhost[:port]/<any path>`. An app's addresses SHALL be checked on save like authorize, and a refusal SHALL name the rule.

#### Scenario: A site client's accepted URLs
- **GIVEN** the site `shop` with the own domain `shop.example`
- **WHEN** the owner opens its Login with Dalan card
- **THEN** it shows `https://shop.dalans.ir/…`, `https://shop.example/…` and `http://localhost:<port>/…`, the issuer and `<issuer>/.well-known/openid-configuration`

#### Scenario: An app's accepted URLs
- **GIVEN** an app with `https://levelwise.example/auth/callback`
- **WHEN** the owner opens it
- **THEN** it shows that exact address and says that `…/auth/callback/` or another path is refused

#### Scenario: A wrong address names the rule
- **WHEN** the owner saves `https://levelwise.example/cb#x`
- **THEN** the answer is 400 `invalid_redirect_uri` with the rule, and nothing is saved

### Requirement: AUTH-75 The app asks for an account requirement
An authorize request MAY carry `dalan_account`, one of the five account policies (AUTH-57). Dalan SHALL combine it with the client's policy into the weakest policy that meets both, never weaker. An unmet policy SHALL give the missing step (AUTH-60) or a standard error back to the app, never a code. The combined policy SHALL stay with the code and refresh token and be the policy claim's `account_requirement` (AUTH-70).

#### Scenario: The app asks for a verified email
- **GIVEN** an app with `VERIFIED_PHONE` and Sara with a verified phone and no email
- **WHEN** the app sends `dalan_account=VERIFIED_EMAIL` with `prompt=none`
- **THEN** it gets `error=interaction_required` and no code
- **AND** without `prompt=none` Sara is asked to add her email, and after it the ID token's policy claim has `"account_requirement":"VERIFIED_EMAIL_AND_PHONE"`

#### Scenario: A request cannot weaken
- **GIVEN** an app with `VERIFIED_EMAIL_AND_PHONE`
- **WHEN** the app sends `dalan_account=ANY_DALAN_ACCOUNT`
- **THEN** the policy stays `VERIFIED_EMAIL_AND_PHONE`

#### Scenario: An unknown value
- **WHEN** the app sends `dalan_account=verified_email`
- **THEN** it gets `error=invalid_request` with an `error_description` that lists the five values

### Requirement: AUTH-76 Recent sign-ins of a client
Dalan SHALL keep per client its last `Identity:OAuthSignInLog` (start 50) authorize and token results: time, step, result, callback URL, scopes and requirements asked. Never a code, token, secret, verifier, nonce, state or contact. Only the owner SHALL read them. Test login SHALL run a real login of the owner and show the decoded ID token claims, never the raw token.

#### Scenario: A failed login is visible
- **GIVEN** an app whose token call sent a wrong secret
- **WHEN** the owner opens its recent sign-ins
- **THEN** the newest row says `token`, `invalid_client`, the time and the callback URL, and no secret or code is in the answer

#### Scenario: Test login
- **WHEN** the owner presses Test login and allows
- **THEN** the dashboard shows the claims of the ID token (sub, the policy claim, email when given) and no token

### Requirement: AUTH-77 Clear errors for a wrong setup
An error Dalan cannot send back to the app SHALL be a page that says what to change: an unregistered callback URL (the URL sent and the rule or the registered list), an unknown or disabled client, and a request without PKCE S256. The token step's `error_description` SHALL name the failed part (client authentication, secret, verifier, `redirect_uri`). No error SHALL hold a secret, code or token.

#### Scenario: Unregistered callback URL
- **WHEN** an app sends `redirect_uri=https://levelwise.example/auth/callback/`
- **THEN** Dalan's page shows the sent URL, the registered ones and that the match is exact (the end slash counts)

#### Scenario: A wrong secret
- **WHEN** the token call has the right client id and a wrong secret
- **THEN** the answer is 401 `invalid_client` and `error_description` names the possible causes (unknown client id, wrong secret, login off) and where to get a new secret, the same text as for an unknown client (AUTH-71)
