## ADDED Requirements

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

## MODIFIED Requirements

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
