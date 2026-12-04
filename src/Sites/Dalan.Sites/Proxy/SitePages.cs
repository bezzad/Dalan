using System.Net;

namespace Dalan.Sites.Proxy;

/// <summary>Dalan's own short pages for a site that cannot answer. Persian first, then English; no file from another host.</summary>
internal static class SitePages
{
    private static readonly Dictionary<string, (string Fa, string En)> Texts = new()
    {
        ["site_offline"] = ("کامپیوتر این سایت در حال حاضر خاموش است یا به دالان متصل نیست. کمی بعد دوباره تلاش کنید.",
            "The computer of this site is off or not connected to Dalan. Try again a little later."),
        ["site_not_found"] = ("سایتی با این نام در دالان وجود ندارد.", "There is no site with this name on Dalan."),
        ["site_timeout"] = ("این سایت به‌موقع پاسخ نداد. دوباره تلاش کنید.", "This site did not answer in time. Try again."),
        ["request_too_large"] = ("حجم این درخواست برای این سایت بیش از حد مجاز است.", "This request is too large for this site."),
        ["too_many_requests"] = ("تعداد درخواست‌های شما زیاد است. چند ثانیه صبر کنید.", "Too many requests from you. Wait a few seconds."),
        ["demo_ended"] = ("مهلت این دمو به پایان رسیده است.", "This demo has ended."),
        ["demo_not_found"] = ("دمویی با این آدرس در دالان وجود ندارد.", "There is no demo at this address on Dalan."),
        ["bad_answer"] = ("پاسخ این سایت معتبر نبود.", "This site sent an answer that is not valid."),
        ["login_required"] = ("این سایت ورود با دالان را لازم دارد. صفحه را دوباره باز کنید تا وارد شوید.",
            "This site needs you to log in with Dalan. Open the page again to log in."),
        ["login_failed"] = ("ورود کامل نشد یا مهلت آن تمام شد. صفحه‌ی سایت را دوباره باز کنید.",
            "The login did not finish, or it took too long. Open the site's page again."),
        ["login_denied"] = ("شما اجازه ندادید؛ بدون ورود نمی‌توانید این سایت را ببینید.", "You did not allow it. This site needs a login."),
        ["logged_out"] = ("از این سایت خارج شدید.", "You logged out of this site."),
        ["passkey_required"] = ("این سایت فقط برای صاحب آن است. صفحه را باز کنید و با کلید عبور وارد شوید.",
            "This site is only for its owner. Open the page and log in with your passkey."),
        ["fresh_passkey_required"] = ("این بخش حساس است. صفحه را باز کنید و دوباره با کلید عبور تأیید کنید.",
            "This part is sensitive. Open the page and confirm with your passkey again."),
        ["cross_origin"] = ("این درخواست از سایت دیگری آمده است و پذیرفته نمی‌شود.", "This request came from another site and is refused."),
    };

    /// <summary>CLI-40: the tunnel of Dalan arches (like the not-found page of the site), for the pages of an address that does not exist.</summary>
    private const string Tunnel = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 240 220" class="tunnel" aria-hidden="true"><defs><radialGradient id="tl" cx="50%" cy="60%" r="70%"><stop offset="0" stop-color="#e9fff6"/><stop offset=".55" stop-color="#7fe0bb"/><stop offset="1" stop-color="#0b7a61"/></radialGradient><radialGradient id="tg"><stop offset="0" stop-color="#5fd3a8" stop-opacity=".4"/><stop offset="1" stop-color="#5fd3a8" stop-opacity="0"/></radialGradient></defs><ellipse cx="120" cy="118.8" rx="75" ry="65" fill="url(#tg)"/><path d="M40 200L103.8 139.2M200 200L136.2 139.2" stroke="currentColor" stroke-width="1.2" opacity=".2"/><path d="M40.0 200.0V110.0a80.0 80.0 0 0 1 160.0 0V200.0" fill="none" stroke="currentColor" stroke-width="11.0" stroke-linecap="round" opacity="1.00"/><path d="M50.4 189.6V111.3a69.6 69.6 0 0 1 139.2 0V189.6" fill="none" stroke="currentColor" stroke-width="9.6" stroke-linecap="round" opacity="0.86"/><path d="M60.8 179.2V112.6a59.2 59.2 0 0 1 118.4 0V179.2" fill="none" stroke="currentColor" stroke-width="8.1" stroke-linecap="round" opacity="0.72"/><path d="M71.2 168.8V113.9a48.8 48.8 0 0 1 97.6 0V168.8" fill="none" stroke="currentColor" stroke-width="6.7" stroke-linecap="round" opacity="0.58"/><path d="M81.6 158.4V115.2a38.4 38.4 0 0 1 76.8 0V158.4" fill="none" stroke="currentColor" stroke-width="5.3" stroke-linecap="round" opacity="0.44"/><path d="M92.0 148.0V116.5a28.0 28.0 0 0 1 56.0 0V148.0" fill="none" stroke="currentColor" stroke-width="3.8" stroke-linecap="round" opacity="0.30"/><path d="M103.8 139.2V114.6a16.2 16.2 0 0 1 32.4 0V139.2z" fill="url(#tl)"/><text x="120" y="130.6" text-anchor="middle" font-family="Vazirmatn,Tahoma,sans-serif" font-weight="800" font-size="13.0" fill="#06352a">۴۰۴</text></svg>""";

