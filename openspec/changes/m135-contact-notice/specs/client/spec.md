## ADDED Requirements

### Requirement: CLI-177 Who wrote a contact message
On the admin Messages page (ADM-18), a message from a logged-in user SHALL show "User #<id>" as a small button to that user's admin page `/dashboard/admin/users/<id>`, so the admin sees who wrote. A message from a visitor SHALL show no such button.

#### Scenario: From a user
- **WHEN** the admin opens Messages and a message has `user_id` 11
- **THEN** its card has a small button "User #11" that opens `/dashboard/admin/users/11`
