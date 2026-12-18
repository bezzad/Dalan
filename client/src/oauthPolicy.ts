// CLI-190: the rules of a Login with Dalan client in plain words: the five account requirements (AUTH-57), the five
// authentication rules (AUTH-58), what this server can do (AUTH-67), and a preview of what a login asks and what the app gets
// (AUTH-60, AUTH-61, AUTH-70). Pure logic, so tests run without a browser; the card is in `oauthCard.ts`.
import type { TextKey } from "./i18n.ts";

export const accountPolicies = [
  "ANY_DALAN_ACCOUNT", "VERIFIED_EMAIL", "VERIFIED_PHONE", "VERIFIED_EMAIL_OR_PHONE", "VERIFIED_EMAIL_AND_PHONE",
] as const;
export type AccountPolicy = (typeof accountPolicies)[number];

export const methodPolicies = [
  "ANY_SUPPORTED_METHOD", "EMAIL_AUTHENTICATION", "PHONE_AUTHENTICATION", "EMAIL_OR_PHONE_AUTHENTICATION", "BOTH_EMAIL_AND_PHONE_AUTHENTICATION",
] as const;
export type MethodPolicy = (typeof methodPolicies)[number];

/** AUTH-67: what this server can send now (`methods` of the client list). */
export interface ServerMethods { sms: boolean; email: boolean }

/** The saved rules of one client. */
export interface PolicyValues {
  account: AccountPolicy;
  method: MethodPolicy;
  /** Seconds; null is the server's value. */
  maxAge: number | null;
  phone: boolean;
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

/** A known name, or the safe default: the server only ever sends one of the five. */
export function accountOf(value: string | undefined): AccountPolicy {
  return (accountPolicies as readonly string[]).includes(value ?? "") ? value as AccountPolicy : "ANY_DALAN_ACCOUNT";
}

export function methodOf(value: string | undefined): MethodPolicy {
  return (methodPolicies as readonly string[]).includes(value ?? "") ? value as MethodPolicy : "ANY_SUPPORTED_METHOD";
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
 * The max age field in whole minutes: "" is the server's value (null); anything else must be a whole number above 0.
 * Returns undefined for a wrong value, so nothing is saved.
 */
export function maxAgeSeconds(text: string): number | null | undefined {
  const value = text.trim();
  if (value === "") return null;
  if (!/^\d+$/.test(value) || Number(value) <= 0 || Number(value) > 525_600) return undefined;
  return Number(value) * 60;
}

/** Minutes for the field and the texts; a value under a minute rounds up. */
export function minutesOf(seconds: number): number {
  return Math.max(1, Math.ceil(seconds / 60));
}

/** The one live line: who can log in, then what each login needs. `{minutes}` is filled by the caller. */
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

/** AUTH-61, AUTH-68, AUTH-70: the claims an ID token may carry with these rules. `issuer` names the policy claim. */
export function previewClaims(values: PolicyValues, issuer: string): string[] {
  const claims = ["iss", "sub", "aud", "exp", "iat", "nbf", "nonce", "auth_time", "acr", "amr"];
  claims.push("name", "preferred_username", "email", "email_verified");
  if (values.phone) claims.push("phone_number", "phone_number_verified");
  claims.push(`${issuer.replace(/\/+$/, "")}/policy`);
  return claims;
}

/** AUTH-43, AUTH-61: the personal data the app may get, each only with its scope and the person's Allow. */
export function previewData(values: PolicyValues): TextKey[] {
  return ["dataId", "dataName", "dataEmail", values.phone ? "dataPhone" : "dataNoPhone", "dataPolicy"];
}

/** Whether the form differs from the saved rules (the Save button is primary only then, CLI-77). */
export function changed(saved: PolicyValues, now: PolicyValues): boolean {
  return saved.account !== now.account || saved.method !== now.method || saved.maxAge !== now.maxAge || saved.phone !== now.phone;
}
