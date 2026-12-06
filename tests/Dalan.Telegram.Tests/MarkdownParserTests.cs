using Dalan.Relay.Contracts;

namespace Dalan.Telegram.Tests;

/// <summary>TG-25, TG-29, TG-30 and REL-68: the MarkdownV2, Markdown and HTML parsers on their own, no server.</summary>
public class MarkdownParserTests
{
    private static (string Text, List<TextEntity> Entities) V2(string source)
    {
        Assert.Null(TelegramMarkdown.Parse(source, true, out var text, out var entities));
        return (text, entities);
    }

    private static (string Text, List<TextEntity> Entities) Legacy(string source)
    {
        Assert.Null(TelegramMarkdown.Parse(source, false, out var text, out var entities));
        return (text, entities);
    }

    private static (string Text, List<TextEntity> Entities) Html(string source)
    {
        Assert.Null(TelegramHtml.Parse(source, out var text, out var entities));
        return (text, TelegramTable.Sorted(entities));
    }

    private static List<(string, int, int)> Kinds(List<TextEntity>? entities) =>
        entities?.ConvertAll(e => (e.Type, e.Offset, e.Length)) ?? [];

    [Fact]
    [Trait("Rule", "TG-29")]
    public void TG29_markdownv2_bold_and_link_match_the_html_result()
    {
        var (text, entities) = V2("*Buy* & [see](https://dalanet.ir)");

        Assert.Equal("Buy & see", text);
        Assert.Equal([("bold", 0, 3), ("text_link", 6, 3)], Kinds(entities));
        Assert.Equal("https://dalanet.ir", entities[1].Url);
        Assert.Equal(Kinds(Html("""<b>Buy</b> &amp; <a href="https://dalanet.ir">see</a>""").Entities), Kinds(entities));
    }

    [Fact]
    [Trait("Rule", "TG-29")]
    public void TG29_markdownv2_escapes_and_reserved_characters()
    {
        var (text, entities) = V2(@"Price: 5\.00 \*net\*");

        Assert.Equal("Price: 5.00 *net*", text);
        Assert.Empty(entities);
        Assert.Equal(@"Character '.' is reserved and must be escaped with the preceding '\'", TelegramMarkdown.Parse("Price: 5.00", true, out _, out _));
        Assert.Equal("Can't find end of Bold entity at byte offset 0", TelegramMarkdown.Parse("*bold", true, out _, out _));
        Assert.Equal("Can't find end of Italic entity at byte offset 9", TelegramMarkdown.Parse("سلام _x", true, out _, out _));
    }

    [Fact]
    [Trait("Rule", "TG-29")]
    public void TG29_markdownv2_every_kind_nests_as_in_telegram()
    {
        var (text, entities) = V2("*b _i_* __u__ ~s~ ||sp|| `c` ```python\nx = 1```");

        Assert.Equal("b i u s sp c x = 1", text);
        Assert.Equal(
            [("bold", 0, 3), ("italic", 2, 1), ("underline", 4, 1), ("strikethrough", 6, 1), ("spoiler", 8, 2), ("code", 11, 1), ("pre", 13, 5)],
            Kinds(entities));
        Assert.Equal("python", entities[^1].Language);
    }

    [Fact]
    [Trait("Rule", "TG-29")]
    public void TG29_markdownv2_code_keeps_reserved_characters_and_links_unescape_their_url()
    {
        Assert.Equal("a`b.c|code 0 5", Show(V2(@"`a\`b.c`")));

        var (text, entities) = V2(@"[x](https://a.dev/\(1\)) [Ali](tg://user?id=1)");
        Assert.Equal("x Ali", text);
        Assert.Equal("https://a.dev/(1)", Assert.Single(entities).Url);
    }

    [Fact]
    [Trait("Rule", "TG-29")]
    public void TG29_markdownv2_blockquotes_and_expandable_ones()
    {
        Assert.Equal("one\ntwo\nafter|blockquote 0 7", Show(V2(">one\n>two\nafter")));
        Assert.Equal("one\ntwo\nafter|expandable_blockquote 0 7", Show(V2("**>one\n>two||\nafter")));
        Assert.Equal("say hi|blockquote 0 6,bold 4 2", Show(V2(">say *hi*")));
    }

