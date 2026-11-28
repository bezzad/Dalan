## ADDED Requirements

### Requirement: CLI-113 The client counts the pages it shows
Each time the client shows a page whose address differs from the last one it counted, it SHALL send `POST /api/views` (ADM-23) with no cookie, not wait for it and never show an error for it. The path SHALL be lower case with no query or `#part` and no trailing `/`; a part of only digits SHALL become `:id`; an address the client does not know (CLI-40) SHALL be `/404`.

#### Scenario: Paths
- **WHEN** the client shows `/Guide/`, `/dashboard/admin/users/12`, `/@MofidBot?start=1` and `/nothing-here`
- **THEN** it sends `/guide`, `/dashboard/admin/users/:id`, `/@mofidbot` and `/404`

#### Scenario: The same page again
- **WHEN** the language is switched and the page is drawn again
- **THEN** no new view is sent

### Requirement: CLI-114 Site statistics on the overview
Under its cards, the admin Overview (CLI-82) SHALL show "Site statistics" (ADM-25): a choice of 7, 30 or 90 days; a card each for visitors, page views, new users, new bots, new sites and new demos; a bar chart by day of the chosen card, as inline SVG with no library; and the top pages, each with a bar of its share. Dates are in the page's calendar (CLI-79).

#### Scenario: The cards
- **WHEN** the overview opens
- **THEN** 30 days is chosen, and each card shows the range total big and "Today N · All time M" in grey

#### Scenario: Charting another number
- **GIVEN** the chart shows visitors
- **WHEN** the admin clicks "New users"
- **THEN** that card is marked chosen and the chart shows new users for each day

#### Scenario: Reading the chart
- **WHEN** the pointer is on a day's bar
- **THEN** the day and its number show; a screen reader gets the same as a text summary

#### Scenario: A phone
- **WHEN** the overview is shown at 360px wide
- **THEN** the cards are two in a row, the chart fits the width, and nothing scrolls sideways
