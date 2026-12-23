## ADDED Requirements

### Requirement: CLI-197 Public site previews in the showcase
The showcase SHALL use the CLI-192 file for published site previews. Sites SHALL appear separately from sign-in integrations and listed bots. Each card SHALL have a name, a short description, a truthful label, a local WebP of the public home page with dimensions and descriptive alt text, and one external button opening the site in a new tab without referrer or opener.

#### Scenario: Two sites with different hosts
- **WHEN** a visitor opens the showcase in Persian or English in either theme
- **THEN** Levelwise is identified as served through Dalan and Hubertus Pilates as an independent site, with no sign-in claim on either card
- **AND** the cards share edges on a phone, fit at 320px without sideways scrolling and align side by side on desktop

#### Scenario: No eligible previews
- **WHEN** all site entries are unpublished or use remote images
- **THEN** the sites section is absent and bots and valid sign-in integrations remain available
