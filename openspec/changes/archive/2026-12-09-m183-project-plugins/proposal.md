# m183: a project's plugins turn on and off, and the code index stays fresh

## Why
Owner (2026-12-08): codebase-memory should index a project again when a session's work is done, by default for
everyone who installs it. A project's OpenSpec and RTK buttons only turn on: a tap should also turn a plugin off for
that project. The owner wants good design and code plugins to choose from, and a project card that still reads well
on a phone with ten of them. A plugin is downloaded once; turning it on gets its latest version, turning it off only
turns it off for that project.

## What changes
- CON-103 (changed): every project tool is a toggle. On: get the latest version, then turn it on in the project's
  first folder. Off: only for that project. RTK off cuts the RTK block (and `@RTK.md`) from its CLAUDE.md and removes
  `RTK.md` (`rtk init --uninstall` works only with `-g`). OpenSpec off removes only its Claude skills and commands
  (`.claude/skills/openspec-*`, `.claude/commands/opsx`); `openspec/` stays, it holds the specs. OpenSpec runs with
  `--scope project`, so its skills belong to the project.
- CON-115: after a Claude or Codex turn that used a tool able to change files, the console runs
  `codebase-memory-mcp cli index_repository` on each folder of the project, in the background, one at a time per
  project, `reindex_delay` seconds after the last such turn. On when codebase-memory is installed; a project turns it
  off with its codebase-memory toggle. New settings: `reindex` (on), `reindex_delay` (30 s), `reindex_off` (projects).
- CON-116: eight Claude plugins from Anthropic's official list are offered per project: frontend-design and
  playwright (design), code-review, pr-review-toolkit, feature-dev, security-guidance, code-simplifier and context7
  (code). On: `claude plugin install <id> --scope local` (downloaded once, kept in Claude's plugin cache), then
  `update` and `enable` with `--scope local`; off: `claude plugin disable <id> --scope local`. Only the project's
  `.claude/settings.local.json` changes; other projects and the PC's own settings stay as they are.
- CON-117: the project card shows one folded row "Plugins · 3 of 11 on"; open, it shows a two-column grid of small
  toggle chips grouped as Design and Code. A chip is green with ✓ when on, grey when off, busy while its job runs,
  and shows the last output lines when it fails.
