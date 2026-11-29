## ADDED Requirements

### Requirement: CLI-124 An open app takes a new release
The build SHALL write a hash of the built client into `sw.js`, so each client release is a new service worker. The page SHALL ask for an update of the worker each time it becomes visible and when it is back online. When a new worker takes control of a page that had one, the page SHALL load again: at once unless a text field has the focus, else the next time the page is hidden.

#### Scenario: New release
- **GIVEN** an installed app opened before a release
- **WHEN** the person comes back to it after the release
- **THEN** the new worker takes over and the page loads again with the new client

#### Scenario: Typing
- **WHEN** the new worker takes over while the person types in a text field
- **THEN** the page loads again only when it is hidden
