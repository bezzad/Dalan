## ADDED Requirements

### Requirement: CON-72 A coloured icon for each project
Each project SHALL have an icon and a colour, both from the console's own fixed lists (line icons drawn in the page,
nothing from another host). The owner SHALL pick them in ⚙︎ Settings (a press on the project's icon opens a picker of
icons and colours) or with `dalan console projects icon NAME ICON [COLOR]`; a name outside the lists SHALL be refused.
A project with no pick SHALL show the folder icon in a colour taken from its name, the same on every device. The icon,
in its colour, SHALL come before the project's name everywhere the name is shown: the project chips of a new session,
the + menu, each session card, the chat bar's badge, ⚙︎ Settings → Projects and a memory rule's project chip.

#### Scenario: Picking an icon
- **GIVEN** the project `Dalan` with no icon
- **WHEN** the owner presses its icon in ⚙︎ Settings, picks the monitor and green, and saves
- **THEN** the session cards, the chips and the chat bar of `Dalan` show a green monitor before its name

#### Scenario: From the command line
- **WHEN** the owner runs `dalan console projects icon Dalan bot violet`
- **THEN** the page shows a violet bot before `Dalan`; `projects icon Dalan ghost` is refused and changes nothing

#### Scenario: No pick
- **GIVEN** two projects with no icon
- **THEN** each shows the folder icon, each in the colour its name gives, the same after a reload
