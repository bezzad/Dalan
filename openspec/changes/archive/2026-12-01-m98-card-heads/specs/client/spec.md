## MODIFIED Requirements

### Requirement: CLI-104 A colour per card
Each plan and each "What you get" card SHALL have its own colour (`--tone`): its icon badge, its small label and, on a plan, its traffic picture. On hover a plan card SHALL take a soft tint of its colour and its button SHALL turn light. In each "What you get" and "Why Dalan" card the icon badge and the title SHALL share one line, the title in the middle of the badge's height.

#### Scenario: Colours per card
- **WHEN** the home page opens
- **THEN** the two plan badges have two different colours, and the four "What you get" badges four different colours

#### Scenario: Hover
- **WHEN** the pointer is over a plan card
- **THEN** the card is tinted with its colour and its "Get started" button is light

#### Scenario: Title next to the icon
- **WHEN** the home page opens
- **THEN** in each "What you get" and "Why Dalan" card the title stands on the same line as the icon badge, next to it
