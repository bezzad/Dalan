## ADDED Requirements

### Requirement: ADM-34 The admin hears of each contact message
Each contact message that is kept (ADM-17) SHALL add a notice (NTF-12) for every admin, which is pushed at once and sent by SMS when no push takes it (NTF-13): the title has the sender's email; the text has the user's name and id, or "visitor" for no session, and the first `Admin:ContactNoticeLength` (start 100) characters of the message; the link is `/dashboard/admin/messages`. A refused message SHALL NOT add a notice. A failed notice SHALL NOT fail the send (owner, 2026-12-04).

#### Scenario: A visitor writes
- **WHEN** a visitor sends "How much is it?" from `ali@example.com`
- **THEN** each admin's inbox has a notice with `ali@example.com`, the text and the link `/dashboard/admin/messages`

#### Scenario: A user writes
- **WHEN** user 7, Sara, sends a message
- **THEN** the notice has "Sara" and id 7

#### Scenario: Refused
- **WHEN** a message is refused (`bad_email`, `bad_text`, `too_many_messages`)
- **THEN** no notice is added
