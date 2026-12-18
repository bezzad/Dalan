namespace Dalan.Identity.Tests;

/// <summary>
/// m316 (spec only): one placeholder per new rule, so DEL-02 knows where its tests go. Each is skipped, never reported as
/// passed. The milestone that builds a rule replaces its placeholder with real tests that fail first (rule 9).
/// </summary>
public sealed class OAuthIdpPendingTests
{
    private const string Pending = "m316: rule written, not built yet (docs/implementation/oauth-progress.md)";

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-56")]
    public static void AUTH56_apps_that_are_not_sites() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-57")]
    public static void AUTH57_account_policy_truth_table() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-58")]
    public static void AUTH58_authentication_method_policy() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-59")]
    public static void AUTH59_prompt_max_age_acr_values() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-60")]
    public static void AUTH60_missing_steps_inside_the_login() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-61")]
    public static void AUTH61_claims_and_policy_claim() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-62")]
    public static void AUTH62_refresh_rotation_and_replay() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-63")]
    public static void AUTH63_revocation_and_account_changes() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-64")]
    public static void AUTH64_logout() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-65")]
    public static void AUTH65_key_rotation_keeps_sub() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-66")]
    public static void AUTH66_hardening() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-67")]
    public static void AUTH67_impossible_policy_settings_are_refused() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-68")]
    public static void AUTH68_auth_time_acr_amr() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-69")]
    public static void AUTH69_cancel_prompt_none_loop_guard() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-70")]
    public static void AUTH70_policy_evidence_claim() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "AUTH-71")]
    public static void AUTH71_limits_enumeration_and_logs() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "CLI-190")]
    public static void CLI190_developer_dashboard() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "CLI-191")]
    public static void CLI191_public_docs_and_examples() { }

    [Fact(Skip = Pending)]
    [Trait("Rule", "CLI-192")]
    public static void CLI192_built_with_dalan() { }
}
