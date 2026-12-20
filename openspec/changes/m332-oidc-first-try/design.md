# m332 design

- **RS256 next to ES256.** The root ES256 key keeps the `sub` key and Dalan's session tokens (AUTH-65). RSA keys (2048 bit)
  live in `identity.oauth_keys` with a new `alg` column, sealed like rotated EC keys, made at the first start and rotated on
  the same schedule. Each algorithm has its own current key; the JWKS has all published keys of both. A changed root key
  makes every sealed row useless, so they all go and new ones are made.
- **Per client.** `oauth_clients.id_token_alg`: existing rows `ES256` (their apps already check ES256), new rows `RS256`
  (the default of OIDC Core 1.0 section 15.1 and every library). Discovery lists `RS256` first.
- **Rollback.** The old binary never read `alg`; Down deletes the RS256 keys and drops both columns.
- **Account requirement at authorize** (part 2): `dalan_account=<one of the five names>`; combined with the client's
  policy into the weakest policy that meets both; kept with the code and the refresh token, so the policy claim says what
  was really asked. Not `acr_values`: `acr` is about how the person logged in (AUTH-58), not about the account.
- **Diagnostics.** Atomically prepend a sanitized result and trim the per-client `sign_ins` array. Reset it on a change
  of owner. Do not persist arbitrary error details or callback queries. Test login uses the owner's current session,
  the same policy and signing code, and returns the decoded payload only. It creates no lasting grant. Down drops the
  diagnostic column. The preceding migration adds nullable `asked_account` to codes, access and refresh tokens.
