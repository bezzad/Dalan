# support Specification

## Purpose
Help people solve app setup problems and keep each exchange with the Dalan team in a conversation.

## Requirements

### Requirement: SUP-01 A conversation for each topic

A new topic SHALL create a conversation with a title and initial message. Replies SHALL append to the selected conversation by ID. Owners SHALL see all their conversations, including resolved ones, with a latest-message preview and unread state. The server SHALL check access on every read and write. An open conversation SHALL show every message in order. Inbox and conversation lists SHALL load more topics on scroll.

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

### Requirement: SUP-02 Guest access by email

A guest SHALL pass a one-use Dalan-served image challenge to start a conversation. Dalan SHALL limit guest requests and verification mail by client address and normalized recipient. The first message SHALL be stored as pending and SHALL appear in the admin inbox only after the guest proves email access by a short-lived link. The proof SHALL authorize access only to that conversation. The guest SHALL be able to request a new link within the same limits.

#### Scenario: Verify and continue
- **WHEN** a guest sends a valid first message and follows its verification link
- **THEN** the admin sees that conversation and the guest can read it and reply without signing in

#### Scenario: Limits and invalid proof
- **WHEN** a guest repeats a used challenge, opens an expired link or exceeds a send limit
- **THEN** the rejected request does not reveal history, add an admin notice or send excess verification email

#### Scenario: Mail temporarily unavailable
- **WHEN** verification mail cannot be sent because the email service is temporarily down
- **THEN** the first message stays pending, an eligible retry can send the link, and the admin gets no notice yet

### Requirement: SUP-03 Guest history follows the account

On sign-in and on email verification, Dalan SHALL automatically attach unclaimed guest conversations with proven email ownership to the signed-in account that owns the same verified normalized address. The original conversation, messages and state SHALL stay intact. A browser token MAY resume the guest session, but SHALL NOT by itself attach history to an account.

#### Scenario: Account signs in on another device
- **WHEN** an account with the same verified email signs in on a new browser
- **THEN** its history shows all matching verified guest conversations, including resolved ones, without duplicates

#### Scenario: Phone account on a shared browser
- **WHEN** an account without a matching verified email signs in from a browser with a guest session
- **THEN** nothing is attached until that account verifies the matching address

### Requirement: SUP-04 Replies sent by Dalan

An admin SHALL store replies in the conversation as Dalan Support. A linked account SHALL get a site notice and push if enabled. A verified recipient SHALL get a copy and a conversation link from the configured Dalan support address. Support SHALL send no SMS. Delivery retries SHALL NOT lose or duplicate replies.

#### Scenario: Admin replies to an account
- **WHEN** an admin sends a reply and the linked account has a verified email and push enabled
- **THEN** one reply appears in history, a bell notice and push link to it, and the email copy comes from Dalan Support

#### Scenario: Admin replies to a verified guest
- **WHEN** the admin replies to a verified guest conversation
- **THEN** the reply appears in that conversation and email contains the reply and a secure return link

#### Scenario: A user's email is still pending
- **WHEN** an admin replies to a linked account without a verified email
- **THEN** the reply appears in the account's history and no mail copy is sent to the unverified address

#### Scenario: Delivery fails
- **WHEN** the email or push delivery fails after the reply is saved
- **THEN** the reply remains visible and a retry does not add another reply or another site notice

### Requirement: SUP-05 Support bubble and help suggestions

The install, sign-in and dashboard screens SHALL show a translated icon-only launcher at the bottom left in Persian and bottom right in English. Its panel SHALL align to the same side, show the composer and Send together, expand relevant answers inline, and keep taps, focus and scroll inside until close. It SHALL preserve access to conversations and guest verification. Close SHALL restore page position. Install context SHALL contain only the visible app name and error code.

#### Scenario: Assistive technology reads the launcher
- **WHEN** a reader focuses the launcher
- **THEN** its accessible name is announced in the current language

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
