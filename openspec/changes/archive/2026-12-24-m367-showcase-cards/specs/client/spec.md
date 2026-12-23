## MODIFIED Requirements

### Requirement: CLI-197 Public site previews in the showcase
Published sites from the CLI-192 file SHALL share one “Sites” / “سایت‌ها” heading, separate from bots and sign-in apps. Each card SHALL show only a local WebP of the public home page with dimensions and descriptive alt text, the name, a short description and one external button opening a new tab without referrer or opener. Cards SHALL omit labels, badges and claims about hosting or affiliation.

#### Scenario: Two sites with different hosts
- **WHEN** a visitor opens the showcase in Persian or English in either theme
- **THEN** Levelwise and Hubertus Pilates appear as equal cards in the same Sites section with no labels or badges
- **AND** the cards share edges on a phone, fit at 320px without sideways scrolling and align side by side on desktop

#### Scenario: No eligible previews
- **WHEN** all site entries are unpublished or use remote images
- **THEN** the sites section is absent and bots and valid sign-in integrations remain available
