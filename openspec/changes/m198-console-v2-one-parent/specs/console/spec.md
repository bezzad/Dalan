## ADDED Requirements

### Requirement: One main session per project (CON-152)
The console SHALL keep one main session per project. Only that session SHALL hand tasks to threads; a chat that is
not a project's main session SHALL answer markers as plain text. Older sessions of a project SHALL stay as they are.

#### Scenario: Two chats in one project
- **GIVEN** a project whose main session is A
- **WHEN** a second chat B in the same project answers with a thread marker
- **THEN** no thread is made for B, and A's queue is unchanged
