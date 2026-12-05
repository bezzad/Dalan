# Support in the client

## MODIFIED Requirements

### Requirement: CLI-57 Contact page

`/contact` SHALL remain a public entry from the footer and SHALL start a conversation through the same service as the support bubble. The form SHALL use the configured text limit and show a useful success or error state. Visitors SHALL be prompted to verify their email. A signed-in user SHALL see their verified email as read only. A guest or user without a verified email SHALL have an editable, required email field and be prompted to verify it.

#### Scenario: Visitor
- **WHEN** a visitor opens the contact page
- **THEN** the email field is empty, required and editable

#### Scenario: Visitor uses Contact us
- **WHEN** a visitor enters from the footer and submits a valid message
- **THEN** the page shows the email verification step for the new conversation

#### Scenario: User with an email
- **WHEN** an account with `sara@example.com` verified opens the contact page
- **THEN** the email field shows that address and is read only

#### Scenario: Signed-in contact
- **WHEN** an account with a verified email sends a message from Contact us
- **THEN** the page uses that email and opens the stored conversation

#### Scenario: Failure
- **WHEN** a field is invalid or the request fails
- **THEN** the page keeps the draft and explains how to continue

### Requirement: CLI-177 Who wrote a contact message

In admin Messages, a conversation with a linked user SHALL show a small button marked "User #<id>" opening `/dashboard/admin/users/<id>`. A visitor conversation SHALL be labelled as such. The reply composer SHALL send inside the open conversation.

#### Scenario: From a user
- **WHEN** the admin opens a conversation with `user_id` 11
- **THEN** the card links to `/dashboard/admin/users/11` and the reply opens a composer inside the page

#### Scenario: From a visitor
- **WHEN** the admin opens a guest conversation with no linked account
- **THEN** the sender is labelled as a visitor and the same composer is available
