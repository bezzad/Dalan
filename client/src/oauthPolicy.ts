// CLI-190: the rules of a Login with Dalan client in plain words: the five account requirements (AUTH-57), the five
// authentication rules (AUTH-58), what this server can do (AUTH-67), and a preview of what a login asks and what the app gets
// (AUTH-60, AUTH-61, AUTH-70). Pure logic, so tests run without a browser; the card is in `oauthCard.ts`.
import type { TextKey } from "./i18n.ts";
import { latinDigits } from "./digits.ts";

export const accountPolicies = [
  "ANY_DALAN_ACCOUNT", "VERIFIED_EMAIL", "VERIFIED_PHONE", "VERIFIED_EMAIL_OR_PHONE", "VERIFIED_EMAIL_AND_PHONE",
] as const;
export type AccountPolicy = (typeof accountPolicies)[number];

export const methodPolicies = [
  "ANY_SUPPORTED_METHOD", "EMAIL_AUTHENTICATION", "PHONE_AUTHENTICATION", "EMAIL_OR_PHONE_AUTHENTICATION", "BOTH_EMAIL_AND_PHONE_AUTHENTICATION",
] as const;
export type MethodPolicy = (typeof methodPolicies)[number];

/** AUTH-73: how ID tokens are signed. RS256 first: OpenID Connect's default, which every library checks. */
export const idTokenAlgs = ["RS256", "ES256"] as const;
export type IdTokenAlg = (typeof idTokenAlgs)[number];

export const idTokenAlgTexts: Record<IdTokenAlg, [TextKey, TextKey]> = {
  RS256: ["algRs256", "algRs256Note"],
  ES256: ["algEs256", "algEs256Note"],
};

/** A client listed before the field existed signs with ES256, as it did then. Never guess an unknown value. */
export function algOf(value: string | undefined): IdTokenAlg | null {
  return value === undefined ? "ES256" : idTokenAlgs.find(name => name === value) ?? null;
}

/** AUTH-74: the callback URLs a site client really takes: any path on each of its hosts, and localhost for tests. */
export function siteCallbacks(origins: readonly string[]): string[] {
  // Joined, so the built client names no host (CLI-03).
  return [...origins.map(origin => `${origin.replace(/\/+$/, "")}/…`), ["http:", "", "localhost:<port>/…"].join("/")];
}

/** AUTH-67: what this server can send now (`methods` of the client list). */
export interface ServerMethods { sms: boolean; email: boolean }

/** The saved rules of one client. */
export interface PolicyValues {
  account: AccountPolicy;
  method: MethodPolicy;
  /** Seconds; null is the server's value. */
  maxAge: number | null;
  phone: boolean;
  /** AUTH-73: the ID token algorithm. */
  alg: IdTokenAlg;
}

/** The name and the one plain line of each choice. */
export const accountTexts: Record<AccountPolicy, [TextKey, TextKey]> = {
  ANY_DALAN_ACCOUNT: ["accAny", "accAnyNote"],
  VERIFIED_EMAIL: ["accEmail", "accEmailNote"],
  VERIFIED_PHONE: ["accPhone", "accPhoneNote"],
  VERIFIED_EMAIL_OR_PHONE: ["accEither", "accEitherNote"],
  VERIFIED_EMAIL_AND_PHONE: ["accBoth", "accBothNote"],
};

export const methodTexts: Record<MethodPolicy, [TextKey, TextKey]> = {
  ANY_SUPPORTED_METHOD: ["methAny", "methAnyNote"],
  EMAIL_AUTHENTICATION: ["methEmail", "methEmailNote"],
  PHONE_AUTHENTICATION: ["methPhone", "methPhoneNote"],
  EMAIL_OR_PHONE_AUTHENTICATION: ["methEither", "methEitherNote"],
  BOTH_EMAIL_AND_PHONE_AUTHENTICATION: ["methBoth", "methBothNote"],
};

