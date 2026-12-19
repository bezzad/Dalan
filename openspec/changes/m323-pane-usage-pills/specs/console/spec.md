## ADDED Requirements

### Requirement: CON-329 Each pane of the split has its own usage pill
While a thread shows beside its main session on a computer (CON-153), the app header SHALL NOT show the usage pill. The
main chat's header SHALL show its own pill before the project's gear, and the thread's header its own at the end of its
header. Each SHALL be the existing usage pill (CON-157, CON-312) of its own session's engine and account, independent of
the other pane, and a tap SHALL open that session's account menu (CON-75), whose refresh, switch, limit and reset are that
session's. A single pane and a phone SHALL keep the pill in the app header (CON-119). Both directions SHALL mirror.

#### Scenario: A Codex main chat and a Claude thread
- **GIVEN** a main chat on the Codex account `gm` and its thread on the Claude account `work`, side by side
- **WHEN** the owner looks at both headers
- **THEN** the main chat's pill shows `gm` and what is left, the thread's pill shows `work`'s rings and numbers
- **AND** the app header has no usage pill

#### Scenario: Two accounts of one engine
- **GIVEN** a main chat on the Claude account `work` and its thread on the Claude account `side`
- **WHEN** the owner taps the thread's pill and picks `work` there
- **THEN** only the thread switches, and its pill shows `work` once the console confirms it
- **AND** the main chat's pill and account stay as they were

#### Scenario: One pane again
- **GIVEN** the split with both pills
- **WHEN** the owner closes the thread, or the window gets narrow
- **THEN** the pill is back in the app header, of the chat on the page

### Requirement: CON-330 A limited account shows on its pill
When a chat's account hit its usage limit (CON-98), its pill SHALL show it with a `--bad` border and a clock before the
rings, and SHALL put the limit words with the reset time first in its tooltip and accessible name. While the pill is in the
chat's header (CON-329) the title SHALL NOT repeat the limit, and a thread badge that only says the limit SHALL NOT show.

#### Scenario: A limited thread beside its main session
- **GIVEN** a thread whose account hit its limit, resetting at 14:30, beside its main session
- **WHEN** the owner looks at the thread's header
- **THEN** its pill has the red border and clock, and its name says "Usage limit reached · resets 14:30"
- **AND** the header has no "Usage limit reached" text, and the main chat's pill is not limited

### Requirement: CON-331 The pills follow at once
A pill SHALL redraw at once when its pane opens another thread or its session's account changes. A refresh of the usage in
one pane SHALL give the other pane the same numbers at once, only between pages of the same console.

#### Scenario: Refresh in the thread
- **GIVEN** the split with both pills
- **WHEN** the owner presses Refresh in the thread's account menu
- **THEN** the main chat's pill shows the same fresh numbers without a reload

## MODIFIED Requirements

### Requirement: CON-119 The header account follows the page
The app header's usage rings SHALL show the account of the page: inside a chat or a thread, that chat's own account (or
its Codex account or local model), its name and usage in the tooltip; elsewhere the app's default (new sessions only).
Inside a chat a tap on the rings SHALL open that chat's account menu (CON-75), the current one marked Active; a pick
SHALL switch only that chat. Elsewhere it SHALL open the default's usage panel (CON-182). The chat header SHALL have no
account button, except in the split of CON-329, where each pane's header has its own pill and the app header none.

#### Scenario: In a chat
- **GIVEN** the default account is `work` and an open chat runs on `pc`
- **WHEN** the owner taps the header's rings in the chat
- **THEN** the rings show `pc`'s usage and its menu marks `pc` Active, and a pick of `work` there switches only that chat
- **AND** on the sessions list the rings show `work` and open its usage panel

#### Scenario: On a phone
- **GIVEN** a chat on a 320 px wide phone
- **WHEN** the owner looks at the chat header
- **THEN** there is no account button on its grey line, and the header's rings are inside the screen

### Requirement: CON-98 A limited account shows on its chat
When Claude says a chat's account hit its usage limit, the chat SHALL show it: its state dot in red on the chat and on
the Sessions page, and the title "Usage limit reached" with the reset time when known; in the split of CON-329 the limit
and its reset SHALL be on the chat's own pill instead of its title (CON-330). It SHALL clear at the reset time, on a new
message or on a switch of the account. The console SHALL NOT switch the account by itself.

#### Scenario: Limit hit
- **GIVEN** a chat on `pc`
- **WHEN** Claude answers with a rejected rate limit that resets at 14:30
- **THEN** the chat's dot is red and the title says "Usage limit reached · resets 14:30"
- **AND** the session's card on the Sessions page says the same in red

#### Scenario: Reset passed
- **GIVEN** a limited chat whose reset time has passed
- **WHEN** the page or the Sessions list reads its state
- **THEN** it shows the normal dot and no limit note
