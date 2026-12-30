## ADDED Requirements

### Requirement: CLI-224 Delete a message in the chat
A message's menu (CLI-52) SHALL end with Delete, in the danger colour with a bin icon, for a message of either side. It SHALL work with a mouse, a finger and a keyboard alone (Enter on a message opens the menu, the arrows walk it). It SHALL ask first (CLI-143), saying that it is for the user and the bot, that it cannot be undone, and that the bot's program may have its own copy; then call REL-74. The message SHALL leave the screen when the server answers, or when it answers `message_not_found`, with a toast. Any other failure SHALL keep the message and show an error toast.

#### Scenario: Delete
- **GIVEN** a bot answer in the chat
- **WHEN** the user opens its menu, picks Delete and confirms
- **THEN** the client calls `DELETE /api/bots/{bot id}/messages/{id}`, the message is gone and "Message deleted." shows

#### Scenario: Cancel
- **WHEN** the user picks Delete and then Cancel, or presses Esc
- **THEN** nothing is sent and the message stays

#### Scenario: Keyboard only
- **GIVEN** the focus is on a message
- **WHEN** the user presses Enter, End, Enter, and then Cancel
- **THEN** nothing is sent and the focus is on the same message

#### Scenario: Offline
- **GIVEN** the device has no network
- **WHEN** the user confirms Delete
- **THEN** the message stays and an error toast shows

#### Scenario: Near the edge
- **WHEN** the menu opens at the bottom end corner of a 320px wide screen
- **THEN** all three rows are inside the screen

### Requirement: CLI-225 Clear the messages of a bot chat
The bot's details (CLI-115) SHALL end with a "Clear all chat messages" button, apart from the link and Share. It SHALL ask first like CLI-224, naming the bot and saying that the chat and the link with the bot stay, then call REL-75 with the newest `id` held when the question opened. Then the details SHALL close with a toast. The message box, the command menu, the reply keyboard and the draft SHALL stay, with no Start button while the chat is active.

#### Scenario: Clear
- **GIVEN** the chat of `@mofidbot` with messages up to 41
- **WHEN** the user opens the details, presses "Clear all chat messages" and confirms
- **THEN** the client calls `DELETE /api/bots/{bot id}/messages?up_to=41`, no message is shown, and "Messages cleared." shows

#### Scenario: The user can go on
- **GIVEN** the box has the unsent text "half" and the chat was cleared
- **WHEN** the page is loaded again
- **THEN** the message box shows with "half", and there is no Start button

#### Scenario: A message comes while the question is open
- **GIVEN** the question opened at message 41
- **WHEN** message 42 arrives and the user confirms
- **THEN** the call has `up_to=41` and message 42 is still shown

#### Scenario: Cancel
- **WHEN** the user presses Cancel
- **THEN** nothing is sent and the details are still open

#### Scenario: Failure
- **WHEN** the call fails
- **THEN** the messages and the details stay and an error toast shows

#### Scenario: Nothing to clear
- **WHEN** the details open in a chat that shows no message
- **THEN** "Clear all chat messages" is off

### Requirement: CLI-226 A deleted message never comes back
Once a copy of a message with `deleted` arrived, no other copy of it SHALL show, from the live stream, a sync, an older page or a send, whatever its order. Every message with an `id` below `oldest` (REL-16), or up to the `id` of a message with `cleared` (LIVE-02), SHALL leave the list and the pinned bar and never come back. This SHALL hold for every open tab and device of the user, and for one that was offline at its next sync.

#### Scenario: Old page after a delete
- **GIVEN** the list starts at message 50 and a page with messages 1 to 49 is on its way
- **WHEN** the deletion of message 3 arrives before that page, which still has message 3 with its text
- **THEN** message 3 is not shown

#### Scenario: Another device
- **GIVEN** the chat is open on a phone and a laptop
- **WHEN** the user clears it on the phone
- **THEN** the laptop shows no message and no pinned bar, without a reload

#### Scenario: Offline device
- **GIVEN** a laptop slept with messages 1 to 50 on the screen, and the chat was cleared up to 50 and got message 51
- **WHEN** the laptop connects again
- **THEN** it shows only message 51

#### Scenario: The stub was swept too
- **GIVEN** a tab holds messages 1 to 50, and the server has only 60 and up, with `oldest` 60
- **WHEN** the tab syncs
- **THEN** no message below 60 is shown

