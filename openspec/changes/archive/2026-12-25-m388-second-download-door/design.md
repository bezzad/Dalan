## An empty door

An installed or future `dalan` asks a door for `manifest.json` and `manifest.sig` and accepts only a manifest that its key signed. A 404 is an error for it. An empty answer or a 204 reads as "wrong signature" and is reported to the admin as a failed update. Only a signed manifest whose version is not newer reads as "up to date", and the server cannot sign.

So an empty v3 door answers with the old door's files, whole: manifest, signature and programs, always one release. A program on the newest release hears "up to date". One on an older 2.x would hear of the newest 2.x, the same as on the old door: the way to 3 goes through it. A 3.x is never offered a 2.x, because 2.x is older. No program needs a special case for "empty".

Open means that `agent-v3/manifest.json` is there. An open door serves only its own folder: a file it lacks is a 404, never the other door's.

## The folder

`agent-v3` is a sibling of `agent`, not a folder in it: an agent release replaces `agent` as a whole. Its name follows `Sites:AgentFolder` (that name and `-v3`), so there is no second setting to get wrong.

`deploy/agent-deploy.sh` reads the version in the signed manifest and picks the folder. So a 3.x release can never land on the old door by a forgotten option.

The server builds its own Linux agent too, for a server with no signed release. `scripts/build-release.sh` puts it by `agent/VERSION` in the folder of its door, or a new server would one day give the slim program to old versions.

## The install scripts

The server knows whether v3 is open, so it writes that in the script: `__DALAN_V3__` becomes the door's address, or nothing. With nothing, the script asks and runs nothing new: the same single download as today.

With v3 open the script asks the installed `dalan` (in the install folder, else on the PATH) for its version. Only 3 or higher, or no `dalan` at all, takes v3. A file that does not answer counts as old: the bridge is safe for everyone, the slim one is not.

`agent.Dockerfile` stays on the old door; a container is not updated in place and its volume may come from a 2.x. Step 7 decides that.

## The bridge in a GitHub Release

After step 7 the bridge cannot be built from main any more. Workflow `agent-keep` starts by itself after each green `agent-release` and does nothing unless that commit has the file `agent/BRIDGE`. Then it reads the eight files from the site's old door, checks the signature with the agent's public key and every hash, and makes the Release `agent-v<version>` from them: what is kept is what users get. The bridge commit (step 6) adds the marker; the commit that removes the console removes it.

It is a workflow of its own, not a job in `agent-release.yml`: a change of that file starts an agent release, which would replace the files of 2.224.0 with other bytes of the same version.

## A server move

`cutover` copies the folders that have a signed manifest before the old server stops, so it adds no downtime and a failure there changes nothing. They are not in the daily backup: 85 MB in each archive, for files that anyone can download. When the old server is dead, the bridge comes from its GitHub Release and the newest agent from a run of `agent-release` (docs/SERVER.md).
