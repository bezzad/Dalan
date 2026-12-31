using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Text;
using Dalan.Testing;

namespace Dalan.Relay.Tests;

/// <summary>SEC-17: what the server takes as an icon, and what comes out. The good files are drawn by the real program.</summary>
public class ButtonIconFileTests(PostgresServer postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>An SVG around these elements. The word "secretmark" is in it, to look for in the log.</summary>
    private static string Svg(string inside, string attributes = "") =>
        $"""<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 24 24" id="secretmark" {attributes}>{inside}</svg>""";

    private const string Half = """<path fill="#0b7a61" d="M12 0h12v24H12z"/>""";

    private static bool IsGreen((byte R, byte G, byte B, byte A) p) =>
        Math.Abs(p.R - 0x0b) <= 3 && Math.Abs(p.G - 0x7a) <= 3 && Math.Abs(p.B - 0x61) <= 3 && p.A > 250;

    /// <summary>Each file gets the same refusal, and nothing of it stays: no row, no version, no audit line, no word in the log.</summary>
    private async Task RefusedAsync(string code, params (string Part, byte[] File)[] files)
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake());

        foreach (var (part, file) in files)
        {
            var message = await world.RefusedAsync(HttpStatusCode.BadRequest, code, world.PutAsync("bad", file), part);
            if (code == "unsafe_icon") Assert.True(message.Contains(part, StringComparison.OrdinalIgnoreCase), $"'{part}' is not in: {message}");
        }

        Assert.Equal(0, world.Converter!.Calls);
        Assert.Equal((0, 0), (await world.VersionAsync(), (int)await world.RowsAsync()));
        Assert.Empty(await world.AuditAsync());
        Assert.DoesNotContain(world.App.Logs.Lines, line => line.Text.Contains("secretmark", StringComparison.Ordinal));
    }

    private static (string, byte[]) File(string part, string svg) => (part, Encoding.UTF8.GetBytes(svg));

    [Fact]
    [Trait("Rule", "SEC-17")]
    public Task SEC17_active_content_is_refused_by_name() => RefusedAsync("unsafe_icon",
        File("script", Svg("<script>alert(1)</script>")),
        File("script", Svg("<g><SCRIPT/></g>")),
        File("onload", Svg(Half, "onload=\"alert(1)\"")),
        File("OnClick", Svg("""<path OnClick="alert(1)" d="M0 0h1v1z"/>""")),
        File("onclick", Svg("""<path xlink:onclick="alert(1)" d="M0 0h1v1z"/>""")),
        File("foreignObject", Svg("""<foreignObject><body xmlns="http://www.w3.org/1999/xhtml">x</body></foreignObject>""")),
        File("iframe", Svg("""<iframe src="https://dalanet.ir"/>""")),
        File("a", Svg($"""<a href="javascript:alert(1)">{Half}</a>""")),
        File("animate", Svg("""<path d="M0 0h1v1z"><animate attributeName="x" to="1"/></path>""")),
        File("set", Svg("""<path d="M0 0h1v1z"><set attributeName="href" to="javascript:alert(1)"/></path>""")),
        File("text", Svg("<text>Hello</text>")),
        File("filter", Svg("""<filter id="f"><feGaussianBlur stdDeviation="9"/></filter>""")),
        File("filter", Svg("""<path style="filter:blur(9px)" d="M0 0h1v1z"/>""")),
        File("filter", Svg("""<path style="filter:none;filter:blur(9px)" d="M0 0h1v1z"/>""")),
        File("filter", Svg("""<path style="filter:none blur(9px)" d="M0 0h1v1z"/>""")),
        File("filter", Svg("""<path filter="url(#f)" d="M0 0h1v1z"/>""")),
        File("marker", Svg("""<style>path{marker-end:url(#m)}</style>""")),
        File("pattern", Svg("""<pattern id="p"/>""")),
        File("marker", Svg("""<marker id="m"/>""")));

    [Fact]
    [Trait("Rule", "SEC-17")]
    public Task SEC17_outside_addresses_are_refused() => RefusedAsync("unsafe_icon",
        File("image", Svg("""<image href="http://127.0.0.1/x"/>""")),
        File("image", Svg("""<image xlink:href="data:image/png;base64,AAAA"/>""")),
        File("feImage", Svg("""<feImage href="file:///etc/passwd"/>""")),
        File("href", Svg("""<use href="file:///etc/passwd#a"/>""")),
        File("href", Svg("""<use xlink:href="//host/x#a"/>""")),
        File("href", Svg("""<linearGradient id="g" href="data:image/svg+xml,x"/>""")),
        File("href", Svg("""<g href="http://127.0.0.1/x"/>""")),
        File("url", Svg("""<path fill="url(http://127.0.0.1/x)" d="M0 0h1v1z"/>""")),
        File("url", Svg("""<path style="fill: URL( 'file:///etc/passwd' )" d="M0 0h1v1z"/>""")),
        File("url", Svg("""<path data-x="url(//host/x)" d="M0 0h1v1z"/>""")),
        File("url", Svg("""<style>path{fill:url("http://127.0.0.1/x#a")}</style>""")),
        File("url", Svg("""<style>path{fill:u<!-- x -->rl(//host/x)}</style>""")),
        File("url", Svg("""<path id="url(//host/x)" d="M0 0h1v1z"/>""")),
        File("@", Svg("""<path style="fill:@x" d="M0 0h1v1z"/>""")),
        File("@", Svg("""<style>@import "http://127.0.0.1/x.css";</style>""")),
        File("@", Svg("""<style><![CDATA[@import url(#a);]]></style>""")),
        File("\\", Svg("""<style>path{fill:\75 rl(http://127.0.0.1/x)}</style>""")),
        File("\\", Svg("""<path fill="\75 rl(http://127.0.0.1/x)" d="M0 0h1v1z"/>""")));

    [Fact]
    [Trait("Rule", "SEC-17")]
    public async Task SEC17_entities_are_refused_fast()
    {
        var laughs = new StringBuilder("<!DOCTYPE svg [<!ENTITY l0 \"lol\">");
        for (var i = 1; i <= 30; i++) laughs.Append(System.Globalization.CultureInfo.InvariantCulture, $"<!ENTITY l{i} \"&l{i - 1};&l{i - 1};\">");
        laughs.Append("]>");
        var clock = Stopwatch.StartNew();

        await RefusedAsync("bad_icon",
            File("billion laughs", laughs + Svg("<style>&l30;</style>")),
            File("file entity", "<!DOCTYPE svg [<!ENTITY x SYSTEM \"file:///etc/passwd\">]>" + Svg("<style>&x;</style>")),
            File("entity in an attribute", "<!DOCTYPE svg [<!ENTITY x \"#0b7a61\">]>" + Svg("""<path fill="&x;" d="M0 0h1v1z"/>""")),
            File("parameter entity", "<!DOCTYPE svg [<!ENTITY % x SYSTEM \"http://127.0.0.1/x.dtd\">%x;]>" + Svg("<style>&y;</style>")));

        // With the start of the server; a file that is really read as entities needs hours.
        Assert.True(clock.Elapsed < TimeSpan.FromMinutes(1), $"{clock.Elapsed}");
    }

    [Fact]
    [Trait("Rule", "SEC-17")]
    public Task SEC17_wrong_content_is_refused_whatever_its_name() => RefusedAsync("bad_icon",
        File("empty", ""),
        File("spaces", "   \n"),
        File("html", "<!DOCTYPE html><html><body>x</body></html>"),
        File("html, not XML", "<!DOCTYPE html><html><br></html>"),
        File("text", "just a text"),
        ("jpeg", [0xFF, 0xD8, 0xFF, 0xE0, 9, 9]),
        ("svgz", Gzip(Svg(Half))),
        File("no namespace", "<svg viewBox=\"0 0 24 24\"><path d=\"M0 0h1v1z\"/></svg>"),
        File("two roots", Svg(Half) + Svg(Half)),
        File("not closed", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><g>"),
        File("no size", "<svg xmlns=\"http://www.w3.org/2000/svg\"><path d=\"M0 0h1v1z\"/></svg>"),
        File("size 0", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 0 24\"/>"),
        File("size that is no number", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 NaN 24\"/>"),
        File("33 levels", Nested(33)),
        ("cut png", TestPng.Solid(16, 16, (1, 2, 3, 255))[..^20]),
        ("only the start of a png", TestPng.Solid(16, 16, (1, 2, 3, 255))[..8]),
        ("20000 pixels wide", TestPng.Of(20000, 1, 8, 0, new byte[20001])),
        ("no pixels", TestPng.Of(0, 16, 8, 0, new byte[16])),
        ("fewer rows than the header says", TestPng.Of(16, 16, 8, 0, new byte[17 * 8])));

    private static string Nested(int levels) => Svg(string.Concat(Enumerable.Repeat("<g>", levels - 2)) + Half + string.Concat(Enumerable.Repeat("</g>", levels - 2)));

    private static byte[] Gzip(string text)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Fastest)) gzip.Write(Encoding.UTF8.GetBytes(text));
        return packed.ToArray();
    }

    [Fact]
    [Trait("Rule", "SEC-17")]
    public async Task SEC17_files_of_common_tools_are_drawn_like_the_original()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Real());
        var files = new List<(string Name, byte[] File)>
        {
            ("plain", Encoding.UTF8.GetBytes(Svg(Half))),
            ("classes", Encoding.UTF8.GetBytes(Svg("""<style>.a > path{fill:#0b7a61}</style><g class="a"><path d="M12 0h12v24H12z"/></g>"""))),
            ("cdata", Encoding.UTF8.GetBytes(Svg("""<style><![CDATA[.a{fill:#0b7a61}]]></style><path class="a" d="M12 0h12v24H12z"/>"""))),
            ("sizes", Encoding.UTF8.GetBytes($"""<svg xmlns="http://www.w3.org/2000/svg" width="24px" height="24">{Half}</svg>""")),
            ("css-size", Encoding.UTF8.GetBytes(Svg(Half, "style=\"width:24px;height:24px\""))),
            ("css-size-rule", Encoding.UTF8.GetBytes(Svg("<style>svg{width:24px !important;height:1em}</style>" + Half, "style=\"height:24px !important\""))),
            ("no-effects", Encoding.UTF8.GetBytes(Svg("""<style>path{filter: none}</style><path filter="none" marker-end="none" style="fill:#0b7a61;marker:none;filter:none !important" d="M12 0h12v24H12z"/>"""))),
            ("names", Encoding.UTF8.GetBytes(Svg($"""<g id="icon@2x" class="a@b" data-name="Layer @2x /* 1 */ \">{Half}</g>"""))),
            ("bom", [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Svg(Half))]),
            ("utf16", [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(Svg(Half))]),
            ("levels", Encoding.UTF8.GetBytes(Nested(32))),
            ("base", Encoding.UTF8.GetBytes("<?xml-stylesheet href=\"http://127.0.0.1/x.css\"?>"
                + Svg(Half + """<xi:include xmlns:xi="http://www.w3.org/2001/XInclude" href="file:///etc/passwd" parse="text"/>""", "xml:base=\"http://127.0.0.1/\""))),
        };
        foreach (var path in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Icons"), "*.svg"))
            files.Add((Path.GetFileNameWithoutExtension(path), await System.IO.File.ReadAllBytesAsync(path, Cancel)));
        Assert.True(files.Count >= 13, "the files of Icons/ are missing");

        foreach (var (name, file) in files)
        {
            var picture = await world.PixelsAsync(await world.IsAsync(HttpStatusCode.Created, world.PutAsync(name, file), name));
            Assert.True(IsGreen(picture.At(96, 64)) && IsGreen(picture.At(125, 2)), $"{name}: the right side is {picture.At(96, 64)}, its corner {picture.At(125, 2)}");
            Assert.True(picture.At(32, 64).A == 0 && picture.At(2, 125).A == 0, $"{name}: the left side is {picture.At(32, 64)}");
        }
    }

    [Fact]
    [Trait("Rule", "SEC-17")]
    public async Task SEC17_a_shape_that_is_not_square_sits_in_the_middle()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Real());

        var wide = await world.PixelsAsync(await world.AddedAsync("wide",
            """<svg xmlns="http://www.w3.org/2000/svg" viewBox="-10 -10 48 24"><path fill="#0b7a61" d="M-10-10h48v24h-48z"/></svg>"""));
        var tall = await world.PixelsAsync(await world.AddedAsync("tall",
            """<svg xmlns="http://www.w3.org/2000/svg" width="10" height="20"><path fill="#0b7a61" d="M0 0h10v20H0z"/></svg>"""));

        Assert.True(IsGreen(wide.At(2, 64)) && IsGreen(wide.At(125, 64)) && wide.At(64, 16).A == 0 && wide.At(64, 112).A == 0);
        Assert.True(IsGreen(tall.At(64, 2)) && IsGreen(tall.At(64, 125)) && tall.At(16, 64).A == 0 && tall.At(112, 64).A == 0);
    }

    [Fact]
    [Trait("Rule", "SEC-17")]
    public async Task SEC17_every_kind_of_png_is_drawn()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Real());
        byte[] control = [0, 0, 0, 0, 0, 0, 0, 8, 0, 0, 0, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 10, 0, 0];
        static byte[] Rows(int rows, params byte[] row) => [.. Enumerable.Repeat((byte[])[0, .. row], rows).SelectMany(r => r)];

        foreach (var (name, file, red) in (List<(string, byte[], int)>)
        [
            ("grey", TestPng.Of(8, 8, 8, 0, Rows(8, 100, 100, 100, 100, 100, 100, 100, 100)), 100),
            ("palette", TestPng.Of(8, 8, 8, 3, Rows(8, new byte[8]), ("PLTE", [200, 10, 20])), 200),
            ("bits16", TestPng.Of(1, 8, 16, 6, Rows(8, 200, 0, 10, 0, 20, 0, 255, 255)), 200),
            ("alpha", TestPng.Solid(8, 8, (200, 10, 20, 255)), 200),
            ("dot", TestPng.Solid(1, 1, (200, 10, 20, 255)), 200),
            ("animated", TestPng.Solid(8, 8, (200, 10, 20, 255), ("acTL", [0, 0, 0, 1, 0, 0, 0, 0]), ("fcTL", control)), 200),
        ])
        {
            var picture = await world.PixelsAsync(await world.IsAsync(HttpStatusCode.Created, world.PutAsync(name, file), name));
            var middle = picture.At(64, 64);
            Assert.True(Math.Abs(middle.R - red) <= 3 && middle.A > 200, $"{name}: {middle}");
        }

        var wide = await world.PixelsAsync(await world.IsAsync(HttpStatusCode.Created, world.PutAsync("wide", TestPng.Solid(64, 32, (200, 10, 20, 255)))));
        Assert.True(wide.At(64, 64).A > 250 && wide.At(64, 10).A == 0 && wide.At(64, 118).A == 0);
    }

    [Fact]
    [Trait("Rule", "SEC-17")]
    public async Task SEC17_only_the_drawn_png_comes_out()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Real());
        byte[] file = [.. TestPng.Solid(16, 16, (1, 2, 3, 255), ("tEXt", "Comment\0secretmark"u8.ToArray())), .. "<html><script>alert(1)</script></html>"u8];

        var made = await world.IsAsync(HttpStatusCode.Created, world.PutAsync("logo", file));
        var response = await world.PictureAsync(made.GetProperty("url").GetString());

        Assert.Equal("image/png", response.Content.Headers.ContentType?.ToString());
        Assert.Equal("nosniff", response.Headers.NonValidated["X-Content-Type-Options"].ToString());
        Assert.Contains("sandbox", response.Headers.NonValidated["Content-Security-Policy"].ToString(), StringComparison.Ordinal);
        var bytes = await response.Content.ReadAsByteArrayAsync(Cancel);
        Assert.Equal(-1, bytes.AsSpan().IndexOf("secretmark"u8));
        Assert.Equal(-1, bytes.AsSpan().IndexOf("<html>"u8));
    }

    [Fact]
    [Trait("Rule", "SEC-17")]
    public async Task SEC17_what_is_dropped_never_reaches_the_converter()
    {
        var got = "";
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Fake(async (file, socket, cancel) =>
        {
            got = Encoding.UTF8.GetString(file);
            await socket.WriteAsync(TestPng.Solid(128, 128, (0, 0, 0, 255)), cancel);
        }));

        await world.AddedAsync("a", "<?xml-stylesheet href=\"http://host.example/x.css\"?><!-- host.example -->" + Svg(
            "<title>host.example</title><desc>x</desc><metadata><x/></metadata>host.example" + Half
            + """<xi:include xmlns:xi="http://www.w3.org/2001/XInclude" href="http://host.example/x"/>""",
            "xml:base=\"http://host.example/\" xmlns:k=\"urn:k\" k:file=\"/home/host.example\" data-name=\"host.example\""));

        Assert.Contains("M12 0h12v24H12z", got, StringComparison.Ordinal);
        Assert.DoesNotContain("host.example", got, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Rule", "SEC-17")]
    [Trait("Rule", "SEC-19")]
    public async Task SEC17_a_heavy_file_never_stops_the_next_one()
    {
        await using var world = await IconWorld.StartAsync(postgres, IconConverterServer.Real());
        var copies = new StringBuilder($"""<g id="a0">{Half}</g>""");
        for (var i = 1; i <= 30; i++) copies.Append(System.Globalization.CultureInfo.InvariantCulture, $"""<g id="a{i}"><use href="#a{i - 1}"/><use href="#a{i - 1}"/></g>""");

        foreach (var (name, svg) in (List<(string, string)>)
        [
            ("copies", Svg($"""<defs>{copies}</defs><use href="#a30"/>""")),
            ("itself", Svg("""<g id="a"><use href="#a"/></g>""")),
            ("path", Svg($"""<path d="M0 0{string.Concat(Enumerable.Repeat("L9 9 1 2", 6000))}"/>""")),
            ("view", """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1e30 1e30"><path d="M0 0h1e30v1e30z"/></svg>"""),
            ("numbers", Svg("""<path d="M NaN 1e999 L 1e999 5" stroke-width="1e999" transform="scale(1e999)"/><rect width="NaN" height="1e999"/>""")),
        ])
        {
            var response = await world.PutAsync(name, svg);
            Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.BadRequest, $"{name}: {(int)response.StatusCode}");
            await world.IsAsync(HttpStatusCode.Created, world.PutAsync($"after-{name}"), name);
        }
    }
}
