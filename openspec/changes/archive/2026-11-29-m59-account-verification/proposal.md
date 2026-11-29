# m59: account fields, verified phone and email, a verified phone for sites

## Why
The owner (2026-11-28): a person cannot prove an email and a phone at the same moment, so Dalan must keep what is
proven apart from what is only written down. An email is proven only by a link Dalan sends; until then Dalan sends it
nothing else. A phone not proven is shown in red in the account. Bots need no phone, but a site needs a proven phone,
and later a national id (کد ملی) that belongs to the owner of that phone (a Shahkar-type check, paid per call, so
only a hook now). The account keeps first name, last name and national id for that day.

## What changes
- AUTH-47 (new): first name, last name and national id on the account; `PUT /api/account/profile`.
- AUTH-48 (new): `phone` and `email` stay the proven values (unique, used for login and for sending), with
  `phone_verified_at` and `email_verified_at`. A value not proven yet is kept in `unverified_phone` or
  `unverified_email`: not unique, never used to log in, never sent to except the proof itself.
- AUTH-49 (new): an email is proven by a link: `POST /api/account/email` with only `email` keeps it unproven and sends
  one link; `POST /api/auth/email/link` with the link's token proves it (free: it becomes the email; of another
  account: a pending merge, AUTH-31).
- AUTH-50 (new): `IIdentityCheck` (national id and phone, answer match, no match or unknown). The built-in one says
  match for all. `Identity:NationalIdCheck` (start off) makes SITE-28 need a national id and a match.
- AUTH-39 (changed): bots need no phone. With `Identity:AutoBuilder` on every user is a builder.
- SITE-28 (new): claiming a site or opening a tunnel needs a proven phone (403 `phone_required`) and, with the check
  on, a matching national id (403 `national_id_required`, 403 `national_id_mismatch`). Demos are not sites.
- CLI-119 (new): the account screen shows the phone in red with "Verify" while it is not proven, and the email with
  "Send the link again" while it is not proven. CLI-120 (new): a form for first name, last name and national id.
- New settings (Identity): `EmailLinkHours` (48), `NationalIdCheck` (false), `MaxPersonNameLength` (50).
