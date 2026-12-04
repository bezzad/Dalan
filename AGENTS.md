# Dalan agent instructions

Read [CLAUDE.md](CLAUDE.md) for repository workflows and architecture, and follow the mandatory design system in [docs/UI.md](docs/UI.md) for all product UI. Consult [docs/PAGES.md](docs/PAGES.md) and the applicable [OpenSpec requirements](openspec/specs/) before editing a screen.

Use the shared tokens in `ui/tokens.css`, shared styles in `ui/controls.css`, and the production component factories documented in the UI guide. Extend those primitives for reusable variants. Keep the console self-contained and use local embedded resources on standalone site pages.

Verify UI changes in English LTR and Persian RTL, in both themes and on narrow screens. Use the Development gallery and the advisory Playwright evidence workflow. Keep the baseline revision and capture settings with the comparison. Record the reused primitives, any necessary exception and the verification in the PR.