/** Missing legacy fields have defaults. Never silently downgrade an unfamiliar policy. */
export function accountOf(value: string | undefined): AccountPolicy | null {
  return value === undefined ? "ANY_DALAN_ACCOUNT" : accountPolicies.find(name => name === value) ?? null;
}

export function methodOf(value: string | undefined): MethodPolicy | null {
  return value === undefined ? "ANY_SUPPORTED_METHOD" : methodPolicies.find(name => name === value) ?? null;
}

/** AUTH-67, the same truth table as the server's `MethodPolicies.IsPossible`: why this server cannot do it, or null. */
export function methodProblem(policy: MethodPolicy, server: ServerMethods): TextKey | null {
  switch (policy) {
    case "ANY_SUPPORTED_METHOD": return null;
    case "EMAIL_AUTHENTICATION": return server.email ? null : "methNoEmail";
    case "PHONE_AUTHENTICATION": return server.sms ? null : "methNoSms";
    case "EMAIL_OR_PHONE_AUTHENTICATION": return server.sms || server.email ? null : "methNoCodes";
    case "BOTH_EMAIL_AND_PHONE_AUTHENTICATION":
      return server.sms && server.email ? null : !server.sms && !server.email ? "methNoCodes" : server.sms ? "methNoEmail" : "methNoSms";
  }
}

/**
 * Keep exact seconds for clients whose age is not in whole minutes. The API takes a positive Int32 or null.
 * Returns undefined for a wrong value, so nothing is saved.
 */
export function maxAgeSeconds(text: string, inSeconds = false): number | null | undefined {
  const value = latinDigits(text);
  if (value === "") return null;
  const seconds = Number(value) * (inSeconds ? 1 : 60);
  return /^\d+$/.test(value) && seconds > 0 && seconds <= 2_147_483_647 ? seconds : undefined;
}

export function minutesOf(seconds: number): number {
  return seconds / 60;
}

/** When only one delivery method is enabled, show the actual step without narrowing the stored rule. */
export function forPreview(values: PolicyValues, server: ServerMethods): PolicyValues {
  if (values.method !== "EMAIL_OR_PHONE_AUTHENTICATION" || server.sms === server.email) return values;
  return { ...values, method: server.sms ? "PHONE_AUTHENTICATION" : "EMAIL_AUTHENTICATION" };
}

/** The live summary shows the account and the proof needed for this login. */
export function summaryKeys(values: PolicyValues): [TextKey, TextKey] {
  const who: Record<AccountPolicy, TextKey> = {
    ANY_DALAN_ACCOUNT: "whoAny", VERIFIED_EMAIL: "whoEmail", VERIFIED_PHONE: "whoPhone",
    VERIFIED_EMAIL_OR_PHONE: "whoEither", VERIFIED_EMAIL_AND_PHONE: "whoBoth",
  };
  const how: Record<MethodPolicy, TextKey> = {
    ANY_SUPPORTED_METHOD: "howAny", EMAIL_AUTHENTICATION: "howEmail", PHONE_AUTHENTICATION: "howPhone",
    EMAIL_OR_PHONE_AUTHENTICATION: "howEither", BOTH_EMAIL_AND_PHONE_AUTHENTICATION: "howBoth",
  };
  return [who[values.account], how[values.method]];
}

/** AUTH-60: the steps a person may be asked for, only the missing ones; consent is always last. */
export function previewSteps(values: PolicyValues): TextKey[] {
  const steps: TextKey[] = [];
  const account: Record<AccountPolicy, TextKey[]> = {
    ANY_DALAN_ACCOUNT: [], VERIFIED_EMAIL: ["stepVerifyEmail"], VERIFIED_PHONE: ["stepVerifyPhone"],
    VERIFIED_EMAIL_OR_PHONE: ["stepVerifyEither"], VERIFIED_EMAIL_AND_PHONE: ["stepVerifyEmail", "stepVerifyPhone"],
  };
  const method: Record<MethodPolicy, TextKey[]> = {
    ANY_SUPPORTED_METHOD: [], EMAIL_AUTHENTICATION: ["stepEmailCode"], PHONE_AUTHENTICATION: ["stepSmsCode"],
    EMAIL_OR_PHONE_AUTHENTICATION: ["stepEitherCode"], BOTH_EMAIL_AND_PHONE_AUTHENTICATION: ["stepEmailCode", "stepSmsCode"],
  };
  steps.push("stepLogin", ...account[values.account], ...method[values.method], "stepConsent");
  return steps;
}

