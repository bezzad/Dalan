# Support panel

## MODIFIED Requirements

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
