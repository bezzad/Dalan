## ADDED Requirements

### Requirement: CON-201 The phone's bottom bar sits close to the bottom edge
On a phone the floating bottom bar (CON-188) SHALL leave only a small gap under it: `--space-s` (8px) on a screen
with no home bar. On a screen with a home bar (an iPhone, installed or in Safari) the bar SHALL go into the home-bar
inset and keep only `--console-space-sm` (12px) of it, so it clears the home indicator without the whole inset as an
empty band; never less than `--space-s`. Toasts SHALL stay above the bar. The console's own rule replaces the site's
"larger of 12px and the home bar" for this bar only.

#### Scenario: No home bar
- **WHEN** the console opens at 390 by 844 on a screen with no home-bar inset
- **THEN** the gap between the bar and the bottom edge is 8px

#### Scenario: An iPhone home bar
- **WHEN** the home-bar inset is 34px
- **THEN** the gap under the bar is 22px, not 34px or more

#### Scenario: Landscape
- **WHEN** the console opens at 740 by 360
- **THEN** the bar is at the bottom with the same small gap and the page above it still scrolls