const siteDataScopes = ["profile", "email", "phone"];

/** AUTH-61, AUTH-68, AUTH-70: the claims an ID token may carry with these rules. `issuer` names the policy claim. */
export function previewClaims(values: PolicyValues, issuer: string, scopes: readonly string[] = siteDataScopes): string[] {
  const claims = ["iss", "sub", "aud", "exp", "iat", "nbf", "nonce", "auth_time", "acr", "amr"];
  if (scopes.includes("profile")) claims.push("name", "preferred_username");
  if (scopes.includes("email")) claims.push("email", "email_verified");
  if (values.phone && scopes.includes("phone")) claims.push("phone_number", "phone_number_verified");
  claims.push(`${issuer.replace(/\/+$/, "")}/policy`);
  return claims;
}

/** AUTH-43, AUTH-61: the personal data the app may get, each only with its scope and the person's Allow. */
export function previewData(values: PolicyValues, scopes: readonly string[] = siteDataScopes): TextKey[] {
  const data: TextKey[] = ["dataId"];
  if (scopes.includes("profile")) data.push("dataName");
  if (scopes.includes("email")) data.push("dataEmail");
  data.push(values.phone && scopes.includes("phone") ? "dataPhone" : "dataNoPhone", "dataPolicy");
  return data;
}

/**
 * CLI-193: with the `email` scope, a requirement that does not need a verified email gets "Verified email" recommended: the
 * choice the button picks (the phone the owner asked for stays), or null when there is nothing to recommend.
 */
export function emailRecommendation(account: AccountPolicy, scopes: readonly string[]): AccountPolicy | null {
  if (!scopes.includes("email") || account === "VERIFIED_EMAIL" || account === "VERIFIED_EMAIL_AND_PHONE") return null;
  return account === "VERIFIED_PHONE" ? "VERIFIED_EMAIL_AND_PHONE" : "VERIFIED_EMAIL";
}

/** AUTH-70, CLI-193: a sample of the policy claim of a login that meets these rules, as the decoded ID token shows it. */
export function policyClaimSample(values: PolicyValues, issuer: string): string {
  let email = values.account === "VERIFIED_EMAIL" || values.account === "VERIFIED_EMAIL_AND_PHONE"
    || values.method === "EMAIL_AUTHENTICATION" || values.method === "BOTH_EMAIL_AND_PHONE_AUTHENTICATION";
  const phone = values.account === "VERIFIED_PHONE" || values.account === "VERIFIED_EMAIL_AND_PHONE"
    || values.method === "PHONE_AUTHENTICATION" || values.method === "BOTH_EMAIL_AND_PHONE_AUTHENTICATION";
  if (!phone && (values.account === "VERIFIED_EMAIL_OR_PHONE" || values.method === "EMAIL_OR_PHONE_AUTHENTICATION")) email = true;
  return JSON.stringify({
    [`${issuer.replace(/\/+$/, "")}/policy`]: {
      account_requirement: values.account, account_satisfied: true, authentication_requirement: values.method,
      authentication_satisfied: true, email_verified: email, phone_verified: phone,
    },
  }, null, 2);
}

/** Whether the form differs from the saved rules (the Save button is primary only then, CLI-77). */
export function changed(saved: PolicyValues, now: PolicyValues): boolean {
  return saved.account !== now.account || saved.method !== now.method || saved.maxAge !== now.maxAge || saved.phone !== now.phone
    || saved.alg !== now.alg;
}
