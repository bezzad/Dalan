## MODIFIED Requirements

### Requirement: CLI-71 Plain button boundaries are visible in both themes

Plain button boundaries SHALL use the canonical control border and reach 3:1 contrast against the page and surface in both themes. Decorative borders SHALL use the decorative line token.

#### Scenario: Explicit and device themes

- **WHEN** a visitor uses either explicit theme or follows the device
- **THEN** the plain button boundary meets the contrast target without strengthening decorative borders

## ADDED Requirements

### Requirement: CLI-175 Canonical shared UI styles

The client and embedded console SHALL use the same source for shared tokens and basic control styles. Standalone site pages SHALL embed their shared tokens locally.

#### Scenario: Self-contained rendering

- **WHEN** the client, console or gate renders
- **THEN** the browser can resolve its canonical tokens without fetching resources from another host

### Requirement: CLI-176 Development gallery

The host SHALL expose /design-system only in Development. The gallery SHALL use production primitives and support both themes and languages without business-data requests.

#### Scenario: Developer checks variants

- **WHEN** the developer opens the gallery and switches theme and language
- **THEN** the production variants render with the chosen theme and direction

#### Scenario: Production request or cached navigation

- **WHEN** /design-system is requested outside Development or through the offline service worker
- **THEN** no gallery document is served