    /// <summary>SITE-58: pages of a site that may answer next time get a "Try again" button (an installed app has no reload).</summary>
    private static readonly string[] Retry = ["site_offline", "site_timeout", "bad_answer", "too_many_requests"];

    private static readonly string[] WithTunnel = ["site_not_found", "demo_not_found"];

    /// <summary>The same title as the not-found page of the client (CLI-40).</summary>
    private const string TitleFa = "این دالان بسته است";
    private const string TitleEn = "This passage is closed";

    /// <summary>SITE-57: Persian when the first language the browser asks for is Persian, else English.</summary>
    internal static bool PersianFirst(string? acceptLanguage) =>
        (acceptLanguage ?? "").Split(',')[0].Trim().StartsWith("fa", StringComparison.OrdinalIgnoreCase);

    internal static bool EnglishFirst(string? acceptLanguage) =>
        (acceptLanguage ?? "").Split(',')[0].Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);

    public static string Render(string code, string? acceptLanguage = null)
    {
        var (fa, en) = Texts[code];
        var english = EnglishFirst(acceptLanguage);
        var retryText = english ? """Try again · <bdi lang="fa" dir="rtl">دوباره تلاش کنید</bdi>"""
            : """دوباره تلاش کنید · <bdi lang="en" dir="ltr">Try again</bdi>""";
        var retry = Retry.Contains(code)
            ? $$"""<p><button type="button" onclick="location.reload()"><span>{{retryText}}</span></button></p>"""
            : "";
        const string style = "*{box-sizing:border-box}body{font-family:system-ui,sans-serif;background:var(--bg);color:var(--text);display:grid;place-items:center;min-height:100vh;margin:0;padding:var(--space-m);text-align:center}p{max-width:32rem;line-height:1.8;color:var(--muted)}small{color:var(--muted)}button{font:inherit;color:var(--text)}";
        if (WithTunnel.Contains(code))
        {
            // SITE-57: the look of the not-found page of the client: the tunnel, a title and one sentence, in one language.
            var persian = PersianFirst(acceptLanguage);
            var picture = Tunnel.Replace("۴۰۴", persian ? "۴۰۴" : "404", StringComparison.Ordinal);
            return $$"""
                <!doctype html>
                <html lang="{{(persian ? "fa" : "en")}}" dir="{{(persian ? "rtl" : "ltr")}}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
                <title>Dalan</title>
                <style>{{UiStyles.Tokens}}{{style}}.tunnel{width:min(320px,80vw);height:auto;color:var(--text)}h1{font-size:1.6rem;margin:var(--space-m) 0 .25rem}</style>
                </head><body><main>{{picture}}<h1>{{(persian ? TitleFa : TitleEn)}}</h1><p>{{WebUtility.HtmlEncode(persian ? fa : en)}}</p></main></body></html>
                """;
        }
        return $$"""
            <!doctype html>
            <html lang="{{(english ? "en" : "fa")}}" dir="{{(english ? "ltr" : "rtl")}}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>Dalan</title>
            <style>{{UiStyles.Tokens}}{{(retry.Length > 0 ? UiStyles.Controls : "")}}{{style}}</style>
            </head><body><main><p>{{WebUtility.HtmlEncode(english ? en : fa)}}</p><p lang="{{(english ? "fa" : "en")}}" dir="{{(english ? "rtl" : "ltr")}}">{{WebUtility.HtmlEncode(english ? fa : en)}}</p>{{retry}}<small dir="ltr">{{code}} · Dalan</small></main></body></html>
            """;
    }
}
