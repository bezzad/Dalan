## What the server really sends

Read in `SiteProxy.cs` before requiring the header: every visitor request of a site takes one way (`HandleAsync`, `RelayAsync`, `ForwardAsync`, `RequestHeaders`), and only there `hub.Send` is called. Pages, event streams, POSTs and uploads are all that same way; the tunnel carries no visitor WebSocket. In mode `passkey` the gate gives a login with the check's time for each request it lets through, so the header is always there. In any other mode the login is null or has no time, and a visitor's own copy is always dropped.

## Decisions

- **Order of the checks**: loopback and proof, forwarded host, passkey time, then the question to the public address. The cheap local ones first; all must hold.
- **127.0.0.1 follows the proof**: the forwarder picks 127.0.0.1 when the request carries the agent's proof, not from a second flag. So the proof can never go to `localhost`.
- **`Host` stays `localhost:<port>`** for every site, so nothing the console builds from it changes.
- **The time is only checked to be there** (a whole number above 0). The shell's fresh-login check keeps using the page load, as today.
- **An open stream** that began under the passkey is not cut; the next request is refused.

## Limit

A bad program of the same OS user can still read that user's files. No local lock stops that fully.
