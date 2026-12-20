// Sign in with Dalan in the browser. Register a public app with PKCE.
// Serve both files together and register the URL of index.html as the callback.

/** Step 1: keep a new state, nonce and PKCE verifier in this tab, then go to Dalan. */
export async function login(config) {
  const discovery = await getJson(`${config.issuer}/.well-known/openid-configuration`);
  if (discovery.issuer !== config.issuer) throw new Error("The discovery names another issuer.");
  const login = { state: random(16), nonce: random(16), verifier: random(32) };
  sessionStorage.setItem("dalan_login", JSON.stringify(login));
  const to = new URL(discovery.authorization_endpoint);
  to.search = new URLSearchParams({
    response_type: "code", client_id: config.clientId, redirect_uri: config.redirectUri, scope: config.scope ?? "openid profile",
    state: login.state, nonce: login.nonce, code_challenge: await sha256(login.verifier), code_challenge_method: "S256",
  }).toString();
  location.assign(to.href);
}

/** Step 2, on the callback page: check the state and iss, swap the code (client_id and verifier only), check the ID token. */
export async function finish(config) {
  const back = new URL(location.href).searchParams;
  const login = JSON.parse(sessionStorage.getItem("dalan_login") ?? "null");
  sessionStorage.removeItem("dalan_login");
  if (!login || back.get("state") !== login.state) throw new Error("This login is unknown. Start again.");
  const discovery = await getJson(`${config.issuer}/.well-known/openid-configuration`);
  if (discovery.issuer !== config.issuer) throw new Error("The discovery names another issuer.");
  // RFC 9207: the answer names its issuer, so an answer of another provider is never taken for Dalan's.
  if (back.get("iss") !== discovery.issuer) throw new Error("This answer is not from Dalan.");
  if (back.get("error")) throw new Error(`Dalan answered ${back.get("error")}.`);
  const answer = await fetch(discovery.token_endpoint, {
    method: "POST",
    body: new URLSearchParams({
      grant_type: "authorization_code", code: back.get("code") ?? "", redirect_uri: config.redirectUri,
      client_id: config.clientId, code_verifier: login.verifier,
    }),
  });
  const tokens = await answer.json();
  if (!answer.ok) throw new Error(`The token step answered ${tokens.error}.`);
  return checkIdToken(tokens.id_token, discovery, config.clientId, login.nonce);
}

/** The two signatures Dalan uses for ID tokens (Web Crypto names). */
const algorithms = {
  RS256: { key: { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" }, verify: { name: "RSASSA-PKCS1-v1_5" } },
  ES256: { key: { name: "ECDSA", namedCurve: "P-256" }, verify: { name: "ECDSA", hash: "SHA-256" } },
};

/** The RS256 or ES256 signature with a key of the JWKS, then iss, aud, exp, iat and nonce. */
async function checkIdToken(token, discovery, clientId, nonce) {
  const [head, body, signature, extra] = token.split(".");
  if (!head || !body || !signature || extra !== undefined) throw new Error("Malformed ID token.");
  const header = JSON.parse(text(head));
  // RS256 (the default) or ES256, as the app's settings in Dalan say.
  const algorithm = Object.hasOwn(algorithms, header.alg) ? algorithms[header.alg] : undefined;
  if (!algorithm) throw new Error(`Unexpected alg ${header.alg}`);
  const { keys } = await getJson(discovery.jwks_uri);
  const jwk = keys.find(key => key.kid === header.kid);
  if (!jwk) throw new Error(`No key ${header.kid} in the JWKS.`);
  const key = await crypto.subtle.importKey("jwk", jwk, algorithm.key, false, ["verify"]);
  const valid = await crypto.subtle.verify(algorithm.verify, key, bytes(signature),
    new TextEncoder().encode(`${head}.${body}`));
  if (!valid) throw new Error("The signature is wrong.");
  const claims = JSON.parse(text(body));
  const now = Date.now() / 1000;
  if (claims.iss !== discovery.issuer || claims.aud !== clientId) throw new Error("Wrong iss or aud.");
  if (!claims.sub || !Number.isFinite(claims.exp) || !Number.isFinite(claims.iat)) throw new Error("Missing ID token claims.");
  if (claims.exp <= now - 60 || claims.iat > now + 60) throw new Error("The token is old or from the future.");
  if (claims.nonce !== nonce) throw new Error("Wrong nonce.");
  return claims;
}

async function getJson(address) {
  const answer = await fetch(address);
  if (!answer.ok) throw new Error(`${address} answered ${answer.status}`);
  return answer.json();
}

function random(size) {
  return base64url(crypto.getRandomValues(new Uint8Array(size)));
}

async function sha256(value) {
  return base64url(new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(value))));
}

function base64url(data) {
  return btoa(String.fromCharCode(...data)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

function bytes(value) {
  const plain = atob(value.replace(/-/g, "+").replace(/_/g, "/"));
  return Uint8Array.from(plain, char => char.charCodeAt(0));
}

function text(value) {
  return new TextDecoder().decode(bytes(value));
}
