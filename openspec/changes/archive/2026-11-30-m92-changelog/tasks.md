# Tasks

Owner asked 2026-11-30: "add changelog to website as public under footer / Resources / changelogs ... tag fixes".

- [x] 1. `client/src/changelog.ts`: versions as deploy/version.sh, fix words, the Tehran time (CLI-145); tests
- [x] 2. `client/build.mjs` writes `dist/changelog.json`, left out of the service worker's hash; CI build job with the whole history
- [x] 3. The page `/changelog`, the footer link under Resources, the host serves the address; tests
- [x] 4. docs/PAGES.md
- [x] 5. Check on the live site (owner saw it, 2026-11-30), then archive this change
