# Support panel

## MODIFIED Requirements

### Requirement: SUP-01 A conversation for each topic

New topic submissions SHALL create a conversation with a title and an initial stored message. Replies SHALL append to the selected conversation by its ID. Account owners SHALL see their conversations, including resolved ones, with a last-message preview and unread state. The server SHALL check access on every read and write. An open conversation SHALL show all messages from the original message to the latest reply in one scrollable thread. The support inbox and conversation list SHALL load more topics as the reader scrolls.

#### Scenario: Two topics
- **WHEN** a caller starts discussions about install and domains and replies in the install conversation
- **THEN** the two conversations have different IDs and the reply appears only in the install history

#### Scenario: Ownership
- **WHEN** an account tries to read or reply to a conversation it does not own
- **THEN** it gets no message or metadata and cannot append a reply

#### Scenario: A conversation spans more than one page of replies
- **WHEN** a reader opens a topic with a long exchange
- **THEN** the original message and all replies appear in chronological order without any paging action

#### Scenario: The reader reaches the end of the topic list
- **WHEN** there are more topics and the reader scrolls to the end of the visible list
- **THEN** more topic cards appear automatically

### Requirement: SUP-05 Support bubble and help suggestions

The install, sign-in and dashboard screens SHALL show a small icon-only support launcher at the bottom left in Persian and the bottom right in English. Its accessible name SHALL be translated. The panel SHALL align to the same side and put the message and Send action on one screen. Relevant FAQ and guide answers SHALL expand inside the panel. Taps, focus and scroll SHALL stay in the overlay until it closes, and the page position SHALL be restored. Visible install context SHALL be limited to the app name and error code. The conversation list and guest verification SHALL remain accessible.

#### Scenario: The interface changes language
- **WHEN** the user selects Persian or English
- **THEN** the launcher and panel are placed on the left in Persian and on the right in English

#### Scenario: A guide matches the question
- **WHEN** a visitor types a bot setup question and opens a matching answer
- **THEN** the answer opens inside the panel without navigation, and the same text can be sent

#### Scenario: No match on a small screen
- **WHEN** a user opens the panel on a narrow phone and no answer matches
- **THEN** the same composer and Send action stay available with the keyboard

#### Scenario: The page is behind the panel
- **WHEN** a user taps or scrolls above the open panel and then closes it
- **THEN** the page below gets no action, its scroll position is preserved, and focus returns to the launcher
