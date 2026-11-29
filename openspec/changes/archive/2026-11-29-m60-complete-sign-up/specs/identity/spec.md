## ADDED Requirements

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
