## MODIFIED Requirements

### Requirement: CLI-37 What you get
The landing page SHALL have a "What you get" section after the plans: four groups in order (bot relay, users and safety, tools for builders, sites and gateway), each with a title, a short text and a list. The first three SHALL list only built things. In the fourth, a built item SHALL have no mark, and an item that is not built SHALL be marked "soon" and SHALL name the change that will build it: a folder in `openspec/changes`, not in its archive, the same in Persian and English. CI SHALL fail on every pull request while a soon item names a missing or archived change. No text SHALL say what Dalan does not offer, or "tunnel".

#### Scenario: Ready and soon
- **WHEN** the groups are read in Persian or English
- **THEN** there are four, no thing in the first three is marked soon, and in the fourth the local site, the own domain, the preview links and the local MCP server are not marked soon

#### Scenario: A soon item has an open change
- **WHEN** the soon items are read in Persian and English
- **THEN** each names a folder in `openspec/changes` with a proposal, and the item at the same place in the other language names the same one

#### Scenario: The change is archived
- **GIVEN** a soon item names a change
- **WHEN** a pull request moves that change to `openspec/changes/archive`, or removes it, and leaves the item soon
- **THEN** the client tests fail and name the item and the change

#### Scenario: No not-offered line, no tunnel
- **WHEN** the section is read in Persian or English
- **THEN** it has no line about what Dalan does not offer, and no text of the section says "tunnel"
