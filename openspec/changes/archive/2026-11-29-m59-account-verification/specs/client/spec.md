## ADDED Requirements

### Requirement: CLI-119 Unproven phone and email in the account
The account screen SHALL show a phone not proven (AUTH-48) in red with "Verify", which sends an SMS code and asks for it (CLI-34), and an email not proven with "Not verified: we sent a link" and "Send the link again". The site screens SHALL say that a site needs a verified mobile number, with the same "Verify". The page `/verify-email` SHALL post the link's token (AUTH-49) and say the result. Texts in Persian and English.

#### Scenario: Red phone
- **GIVEN** a user with `unverified_phone` and no `phone`
- **WHEN** the account screen opens
- **THEN** the number is red with a "Verify" button

### Requirement: CLI-120 Name and national id form
The account screen SHALL have a card with first name, last name and national id (AUTH-47), saved with `PUT /api/account/profile`, its errors in the user's language. It SHALL say why Dalan asks for the national id: for sites, to match the owner of the phone.

#### Scenario: Save
- **WHEN** the user fills the card and saves
- **THEN** a toast says it is saved and the fields keep the values