    [Fact]
    [Trait("Rule", "TG-29")]
    public void TG29_legacy_markdown_follows_the_old_rules()
    {
        Assert.Equal("Hi there x|bold 0 2,italic 3 5,code 9 1", Show(Legacy("*Hi* _there_ `x`")));
        Assert.Equal("5.00 (net) see|text_link 11 3", Show(Legacy("5.00 (net) [see](https://dalanet.ir)")));
        Assert.Equal("a_b|", Show(Legacy(@"a\_b")));

        var (text, entities) = Legacy("```js\nlet a```");
        Assert.Equal("let a", text);
        Assert.Equal(("pre", "js"), (Assert.Single(entities).Type, entities[0].Language));
        Assert.Equal("Can't find end of the entity starting at byte offset 0", TelegramMarkdown.Parse("*a", false, out _, out _));
    }

    [Fact]
    [Trait("Rule", "TG-30")]
    [Trait("Rule", "REL-68")]
    public void TG30_a_table_with_a_persian_column()
    {
        var (text, entities) = V2("| نام | ساعت | مبلغ |\n|---|:---:|---:|\n| علی | 12:30 | 1500 |");

        Assert.Equal("نام | ساعت | مبلغ\nعلی | 12:30 | 1500", text);
        var table = Assert.Single(entities);
        Assert.Equal(("table", 0, text.Length), (table.Type, table.Offset, table.Length));
        Assert.Equal([null, "center", "right"], table.Table!.Align!);
        Assert.Equal(2, table.Table.Rows.Count);
        Assert.Equal(["نام", "ساعت", "مبلغ"], table.Table.Rows[0].Select(c => c.Text));
        Assert.Equal("12:30", table.Table.Rows[1][1].Text);
    }

    [Fact]
    [Trait("Rule", "TG-30")]
    [Trait("Rule", "REL-68")]
    public void TG30_table_cells_have_their_own_entities_and_text_around_stays()
    {
        var (text, entities) = V2("Top\n| *a* | b |\n|---|---|\n| 1\\.5 | [x](https://d.ir) |\n| \\| |\nend");

        Assert.Equal("Top\na | b\n1.5 | x\n| | \nend", text);
        var table = Assert.Single(entities);
        Assert.Equal((4, 18), (table.Offset, table.Length));
        Assert.Null(table.Table!.Align);
        Assert.Equal([("bold", 0, 1)], Kinds(table.Table.Rows[0][0].Entities));
        Assert.Equal("https://d.ir", Assert.Single(table.Table.Rows[1][1].Entities!).Url);
        Assert.Equal(["|", ""], table.Table.Rows[2].Select(c => c.Text));
    }

    [Theory]
    [Trait("Rule", "TG-30")]
    [InlineData("| a | b |\n| 1 | 2 |")]
    [InlineData("| a |\n|---|\n| 1 | 2 |")]
    [InlineData("| a | b |\n|---|\n| 1 | 2 |")]
    public void TG30_a_broken_table_stays_text(string source)
    {
        var (text, entities) = Legacy(source);

        Assert.Equal(source, text);
        Assert.Empty(entities);
    }

    [Fact]
    [Trait("Rule", "TG-30")]
    public void TG30_a_table_inside_a_pre_block_stays_code()
    {
        var (text, entities) = V2("```\n| a |\n|---|\n```");

        Assert.Equal("| a |\n|---|\n", text);
        Assert.Equal("pre", Assert.Single(entities).Type);
    }

    [Fact]
    [Trait("Rule", "TG-30")]
    [Trait("Rule", "REL-68")]
    public void TG30_html_table_with_alignment_and_text_around()
    {
        var (text, entities) = Html("""x<table> <tr><th align="center">a</th><th>b</th></tr><tr><td><b>1</b></td><td>2</td></tr></table>y""");

        Assert.Equal("x\na | b\n1 | 2\ny", text);
        var table = Assert.Single(entities);
        Assert.Equal(("table", 2, 11), (table.Type, table.Offset, table.Length));
        Assert.Equal(["center", null], table.Table!.Align!);
        Assert.Equal([("bold", 0, 1)], Kinds(table.Table.Rows[1][0].Entities));
    }

    [Theory]
    [Trait("Rule", "TG-30")]
    [InlineData("<table>oops</table>")]
    [InlineData("<b><table><tr><td>a</td></tr></table></b>")]
    [InlineData("<table><tr><td><table></table></td></tr></table>")]
    [InlineData("<table><tr><td>a</td></tr>")]
    [InlineData("<table></table>")]
    public void TG30_broken_html_table_is_an_error(string html) =>
        Assert.NotNull(TelegramHtml.Parse(html, out _, out _));

    /// <summary>"text|type offset length,..." for a short comparison.</summary>
    private static string Show((string Text, List<TextEntity> Entities) parsed) =>
        $"{parsed.Text}|{string.Join(',', parsed.Entities.Select(e => $"{e.Type} {e.Offset} {e.Length}"))}";
}
