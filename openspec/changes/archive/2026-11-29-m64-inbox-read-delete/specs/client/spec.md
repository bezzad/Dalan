## MODIFIED Requirements

### Requirement: CLI-96 The bell
Every signed-in page SHALL have a bell in the header with the unread count (none when 0). It SHALL open a panel with only the unread notices, newest first, and "More"; opening it SHALL mark the shown ones read, so a read notice never shows in the bell again. A notice with a link SHALL open it. The panel SHALL link to the inbox page (CLI-127). A push for a notice SHALL open its link (CLI-22). The count SHALL refresh with the live stream, on each screen change, or when the inbox page changes it.

#### Scenario: Unread
- **GIVEN** two unread notices
- **WHEN** the user opens any signed-in page
- **THEN** the bell shows 2; after the panel opens it shows none

#### Scenario: Read once
- **GIVEN** the user opened the bell and saw a notice
- **WHEN** the user opens the bell again
- **THEN** that notice is not in it; the inbox page still has it, as read

#### Scenario: Open a notice
- **WHEN** the admin taps the notice of a new site
- **THEN** that user's admin page opens

## ADDED Requirements

### Requirement: CLI-127 The inbox page
`/dashboard/inbox` (Account group) SHALL list every notice of the user, newest first, with "More": unread ones bold, read ones grey. Each notice SHALL have "Mark read" or "Mark unread" and "Delete". The page SHALL have "Mark all read" and "Clear all"; "Clear all" SHALL ask first. Opening a notice's link SHALL mark it read. The page SHALL say when the inbox is empty.

#### Scenario: Mark unread
- **WHEN** the user marks a read notice unread on the page
- **THEN** it is bold again and the bell shows it

#### Scenario: Clear all
- **WHEN** the user taps "Clear all" and confirms
- **THEN** the page shows the empty inbox and the bell shows none
