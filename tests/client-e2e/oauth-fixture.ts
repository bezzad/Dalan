// One owned site client. Both revisions of the visual comparison get the same data.
export function loginFixture() {
  return {
    clients: [{
      client_id: "mysite", created_at: "2026-12-01T00:00:00Z",
      account_policy: "ANY_DALAN_ACCOUNT", method_policy: "ANY_SUPPORTED_METHOD",
      max_auth_age: null as number | null, phone_allowed: false,
      return_origins: ["http://mysite.localhost", "https://shop.example"],
    }],
    methods: { sms: true, email: true }, fresh_proof_seconds: 600,
    scopes: ["openid", "profile", "email", "phone", "offline_access"],
  };
}
