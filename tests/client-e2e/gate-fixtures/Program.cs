using Dalan.Sites.Passkeys;
using Dalan.Sites.Proxy;

// Render the production HTML with synthetic values. The baseline may be a renderer from before SITE-75, with both languages on a passkey page.
var output = args.Single();
Directory.CreateDirectory(output);
foreach (var lang in new[] { "en", "fa" })
{
    Write("passkey-login", Passkey(PasskeyPage.Login));
    Write("passkey-register", Passkey(PasskeyPage.Register));
    Write("site-offline", SitePages.Render("site_offline", lang));
    Write("site-missing", SitePages.Render("site_not_found", lang));

    void Write(string name, string html) => File.WriteAllText(Path.Combine(output, $"{name}-{lang}.html"), html);
    string Passkey(string kind) => PasskeyPage.Render(kind, "mysite.example", "ui-fixture", fresh: false, mark: true
#if ONE_LANGUAGE
        , english: lang == "en"
#elif CANONICAL_UI
        , acceptLanguage: lang
#endif
    );
}
