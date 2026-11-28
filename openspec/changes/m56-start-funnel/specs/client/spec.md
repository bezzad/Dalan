## ADDED Requirements

### Requirement: CLI-115 Start funnel on the overview
Under the site statistics (CLI-114), for the same range, the Overview SHALL show "Where users stop" from ADM-26: a row per step with its name, its number, a bar of its share of the joined users, and the drop from the step before. A click on a row (but the last) SHALL list the users stuck at that step (ADM-27), each a link to their page (CLI-93).

#### Scenario: Rows
- **GIVEN** the steps joined 10, asked 6, builder 5, made 4, connected 2, used 1
- **WHEN** the overview shows them
- **THEN** "connected" shows 2, a bar of 20%, and "−50%" from "made"

#### Scenario: Who is stuck
- **WHEN** the admin clicks "made"
- **THEN** the users who made something but never connected are listed under the funnel, each opening their page
