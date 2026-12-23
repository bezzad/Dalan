## MODIFIED Requirements

### Requirement: CLI-28 Showcase page
The showcase page SHALL be titled “نمونه‌کارهای مشتریان ما” / “Built by our customers” (menus and buttons say «نمونه‌کارها» / “Showcase”). It SHALL show the listed bots (icon or first letter, name, `@username`, description, category), a filter by category and a "more" button while a full page came back. "Open" SHALL go to `/@username`; a visitor logs in first and then lands in that chat.

#### Scenario: Category names
- **WHEN** the categories `games` and `robots` are drawn
- **THEN** `games` has its Persian or English name and `robots` is shown as it is

#### Scenario: Title and menu
- **WHEN** a visitor opens `/showcase` in Persian or English
- **THEN** the title is the one above, the header link is the short label, and the header fits its row at 760px

### Requirement: CLI-43 Natural, formal Persian
Every Persian text the client shows SHALL be a little formal and use the common Persian word of the glossary in docs/UI.md, never a literal translation. Dalan has bots, not robots: «بات», never «ربات». The showcase is «نمونه‌کارها», never «ویترین». «می‌» and «ها» SHALL be joined with a zero-width non-joiner.

#### Scenario: No literal words
- **WHEN** every Persian text of the client (texts, landing, privacy, FAQ, both guides, the ready prompt) is read
- **THEN** none has «ربات», «رله», «اپ» as a word, «ایجنت», «ادمین», «پلن», «لاگ», «تم:», «گواه کار», «محدودیت سرعت», «سوال‌های رایج», «گفتگو» or «ویترین»

#### Scenario: Joined prefixes
- **WHEN** every Persian text of the client is read
- **THEN** no «می» stands alone before a space

### Requirement: CLI-197 Public site previews in the showcase
Published sites from the CLI-192 file SHALL share one “Sites” / “سایت‌ها” heading and published games one “Games” / “بازی‌ها” heading, separate from bots and sign-in apps. Each card SHALL show only a local WebP of the public home page with dimensions and descriptive alt text, the name, a short description and one external button opening a new tab without referrer or opener: a site's button shows its host, a game's says “Play” / «شروع بازی». Cards SHALL omit labels, badges and claims about hosting or affiliation.

#### Scenario: Two sites with different hosts
- **WHEN** a visitor opens the showcase in Persian or English in either theme
- **THEN** Levelwise and Hubertus Pilates appear as equal cards in the same Sites section with no labels or badges
- **AND** the cards share edges on a phone, fit at 320px without sideways scrolling and align side by side on desktop

#### Scenario: A game
- **WHEN** a visitor opens the showcase
- **THEN** Valorians appears under Games with the same card as a site, and its button opens `https://valorians.ir`

#### Scenario: No eligible previews
- **WHEN** all entries of a kind are unpublished or use remote images
- **THEN** that section is absent and bots and valid sign-in integrations remain available
