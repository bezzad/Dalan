# m104: a site served inside the agent (console prerequisite 1.4)

## Why
The Dalan console (m100) is a site that the agent serves itself: no local app, no local port, nothing listening on the
PC (design section 2). Today every site forwards to `localhost:<port>` (AGT-07).

## What changes
- AGT-24 (from m100, now with its test): `TunnelClient` takes `InProcess`, a map of site name to an
  `HttpMessageHandler` inside the agent. A request for such a site goes to that handler instead of `localhost`; the
  same forwarder sends the answer, so parts and streaming (AGT-12), the request line (AGT-17) and a visitor who leaves
  work as for a forwarded site.
- No command uses it yet: the console (stage 3) adds the first handler. No new setting, no server change.
