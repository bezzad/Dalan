# m94: the site guide makes or picks a site

## Why
The owner (2026-12-01, screenshot of `/guide/site`): step 3 showed `dalan http 3000 --name levelwise`, the builder's
first site, with no place to type a new name. A builder with a site could not start a second app from the guide; the
waiting box and the traffic table also followed any online site, not the one being started.

## What changes
- CLI-146 (new): step 3 of `/guide/site` has an app name field. A builder with no site gets a name from their username
  (as before). A builder with sites gets an empty field and a list "Choose one of my sites" with no site chosen. The run
  command, the waiting box and the traffic table follow the name in the field; a name that breaks SITE-02 shows
  `<name>` in the command. A new name needs no server call: the agent's first run claims it (SITE-03).
- CLI-111: "The app comes online" chooses `mysite` first. The port note no longer speaks of `mysite`.
- Client: `client/src/setupGuides.ts` (`siteFlow`), new texts in both languages.
- No new setting.
