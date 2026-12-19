#!/usr/bin/env bash
# Sign in with Dalan by hand, with curl, jq and openssl, for a public app (no secret).
# For a confidential app, add -u "$CLIENT_ID:$CLIENT_SECRET" to the token call and leave client_id out of its form.
#   DALAN=<Dalan's address> CLIENT_ID=<client id> REDIRECT_URI=<a callback URL of the app> bash login.sh
set -euo pipefail
: "${DALAN:?Set DALAN}" "${CLIENT_ID:?Set CLIENT_ID}" "${REDIRECT_URI:?Set REDIRECT_URI}"

DALAN=${DALAN%/}

b64url() { openssl base64 -A | tr '+/' '-_' | tr -d '='; }
uri() { jq -rn --arg value "$1" '$value | @uri'; }

# 1. PKCE: a random verifier and its S256 challenge; a random state.
verifier=$(openssl rand 32 | b64url)
challenge=$(printf '%s' "$verifier" | openssl dgst -sha256 -binary | b64url)
state=$(openssl rand 16 | b64url)

# 2. The person opens this address, logs in and allows the app.
echo "Open this address in a browser:"
echo "$DALAN/oauth/authorize?response_type=code&client_id=$(uri "$CLIENT_ID")&redirect_uri=$(uri "$REDIRECT_URI")&scope=openid%20profile&state=$state&code_challenge=$challenge&code_challenge_method=S256"

# 3. Dalan sends the browser to REDIRECT_URI?code=...&state=... Paste that whole address.
read -r -p "Paste the address you came back to: " back
[ "$(sed -n 's/.*[?&]state=\([^&]*\).*/\1/p' <<< "$back")" = "$state" ] || { echo "Wrong state" >&2; exit 1; }
# RFC 9207: the answer names Dalan as its issuer.
[ "$(sed -n 's/.*[?&]iss=\([^&]*\).*/\1/p' <<< "$back")" = "$(uri "$DALAN")" ] || { echo "Not an answer of $DALAN" >&2; exit 1; }
code=$(sed -n 's/.*[?&]code=\([^&]*\).*/\1/p' <<< "$back")
[ -n "$code" ] || { echo "No code in the response" >&2; exit 1; }

# 4. Swap the code for tokens (within a minute; a code works once).
tokens=$(curl -sS --fail-with-body "$DALAN/oauth/token" \
  -d grant_type=authorization_code --data-urlencode "code=$code" -d "code_verifier=$verifier" \
  --data-urlencode "redirect_uri=$REDIRECT_URI" --data-urlencode "client_id=$CLIENT_ID")

# 5. Ask who logged in. A server checks the ID token with a library instead (see "JWKS and validation").
curl -sS --fail-with-body "$DALAN/oauth/userinfo" -H "Authorization: Bearer $(jq -r .access_token <<< "$tokens")"
echo
