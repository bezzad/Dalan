using Dalan.Sites.Passkeys;
using Dalan.Sites.Proxy;

// Render the production HTML with synthetic values. The previous renderer always starts bilingual gates in Persian.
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
#if CANONICAL_UI
        , acceptLanguage: lang
#endif
    );
}
