# Admin contact changes

## MODIFIED Requirements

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
