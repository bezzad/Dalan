## ADDED Requirements

### Requirement: OPS-21 Server setup from GitHub
Workflow `server-setup` SHALL run `deploy/install.sh` on a GitHub runner after a push to main that changes `deploy/`, `global.json` or a workflow, and by hand, with `SITES_DOMAIN`, `ARVAN_API_KEY`, `PULL_DEPLOY=1` and the deploy user's key read from the server, one run at a time with the deploy by hand. `deploy/ci-ssh.sh` SHALL log in as root to the server in `DEPLOY_HOST` with `SERVER_ROOT_SSH_KEY` and only a host key pinned in `DEPLOY_KNOWN_HOSTS`.

#### Scenario: GitHub cannot reach the server
- **GIVEN** the server does not answer on port 22 from GitHub
- **WHEN** the workflow runs
- **THEN** it fails after three tries with "GitHub cannot reach <server>" and says to run `install.sh` from the owner's computer

#### Scenario: A secret is missing
- **GIVEN** `SERVER_ROOT_SSH_KEY` is empty, or `DEPLOY_KNOWN_HOSTS` has no key for the server
- **WHEN** the workflow runs
- **THEN** it fails at once and names the secret, and nothing reaches the server

#### Scenario: The key is refused or the host key differs
- **GIVEN** the server refuses the key, or answers with another host key
- **WHEN** the workflow runs
- **THEN** it fails and says where the public key goes, or to put the new `ssh-keyscan` output in `DEPLOY_KNOWN_HOSTS`
