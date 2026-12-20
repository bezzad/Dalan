// Sign in with Dalan: a small web server (a confidential app) in TypeScript, with no package.
// Node.js 24 or newer runs it as it is:
//   DALAN_ISSUER=<Dalan's address> DALAN_CLIENT_ID=<client id> DALAN_CLIENT_SECRET=<secret> CALLBACK_URL=<callback URL> node server.ts
// Register <this server>/callback as a callback URL of the app. Open <this server>/login.
import { createServer, type IncomingMessage } from "node:http";
import { createHash, randomBytes } from "node:crypto";

const issuer = required("DALAN_ISSUER").replace(/\/+$/, "");
const clientId = required("DALAN_CLIENT_ID");
const clientSecret = required("DALAN_CLIENT_SECRET");
const port = Number(process.env.PORT ?? 3000);
const callback = required("CALLBACK_URL");

interface Discovery { issuer: string; authorization_endpoint: string; token_endpoint: string; jwks_uri: string }
interface Claims { iss: string; sub: string; aud: string; exp: number; iat: number; nonce?: string; name?: string; [claim: string]: unknown }
interface Pending { state: string; nonce: string; verifier: string; until: number }

const discovery = await getJson<Discovery>(`${issuer}/.well-known/openid-configuration`);
if (discovery.issuer !== issuer) throw new Error(`The discovery names another issuer: ${discovery.issuer}`);

// One entry per login that started in this browser, keyed by a cookie. Use your own session store in production.
const pending = new Map<string, Pending>();

createServer(async (request, response) => {
  try {
    response.setHeader("Cache-Control", "no-store");
    response.setHeader("Referrer-Policy", "no-referrer");
    const url = new URL(request.url ?? "/", callback);
    if (url.pathname === "/login") {
      const login: Pending = { state: random(), nonce: random(), verifier: random(32), until: Date.now() + 10 * 60_000 };
      const id = random();
      pending.set(id, login);
      setTimeout(() => pending.delete(id), 600_000).unref();
      const to = new URL(discovery.authorization_endpoint);
      to.search = new URLSearchParams({
        response_type: "code", client_id: clientId, redirect_uri: callback, scope: "openid profile",
        state: login.state, nonce: login.nonce, code_challenge: sha256(login.verifier), code_challenge_method: "S256",
      }).toString();
      const secure = new URL(callback).protocol === "https:" ? "; Secure" : "";
      response.writeHead(302, { Location: to.href, "Set-Cookie": `dalan_login=${id}; HttpOnly; SameSite=Lax; Path=/; Max-Age=600${secure}` }).end();
      return;
    }
    if (url.pathname === "/callback") {
      const id = cookie(request, "dalan_login");
      const login = id ? pending.get(id) : undefined;
      if (id) pending.delete(id);
      if (!login || login.until < Date.now() || url.searchParams.get("state") !== login.state) {
        response.writeHead(400).end("This login is unknown or old. Start again at /login.");
        return;
      }
      // RFC 9207: Dalan names itself in every answer, so an answer of another provider is never taken for Dalan's.
      if (url.searchParams.get("iss") !== discovery.issuer) {
        response.writeHead(400).end("This answer is not from Dalan. Start again at /login.");
        return;
      }
      const error = url.searchParams.get("error");
      if (error) {
        response.writeHead(403, { "Content-Type": "text/plain" }).end(`Dalan answered ${error}.`);
        return;
      }
      const tokens = await swapCode(url.searchParams.get("code") ?? "", login.verifier);
      const claims = await checkIdToken(tokens.id_token, login.nonce);
      // The person is logged in: start your own session with claims.sub (stable for this app) here.
      response.writeHead(200, { "Content-Type": "application/json" }).end(JSON.stringify({ sub: claims.sub, name: claims.name ?? null }));
      return;
    }
    response.writeHead(404).end();
  } catch {
    response.writeHead(500).end("The login failed.");
  }
}).listen(port, () => console.log(`Listening on ${callback.replace(/\/callback$/, "")}`));

