# UI audit and design system consolidation

Status: **initial source audit (2026-12-03)**. The implementation and verification log is at the end of this file.
Source reference: `cb95b9fa35d57820e6d63b3dbb8e635747592552` (PR #297).
Live target: https://dalanet.ir. The network available to this audit could not resolve the site or clone the repository. GitHub source reads worked. No live or full local browser screenshots were obtained; no browser, functional or CI tests were run. Do not treat any suspected layout defect as reproduced. Do not merge a UI change before a real browser baseline.

## Scope and invariants

This is not a redesign. Keep the approved ngrok-inspired Dalan identity, routes, navigation, business logic, Persian/English, light/dark, fonts, public hero, chat, console and cinematic 404 artwork. Use plain TypeScript and existing DOM helpers. No new framework, theme, remote assets or dependency merely for consolidation. Keep legitimate page-specific and semantic variants, including bot-supplied keyboards, content links in chat/AI answers, and approved login/hero treatments. The agent remains Native AOT with embedded assets, no runtime dependency on the main website. Keep gate pages isolated, CSP and existing authentication intact.

## Findings, by priority

| ID | Priority | Source evidence | Action / acceptance |
|---|---|---|---|
| A01 | P0 audit blocker | Live URL inaccessible; full production client could not be built here. | Capture the browser matrix below against a known deployed version and a reproducible fixture build. Record inaccessible cases; never substitute mock screenshots for live evidence. |
| A02 | P1 accessibility candidate | `client/public/app.css`: dark `--control-line:#2f3533` on `--surface:#1c201f` is 1.32:1, on `--bg:#141716` is 1.44:1. Console dark control line `#4a524f` on the same surface is 2.05:1. Light PWA control line is 3.28:1 on white, 3.14:1 on its background. CLI-71 currently specifies light only. | Verify where a control boundary is necessary to identify the control; check text, states and focus separately. Propose the smallest accessible dark boundary correction, with screenshots and owner review if visually significant. Do not change global `--line` or decorative borders. |
| A03 | P1 historical defect / verify | `m126-note-box-spacing`, CLI-174, `flow.ts::readyView`, `boxes.spec.ts`: the previous touching guide/status box and oversized action are already addressed in inspected source. | Reuse that rule; verify console online/offline/missing, bot, site and domain guides in both directions and themes. Do not reimplement or claim this is still broken. |
| A04 | P2 confirmed duplication | Main and console `app.css` each contain light tokens, system-dark and explicit-dark declarations, shared palette, button/field/card styling. Common values match in many places; radii, dark control lines and typography differ. | Centralize truly equal values mechanically; preserve differences initially as documented scoped overrides. Build/embed assets locally for each host. Prove computed values and screenshots unchanged. |
| A05 | P2 confirmed duplication | Main `buttons.ts`, `ask.ts`, `toast.ts`, `settings/row.ts`; console `web/ui.js` has its own iconButton, dialog/ask, toast, field, choice, card. Main login/builder also assemble fields separately. | Reuse existing helpers first inside each surface; extract shared primitives only where markup, semantics and behavior match. Do not force a shared runtime bundle. |
| A06 | P2 source divergence / approval boundary | `PasskeyPage.cs` uses blue accent, system font and inline CSS; `SitePages.cs` has its own fallback palette and retry style. | Inventory separately; verify actual gate screens. Preserve approved standalone variants unless owner approves a visual change. Maintain nonce, local availability and registration/login behavior. |
| A07 | P2 governance gap | Existing `docs/UI.md`, `CLAUDE.md`, `links.test.ts` enforce links/back; root AGENTS.md was not found on the default branch. No /design-system route was found in the inspected route tables. | Add a short Codex entry point referencing the same rules; propose a living gallery, token/component checks, and a narrow exception list. |
| A08 | P2 regression coverage gap | Existing `tests/client-e2e/playwright.config.ts` runs desktop Chromium and iPhone WebKit; `scripts/ci.sh` calls browser tests. `docs/TESTING.md` still has an older statement that no browser test is in the gate. | Expand existing Playwright harness, not a second runner. Add tablet, narrow and landscape cases, themes and deterministic screenshot comparisons. Correct the stale docs after checking workflow. |

Priorities A01–A08 are audit priorities, not claims about production severity. Overlap, clipping, wrap, focus, touch targets, typography and accessibility beyond the calculated token contrast require real rendering and interaction evidence.

## Component inventory (initial, not exhaustive)

| Family | Canonical starting point | Scope / variants to retain |
|---|---|---|
| Palette, type, spacing, radius, shadow | client/public/app.css and docs/UI.md | Light/dark, Persian/English, semantic and surface-specific values; Inter/Vazirmatn, display fonts, code monospace, console terminal font |
| Buttons/links | client/src/buttons.ts, app.css | Plain, primary, danger, small, back, round, external, AI; approved CTA/login overrides; keyboard semantics |
| Form fields | client app.css, login.ts field; settings/row.ts; console ui.js field/choice | Inputs, selects, textareas, errors, disabled, help, settings forms; preserve label/control binding |
| Cards, rows, status badges | .card, .rows, settings/row.ts settingRow/rowForm/badge/methodCard | List, setting, login, plan and warning variants |
| Dialogs | client/src/ask.ts and dialog.modal CSS; console ui.js dialog/ask/askText | Confirmation, cancel, destructive, keyboard and focus behavior |
| Toasts | client/src/toast.ts and console ui.js toast | ok, error, info; keep timing and dismissal |
| Note/status | client/src/flow.ts readyView, .waiting/.console-have/.card.problems | CLI-174; sentence then small action, 5px minimum separation, 32px page spacing |
| Tables and admin lists | Existing admin.ts and table/row CSS | Preserve responsive behavior, table semantics and actions; further inventory from full checkout |
| Header, navigation, menus | docs/UI.md, app.css, existing public/dashboard/chat headers | Different roles and screen types; approved header buttons and RTL mirroring |
| Artwork and special UI | client/src/tunnel.ts, SitePages.cs Tunnel; hero graphics and chat | Protected. No geometry, gradient, asset or animation changes as part of routine consolidation |
| Console | agent/Dalan.Agent/Console/web/app.css, ui.js | Embedded, local-first, console-specific controls and terminal |
| Passkey and proxy gate | PasskeyPage.cs, SitePages.cs | Security boundary and standalone rendering; no remote CSS or authentication changes |

## Baseline and acceptance matrix

Use docs/PAGES.md as the source inventory, checking client/src/pages.ts, settings/model.ts, ClientApp.cs and console/gate routes for missing entries. For each page record route, state, role, language/direction, theme, viewport, browser, deployment/build SHA and screenshot path. Use synthetic data for private screens; never put actual tokens, personal details, passkey material or admin logs in screenshots.

- Public: /, /showcase, /guide, /guide/bot, /guide/site, /guide/domain, /guide/console, /guide/login, /faq, /about, /contact, /privacy, /changelog, /privacy-preferences, /verify-email, /oauth/authorize, /@missing and unknown route.
- Signed-in: every dashboard route and detail route in docs/PAGES.md, workspace, profile, security, inbox, notifications, preferences, keys, admin tables/detail/overview/requests/settings/access/audit/backup; chat including offline/typing/long messages, dialog, reply keyboard and viewer. Use representative user, builder, admin with 2FA and forbidden states. Cover login and all relevant guide branches.
- Console: each tab and state, sessions, provider/account setup, long names, modal, menu, composer, markdown. Gate: login/registration, safe failed/missing site and retry states; use fixtures.
- Viewports (proposed): 320x740, 360x740, 390x844, 740x360, 768x1024, 1024x768, 1440x900. Desktop Chromium and mobile WebKit from current harness; verify real mobile Safari separately when available.
- Every route/state: en/LTR and fa/RTL, light and dark. Also test system theme resolution. Capture page and viewport screenshots where scroll/sticky behavior matters; capture interactive focus, hover, pressed, disabled, errors, loading, empty and open overlay states where applicable.
- Before capture: use the same fonts, browser version, viewport, DPR, locale, fixture data and readiness in both builds. Await fonts and explicit ready selectors; stabilize time/animation only in the harness, not production. Avoid masking defects. Separate real live screenshots from reproducible fixture snapshots.
- Check document and nested scroll widths, intended horizontal scrolling, clipping, overlap (exclude purposeful layers), 5px rule where relevant, menu bounds, text wrapping, labels, accessible names, contrast, keyboard focus/order, reduced motion and intended tap target sizes.
- Compare affected route/state screenshots with fixed environment. Unchanged regions should be pixel-equivalent; no blanket threshold increases or automatic snapshot acceptance. Record each approved difference with defect ID, expected bounds, before/after paths and owner approval when significant. Run functional tests and existing CI once per review-ready PR; preserve repository rule 11.

## Proposed milestones (owner review before applying)

1. **Baseline**: complete route/state inventory, capture live and reproducible browser screenshots; reproduce and prioritize issues. Extend the existing harness on an isolated branch.
2. **Equivalent consolidation**: identify shared CSS declarations and existing production helpers, add test-first checks for computed styles/semantics, factor one family at a time. Preserve scoped variants and compare affected screens.
3. **Defect fixes**: one documented, reproduced issue at a time; smallest necessary change. Stop for owner approval before significant aesthetic, structural or identity change.
4. **Living gallery**: internal /design-system route, reuse actual production component factories/classes and language/theme controls. No real data, API side effects or fake copies of production styles. Show variants, actual sizes, focus, hover, disabled, loading, empty and error examples as relevant. Access policy is an owner decision: development-only or authenticated internal access. Add host/client route tests, docs/PAGES.md and screenshot cases. Console and gate variants should be documented or demonstrated in their own existing runtime, not falsely represented as main-site components.
5. **Governance**: docs/UI.md remains source of truth; CLAUDE.md and AGENTS.md point to it; add OpenSpec changes with unique rule IDs and failing tests before implementation. Preserve links.test.ts. Extend static checks for new unapproved raw palette values, duplicate token definitions, forbidden links, direction-sensitive layout values, and component variant drift; keep explicit reviewed exceptions for art/semantic variants. Use existing CI with a bounded screenshot matrix and artifacts; no new frontend stack.

### Proposed OpenSpec requirements (not allocated rule IDs; no spec has been applied)

- Canonical tokens and components: existing values and behavior are preserved unless the owner approves a change or an evidenced low-risk defect is corrected; new code uses the documented primitives or a reviewed exception.
- Visual evidence: each UI change has deterministic before/after screenshots for affected route/state combinations, with a record of intentional differences; existing functional tests remain green.
- Internal gallery: examples are actual production components and follow current language/theme, with no business side effects or unauthorized access.
- Protected artwork and semantics: no unauthorized changes to approved illustration, brand, navigation, or business flows; standalone embedded surfaces remain local and self-contained.

## Delivery status

| Phase | Verified status |
|---|---|
| Baseline and visual audit | Repository inventory, live public spot checks and full fixture evidence are recorded below. The signed-in ngrok dashboard was unavailable. |
| Canonical system and gallery | Shared styles, production component reuse, specs and the Development-only gallery landed in [PR #300](https://github.com/bezzad/Dalan/pull/300). |
| Visual and functional verification | The final PR revision passed [CI](https://github.com/bezzad/Dalan/actions/runs/47298483945) and [the scoped visual workflow](https://github.com/bezzad/Dalan/actions/runs/47298493310). Routine visual runs now capture affected Chromium cases. |
| Contributor instructions | PR #300 added the UI guide references. The governance follow-up adds the Claude Code import and extends CI checks for instruction wiring and shared token overrides. Review still checks component reuse and visual details. |
| Follow-up defects | The follow-up fixes guide button contrast and card headers, with a browser regression test and a scoped screenshot case for the guide index. |

## Owner clarification (2026-12-03)
The consolidated design system SHALL supersede the previous design system, not coexist with it. Update docs/UI.md in place as the single normative visual reference; reconcile existing OpenSpec requirements and agent instructions with it. Migrate all consumers incrementally, then remove obsolete duplicate tokens, component implementations and conflicting rules only after equivalent behavior and visual regression checks. Preserve approved visual values, semantic variants and isolated runtime packaging. The /design-system gallery must consume the same production primitives, never a parallel theme. This clarification does not authorize a redesign or bypass the browser baseline gate.

## PR #300 implementation log

- [x] Verified the original PR head `13aa0239900685b1260c073a98dc13ca0d79aed4` and successful fixture CI run 47196979506.
- [x] Integrated main at `f60c2d46aa3d26de1842b9d4ec8ad807eb5cdf6e`. The pre-style baseline is `4e1b6771e77fcd6d9d52a7ce9daa208206152ac5`.
- [x] Inspected the live Persian landing page at desktop and mobile widths, and mobile sign-in, in Chromium. Inspected ngrok's live landing and sign-in. Its authenticated dashboard redirected to sign-in.
- [x] Inspected fixture baselines for the dashboard app list, admin users, dark login, dark console and 404. The weak borders on dark login and console controls are visible in the baseline. This change uses a separate accessible control-border token rather than darkening the decorative dividers.
- [x] Consolidated shared tokens and control styles, migrated standalone gates and added the development gallery and canonical documentation.
- [x] Traced the 320px gallery overflow in Chromium and WebKit to intrinsic grid width from a method card and the sample table. Bound the tracks to the available width and let method card actions wrap.
- [x] Used axe-core to check WCAG A/AA rules on representative Chromium screens. Corrected the amber label contrast, made the scrollable command keyboard-focusable, aligned the console microphone name with its badge, and enabled console pinch zoom. The pale footer wordmark is a decorative brand treatment.
- [x] Reproduced a 1px Preferences overflow at 390px. The light theme swatch shared its class with the bot status light. The swatches now use canonical tokens in their own theme scope.
- [x] Verified the full capture matrix and published all six comparison reports in [ui-test](https://github.com/bezzad/Dalan/actions/runs/47221321894). WebKit desktop passed on the second attempt after a browser process closed during capture.
- [x] Verified implementation revision `3bfc6ae` in [full CI](https://github.com/bezzad/Dalan/actions/runs/47221326557) with deployment disabled. All 1,474 .NET tests passed. The UI workflow passed 466 unit tests and 294 functional browser tests.

The approved implementation plan supersedes this audit's early owner-review checkpoints. The original CI artifact was downloaded through the GitHub connector. It contains 72 original fixture screenshots. The advisory workflow recreates the before images from the integrated baseline and uses identical test fixtures for both revisions.
