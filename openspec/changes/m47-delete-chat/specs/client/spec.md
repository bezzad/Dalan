## ADDED Requirements

### Requirement: CLI-103 Delete a chat from the list
Each row of the Chats list SHALL have a small "Delete chat" button at its end. It SHALL ask first, then call REL-58, take the row off the list and show a toast.

#### Scenario: Delete a chat
- **GIVEN** the Chats list with a bot
- **WHEN** the user presses "Delete chat" on its row and confirms
- **THEN** the client calls `DELETE /api/bots/{bot id}/chat` and the bot is no longer in the list
