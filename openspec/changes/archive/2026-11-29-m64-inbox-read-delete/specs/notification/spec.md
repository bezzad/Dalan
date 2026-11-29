## MODIFIED Requirements

### Requirement: NTF-12 Inbox
Every user SHALL have an inbox of notices (title, short text, optional link on this site, time, read), added by other services through `IInbox`. `GET /api/inbox?before=<id>` SHALL list the user's own, newest first, `Notification:InboxPageSize` (start 30) a page, with `unread`; `unread=true` lists only the unread ones. `POST /api/inbox/read` `{"up_to"}` SHALL mark them read. Notices older than `Notification:InboxDays` (start 90) SHALL be removed. Each call writes the access log.

#### Scenario: A notice
- **GIVEN** a notice for Sara
- **WHEN** Sara lists her inbox, then marks it read
- **THEN** the list has it with `read` false and `unread` 1, then `unread` 0

#### Scenario: Only one's own
- **WHEN** Ali lists his inbox
- **THEN** Sara's notices are not in it

#### Scenario: Only unread
- **GIVEN** Sara has a read notice and an unread one
- **WHEN** she lists her inbox with `unread=true`
- **THEN** only the unread one is listed

## ADDED Requirements

### Requirement: NTF-14 Mark and delete notices
`POST /api/inbox/read` `{"ids", "read"}` SHALL mark those own notices read (`read` true or left out) or unread (`read` false), at most `Notification:InboxPageSize` ids. `DELETE /api/inbox/{id}` SHALL delete one own notice (404 `not_found` for any other). `DELETE /api/inbox?up_to=<id>` SHALL delete every own notice up to that id. Each call writes the access log.

#### Scenario: Mark unread
- **WHEN** Sara marks a read notice with `{"ids": [id], "read": false}`
- **THEN** it is unread again and `unread` is 1

#### Scenario: Delete and clear
- **GIVEN** Sara has three notices
- **WHEN** she deletes one, then clears up to the newest
- **THEN** two are left after the delete and none after the clear; Ali's notices stay
