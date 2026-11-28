# m58: a merge never fails over bots, sites or keys

## Why
The owner (2026-11-28): he made a new account by SMS, then added an email that had another account. The merge
answered "delete the bots first", though one account was empty. A merge must be quiet and automatic: everything of
the other account moves to the account that stays, and the old id is closed for ever. Tokens are not the reason:
a bot token is `<bot id>:<secret>` and an access key is `dalan_` and 256 random bits; neither names the user, so a
product can change owner with no new token. The reason was AUTH-32 ("a merge never moves a product").

## What changes
- AUTH-32 (changed): products choose which account stays, but never stop a merge: no more `both_have_products`
  or `other_has_products`. Kept: the admin's; else the only account with products; else this session's.
- AUTH-46 (new): everything of the other account moves to the kept one: bots (same id and token), sites and demos
  (same names), access keys, OAuth apps and consents, chats, files, notices and push devices. Identity moves its own
  rows in the merge transaction; Relay, Sites and Notification move theirs in their own transaction on `UserMerged`
  and are called again until done (rule 3: no transaction across schemas). The other account's id is never given
  again (a database sequence) and stays in `identity.merges` with the id it went into.
- AUTH-34 (changed): no product is lost; tokens of the other account's site logins (OAuth codes and tokens) end.
- REL-55 (changed): the gone user's bots change owner; a bot of anyone else keeps its owner.
- Client: the merge note says products move; the two refusal texts go.
- Still refused: a suspended account, two admins (SEC-15), two different phones, emails or GitHub ids (AUTH-33).
- No new setting.
