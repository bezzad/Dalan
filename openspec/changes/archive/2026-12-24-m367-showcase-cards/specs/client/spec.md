## MODIFIED Requirements

### Requirement: CLI-197 Public site previews in the showcase
The showcase SHALL use the CLI-192 file for published site previews. Sites SHALL appear separately from sign-in integrations and listed bots under one neutral heading, “Sites” in English and “سایت‌ها” in Persian. Each card SHALL contain only a local WebP of the public home page with dimensions and descriptive alt text, the site name, a short description of what it does and one external button opening the site in a new tab without referrer or opener. Cards SHALL omit labels, badges and claims about hosting or affiliation.

#### Scenario: Two sites with different hosts
- **WHEN** a visitor opens the showcase in Persian or English in either theme
- **THEN** Levelwise and Hubertus Pilates appear as equal cards in the same Sites section with no labels or badges
- **AND** the cards share edges on a phone, fit at 320px without sideways scrolling and align side by side on desktop

#### Scenario: No eligible previews
- **WHEN** all site entries are unpublished or use remote images
- **THEN** the sites section is absent and bots and valid sign-in integrations remain available
