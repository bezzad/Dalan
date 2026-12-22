using System.Net;

namespace Dalan.Sites.Proxy;

/// <summary>Dalan's own short pages for a site that cannot answer. Persian first, then English; no file from another host.</summary>
internal static class SitePages
{
    private static readonly Dictionary<string, (string Fa, string En)> Texts = new()
    {
        ["site_offline"] = ("کامپیوتر میزبان این سایت در حال حاضر خاموش است یا به دالان متصل نیست. کمی بعد دوباره تلاش کنید.",
            "The computer of this site is off or not connected to Dalan. Try again a little later."),
        ["site_not_found"] = ("سایتی با این نام در دالان وجود ندارد.", "There is no site with this name on Dalan."),
        ["site_timeout"] = ("این سایت به‌موقع پاسخ نداد. دوباره تلاش کنید.", "This site did not answer in time. Try again."),
        ["request_too_large"] = ("حجم این درخواست برای این سایت بیش از حد مجاز است.", "This request is too large for this site."),
        ["too_many_requests"] = ("تعداد درخواست‌ها بیش از حد مجاز است. چند ثانیه صبر کنید و دوباره تلاش کنید.", "Too many requests. Try again in a few seconds."),
        ["demo_ended"] = ("مهلت این دمو به پایان رسیده است.", "This demo has ended."),
        ["demo_not_found"] = ("دمویی با این آدرس در دالان وجود ندارد.", "There is no demo at this address on Dalan."),
        ["bad_answer"] = ("پاسخ این سایت معتبر نبود.", "This site returned an invalid response."),
        ["login_required"] = ("برای دسترسی به این سایت باید با دالان وارد شوید. صفحه را دوباره باز کنید تا وارد شوید.",
            "This site needs you to log in with Dalan. Open the page again to log in."),
        ["login_failed"] = ("ورود کامل نشد یا مهلت آن تمام شد. صفحه‌ی سایت را دوباره باز کنید.",
            "The login did not finish, or it took too long. Open the site's page again."),
        ["login_denied"] = ("اجازه‌ی ورود ندادید. برای مشاهده‌ی این سایت باید وارد شوید.", "You declined access. You need to log in to view this site."),
        ["logged_out"] = ("از این سایت خارج شدید.", "You logged out of this site."),
        ["passkey_required"] = ("این سایت فقط برای صاحب آن است. صفحه را باز کنید و با کلید عبور وارد شوید.",
            "This site is only for its owner. Open the page and log in with your passkey."),
        ["fresh_passkey_required"] = ("این بخش حساس است. صفحه را باز کنید و دوباره با کلید عبور تأیید کنید.",
            "This part is sensitive. Open the page and confirm with your passkey again."),
        ["passkey_proof_required"] = ("سایت را روی دستگاهی که کلید عبورتان در آن ذخیره شده باز کنید. سپس در تنظیمات، «افزودن دستگاه» را انتخاب کنید.",
            "You already have a passkey. Open this site on a device that has it, then Settings > Add a device."),
        ["cross_origin"] = ("این درخواست از سایت دیگری آمده است و پذیرفته نمی‌شود.", "This request came from another site and is refused."),
    };

    /// <summary>CLI-40: the same approved image as the client, embedded for an unknown host.</summary>
    private static readonly Lazy<string> Tunnel = new(() =>
    {
        using var stream = typeof(SitePages).Assembly.GetManifestResourceStream("Dalan.Sites.Ui.dalan-tunnel.webp")
            ?? throw new InvalidOperationException("Missing tunnel artwork.");
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return "data:image/webp;base64," + Convert.ToBase64String(bytes.ToArray());
    });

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
            var digits = persian ? "۴۰۴" : "404";
            return $$"""
                <!doctype html>
                <html lang="{{(persian ? "fa" : "en")}}" dir="{{(persian ? "rtl" : "ltr")}}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
                <title>Dalan</title>
                <style>{{UiStyles.Tokens}}{{style}}{{UiStyles.NotFound}}body.not-found-page{padding:0;display:block}body.not-found-page main{min-block-size:100vh;min-block-size:100svh}</style>
                </head><body class="not-found-page"><main class="not-found"><div class="tunnel-art"><img class="tunnel" src="{{Tunnel.Value}}" alt="{{digits}}" width="773" height="960"></div><h1>{{(persian ? TitleFa : TitleEn)}}</h1><p>{{WebUtility.HtmlEncode(persian ? fa : en)}}</p></main></body></html>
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
