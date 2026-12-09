## ADDED Requirements

### Requirement: CLI-184 Alignment on the site
Every page SHALL follow docs/UI.md "Alignment": rows of one list share both edges, the header's round tools have one
size and one centre line with equal gaps, and RTL is the mirror of LTR. A browser test SHALL measure the site header
and the dashboard's list rows in both languages and fail on a misalignment over 1 px.

#### Scenario: Header tools
- **GIVEN** the home page in Persian and in English
- **WHEN** the alignment test runs
- **THEN** the language and theme buttons have the same size and centre line, and the test passes
