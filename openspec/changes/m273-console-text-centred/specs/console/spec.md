## ADDED Requirements

### Requirement: CON-253 The words of a console control sit in its middle
The words of every console control with text (a select, a button, a chip, a badge, a pill, a tab, a selection row,
the account and model chips) SHALL sit in the middle of its box, top to bottom, within 1 px, in English and Persian,
on a phone and a computer, in Chromium and in Safari on an iPhone. A single-line select SHALL have an even
`padding-block` worked out from its height and its line, never `padding-block: 0` with a `min-height`, because WebKit
draws a select's words at the top of its content box and ignores its `line-height`.

#### Scenario: The Device type select
- **WHEN** Settings › Devices › Add a device opens on a phone or a computer, in English or Persian
- **THEN** the words of Device type, put where WebKit draws them (under the top border and padding, one line high),
  are at most 1 px from the middle of the box

#### Scenario: Every page
- **WHEN** each console page and an open chat are shown at 390 and 1280 px wide, in English and Persian
- **THEN** no control with one line of words has them more than 1 px from its middle

#### Scenario: The check names a bad control
- **WHEN** a select gets `padding-block: 0` and a 44 px height, or a button 6 px of top padding
- **THEN** the check names it
