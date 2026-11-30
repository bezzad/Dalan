## MODIFIED Requirements

### Requirement: CLI-68 A new page starts at the top
When the person goes to another address of the site (a header or footer link, the menu, a button), the screen SHALL scroll to the top. A link with a `#part` SHALL scroll to that part instead, and the part SHALL show below the sticky header, not under it. Back and Forward SHALL keep the browser's own scroll place. This holds on a phone too, where the header and footer links are far apart.

#### Scenario: Footer link from the bottom
- **GIVEN** the person scrolled to the bottom of the landing page
- **WHEN** they press "About us" in the footer
- **THEN** the About page opens at the top

#### Scenario: Link with a part
- **WHEN** the person presses a link to `/#plans`
- **THEN** the screen scrolls to the plans, not to the top

#### Scenario: The part is below the header
- **WHEN** the person presses "Get started (free)", or opens the address `/#plans`
- **THEN** the top of the plans, with their label, shows below the header
