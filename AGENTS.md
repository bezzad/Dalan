# Dalan agent instructions

Read [CLAUDE.md](CLAUDE.md) for repository workflows and architecture, and follow the mandatory design system in [docs/UI.md](docs/UI.md) for all product UI. Consult [docs/PAGES.md](docs/PAGES.md) and the applicable [OpenSpec requirements](openspec/specs/) before editing a screen.

Use the shared tokens in `ui/tokens.css`, shared styles in `ui/controls.css`, and the production component factories documented in the UI guide. Extend those primitives for reusable variants. Keep the console self-contained and use local embedded resources on standalone site pages.

For the embedded agent console, follow [docs/CONSOLE-UI.md](docs/CONSOLE-UI.md).

Verify UI changes in English LTR and Persian RTL, in both themes and on narrow screens. Use the Development gallery and the advisory Playwright evidence workflow. Keep the baseline revision and capture settings with the comparison. Record the reused primitives, any necessary exception and the verification in the PR.

GitHub does not block a merge or release for UI problems (owner, 2026-12-04); you do. Before a merge, read the PR's `ui-test` evidence and the design-system tests in `pr-checks`. On a real UI problem (layout, RTL, contrast, a failed design-system test), do not merge or release: fix and push (checks run again by themselves). If it is only noise, say why in the PR first.

Automation first (DEL-19, rule 15 in CLAUDE.md): `pr-checks` starts by itself for every PR to main and every new commit; never start it by hand and never ask the owner to run `gh`, press "Run workflow" or start a test. Merge only with `scripts/pr-merge.sh <pr>`, which needs a finished, green `pr-checks` run of the head commit.
