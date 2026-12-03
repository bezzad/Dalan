## ADDED Requirements

### Requirement: SITE-58 Try again on a page that may pass
The error pages `site_offline`, `site_timeout`, `bad_answer` and `too_many_requests` SHALL have one plain button "Try again" (Persian and English, as the page's text) after the sentence, which reloads the same address. It SHALL need no file from another host. No other error page has it.

#### Scenario: Offline page after a restart
- **GIVEN** a site whose computer restarted its agent a moment ago
- **WHEN** a visitor, even in an installed app with no browser reload, opens it and gets the `site_offline` page
- **THEN** the page has a "Try again" button that reloads it

#### Scenario: A page that will not change
- **WHEN** a visitor opens a name that is not a site
- **THEN** the `site_not_found` page has no "Try again" button
