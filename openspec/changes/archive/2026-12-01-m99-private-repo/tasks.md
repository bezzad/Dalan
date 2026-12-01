## 1. CI for a private repository
- [x] 1.1 Failing tests: Mac, Windows, ARM and Docker only in a release; docs-only scope; release files only in a release; tests file deleted (DEL-10)
- [x] 1.2 ci.yml: `scope` job, `if` on build, e2e, docker and agent, client tests in checks for docs only, `cleanup` job

## 2. Docs
- [x] 2.1 SERVER.md (private clone, repository secrets, read-only deploy key), TESTING.md, CLAUDE.md rule 11, ARCHITECTURE.md decision 84

## 3. Gate
- [x] 3.1 CI green on GitHub; review the whole diff; merge; archive m99