#### Scenario: Older page of a cleared chat
- **GIVEN** a page of older messages is on its way
- **WHEN** an event with `cleared` true and id 50 arrives first
- **THEN** no message of that page up to 50 is shown

## MODIFIED Requirements

### Requirement: CLI-07 Reply buttons
The client SHALL show the newest bot reply keyboard under the input bar, like a phone keyboard; an empty one removes it. A deleted message that still carries one (REL-74, REL-75) SHALL count. Each row SHALL keep its buttons on one line, sharing the width equally, never joined or split; `style` colours a button (CLI-13). A tap SHALL send the button's text. `resize` false: a fixed height the rows share; true: one button high per row. `one_time` hides it after a tap. Unless `persistent`, a ⌨ button hides and shows it; the next keyboard brings it back.

#### Scenario: Keyboard from the newest message that has one
- **GIVEN** bot message 2 has a keyboard and bot message 4 has none
- **WHEN** the chat is shown
- **THEN** the buttons of message 2 are shown

#### Scenario: Keyboard removed
- **GIVEN** bot message 2 has a keyboard and bot message 4 has an empty keyboard
- **WHEN** the chat is shown
- **THEN** no buttons are shown

#### Scenario: Rows as sent
- **GIVEN** the keyboard has rows of 5, 4 and 3 buttons, the last with style `success`
- **WHEN** the chat is shown at 360 and at 1280 pixels wide
- **THEN** there are three rows of 5, 4 and 3 buttons under the input, the buttons of the row of 3 are wider than those of the row of 5, and the last is green

#### Scenario: One-time keyboard
- **GIVEN** the keyboard has `one_time` true
- **WHEN** the user taps a button
- **THEN** its text is sent, the keyboard is hidden and the ⌨ button shows it again

#### Scenario: Persistent keyboard
- **WHEN** the keyboard has `persistent` true
- **THEN** there is no ⌨ button and the keyboard stays

#### Scenario: Messages cleared
- **GIVEN** the chat shows the buttons of bot message 2
- **WHEN** the user clears the chat
- **THEN** the same buttons are still shown, with no message above them

### Requirement: CLI-52 Reply in the chat
The user SHALL start a reply by a message's menu (right-click, or on a touch screen a long press of half a second with no move) → Reply, Copy or Delete (CLI-224), a double-click, or a swipe to the left; a long press SHALL NOT open the system's text menu. A bar above the input SHALL show the quote, with ✕ and Esc to cancel; it SHALL close when its message is deleted; the next message or file SHALL carry `reply_to` (REL-52). A replying message SHALL show the quote on top; a click on it SHALL go to that message like CLI-14.

#### Scenario: Reply to an answer
- **GIVEN** a bot answer in the chat
- **WHEN** the user opens its menu and picks Reply, then sends "ok"
- **THEN** the message "ok" has `reply_to` of that answer and shows its quote

#### Scenario: Long press on a phone
- **GIVEN** a touch screen
- **WHEN** the user holds a finger on a bot message for half a second without moving
- **THEN** the menu with Reply, Copy and Delete opens there, and Copy puts the message text on the clipboard

#### Scenario: A scroll is not a long press
- **WHEN** the finger moves more than 10 pixels before the time
- **THEN** no menu opens

#### Scenario: Cancel
- **GIVEN** the reply bar is open
- **WHEN** the user presses ✕
- **THEN** the bar is gone and the next message has no `reply_to`

#### Scenario: Quote line
- **GIVEN** a message replies to a bot message "line one\nline two"
- **WHEN** the chat is shown
- **THEN** the quote shows the bot's name and "line one"

#### Scenario: Target deleted
- **GIVEN** a message replies to message 2, and message 2 was deleted
- **WHEN** the chat is shown
- **THEN** the quote says "Deleted message"

#### Scenario: Quote with no text
- **GIVEN** message 2 is not loaded, and a message has `reply_to` with `deleted` true
- **WHEN** the chat is shown
- **THEN** the quote says "Deleted message"

#### Scenario: Target goes while the bar is open
- **GIVEN** the reply bar quotes message 2 and the box has the text "ok"
- **WHEN** message 2 is deleted on another device
- **THEN** the bar closes and the box still has "ok"
