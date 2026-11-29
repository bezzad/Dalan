# m60: complete sign-up at the first login

## Why
The owner (2026-11-28): fewer merges come when sign-up is complete. When the login form finds no account, the person is
signing up: ask the name, a username, a password and the other way to reach them (an email after an SMS code, a mobile
number after an email code or GitHub), then let them in. The other way is kept unproven until it is proven (m59).

## What changes
- AUTH-51 (new): a right code for a new phone or email also needs the sign-up fields of `Identity:SignupFields`
  (start `username,password,contact`): else 400 `signup_required`, and the code try is given back. The other way is
  kept unproven (AUTH-48); an email gets its proof link (AUTH-49).
- AUTH-52 (new): `POST /api/account/phone` with only `phone` keeps it as `unverified_phone`, with no SMS.
- AUTH-53 (new): the first GitHub login of a new account goes to `/dashboard/profile?signup=1`.
- CLI-121 (new): on `signup_required` the login form shows the sign-up step: name, username, password and the
  other way. CLI-122 (new): `/dashboard/profile?signup=1` shows a "Complete sign-up" card: username, password, phone.
- New setting (Identity): `SignupFields` (`username,password,contact`; empty asks only the name, as before).