/** The token step: the code, the PKCE verifier and the client secret (HTTP Basic, each part form-encoded). */
async function swapCode(code: string, verifier: string): Promise<{ id_token: string; access_token: string; expires_in: number }> {
  const answer = await fetch(discovery.token_endpoint, {
    method: "POST",
    headers: { Authorization: `Basic ${btoa(`${encodeURIComponent(clientId)}:${encodeURIComponent(clientSecret)}`)}` },
    body: new URLSearchParams({ grant_type: "authorization_code", code, redirect_uri: callback, code_verifier: verifier }),
  });
  if (!answer.ok) throw new Error(`The token step answered ${answer.status}: ${await answer.text()}`);
  return await answer.json() as { id_token: string; access_token: string; expires_in: number };
}

/** The two signatures Dalan uses for ID tokens (Web Crypto names). */
const algorithms = {
  RS256: { key: { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" }, verify: { name: "RSASSA-PKCS1-v1_5" } },
  ES256: { key: { name: "ECDSA", namedCurve: "P-256" }, verify: { name: "ECDSA", hash: "SHA-256" } },
};

/** Checks the ID token: RS256 or ES256 signature with a key of the JWKS, then iss, aud, exp, iat and nonce. */
async function checkIdToken(token: string, nonce: string): Promise<Claims> {
  const [head, body, signature, extra] = token.split(".");
  if (!head || !body || !signature || extra !== undefined) throw new Error("This is not a JWT.");
  const header = JSON.parse(Buffer.from(head, "base64url").toString()) as { alg: string; kid: string };
  // RS256 (the default) or ES256, as the app's settings in Dalan say.
  const algorithm = Object.hasOwn(algorithms, header.alg) ? algorithms[header.alg as keyof typeof algorithms] : undefined;
  if (!algorithm) throw new Error(`Unexpected alg ${header.alg}`);
  const { keys } = await getJson<{ keys: (JsonWebKey & { kid: string })[] }>(discovery.jwks_uri);
  const jwk = keys.find(key => key.kid === header.kid);
  if (!jwk) throw new Error(`No key ${header.kid} in the JWKS.`);
  const key = await crypto.subtle.importKey("jwk", jwk, algorithm.key, false, ["verify"]);
  const valid = await crypto.subtle.verify(algorithm.verify, key, new Uint8Array(Buffer.from(signature, "base64url")),
    new TextEncoder().encode(`${head}.${body}`));
  if (!valid) throw new Error("The signature is wrong.");
  const claims = JSON.parse(Buffer.from(body, "base64url").toString()) as Claims;
  const now = Date.now() / 1000;
  if (claims.iss !== discovery.issuer) throw new Error("Wrong iss.");
  if (claims.aud !== clientId) throw new Error("Wrong aud.");
  if (!claims.sub || !Number.isFinite(claims.exp) || !Number.isFinite(claims.iat)) throw new Error("Missing ID token claims.");
  if (claims.exp <= now - 60 || claims.iat > now + 60) throw new Error("The token is old or from the future.");
  if (claims.nonce !== nonce) throw new Error("Wrong nonce.");
  return claims;
}

async function getJson<T>(address: string): Promise<T> {
  const answer = await fetch(address);
  if (!answer.ok) throw new Error(`${address} answered ${answer.status}`);
  return await answer.json() as T;
}

function random(bytes = 16): string {
  return randomBytes(bytes).toString("base64url");
}

function sha256(text: string): string {
  return createHash("sha256").update(text).digest("base64url");
}

function cookie(request: IncomingMessage, name: string): string | undefined {
  return request.headers.cookie?.split(";").map(part => part.trim().split("=")).find(([key]) => key === name)?.[1];
}

function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`Set ${name}.`);
  return value;
}
