## Where the code is

The console's code stays in `agent/Dalan.Agent/Console`, and `agent/Dalan.Console` compiles it with a link. Moving the folder now would change the client's tests, which read the page there, for no gain: it moves once, to its own repository. `Console/Console.props` holds the page as build items, so both programs embed the same files.

What only the separate program has is in `agent/Dalan.Console`: its start (`Main.cs`), launcher and update. They began as copies of the agent's `Launcher`, `Updater`, `ReleaseManifest` and `AgentVersion`; nothing is shared.

## The local login

- `ConsoleCommand.Alone` is true only in the program `console`. `dalan console` has neither `open` nor `auth local`, and a store that says `local` is refused there.
- With no provider saved and no gateway secret, `console` uses `local`. `console prepare` (Dalan's setup) sets `dalan`. The provider is one value, so two can never be on.
- The link is signed with the cookie key and has its time and a random part: nothing is written to disk. The console remembers the used ones and takes none made before it started, so a restart does not make a used link good again.
- The cookie carries `p: local`; a cookie of another provider is not a local login.
- The link names `127.0.0.1`, not `localhost`: a browser sends a cookie to every port of its host, and other programs' pages are usually opened on `localhost`.

Honest limit: another user of the same computer can read a command line for the moment the browser starts, and so the link. It works once; the owner then sees "used or too old" instead of the page.

## The launcher

`console start` runs `<data>/dalan/console-versions/<version>/console run`; `start --tunnel` does the same and passes the contract's lines on. The launcher always holds the console's stdin: closing it is the clean stop on every system, and a launcher that dies leaves no console.

- With `--tunnel`, a crash ends the launcher with the console's code: `dalan` starts it again, with a new proof. Only a switch to an update stays inside the launcher; the console it starts then gets the same first line.
- A new version is healthy when it serves. If it does not in 60 seconds, the launcher goes back.

## The update

`https://github.com/bezzad/console/releases/`: `latest/download/manifest.json` and `.sig`, then the file from the release of that version (`download/v<version>/`), so a release that comes in between cannot mix. The manifest also has `contract`; another number is not installed. The keys are a list (one in use, one spare) and empty now: with no key nothing is asked, and the page has no button.
