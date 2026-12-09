using System.Text;
using System.Text.RegularExpressions;
using Dalan.Relay.Contracts;

namespace Dalan.Telegram;

/// <summary>
/// TG-25: Telegram's parse_mode "MarkdownV2" and the legacy "Markdown", turned into plain text and entities (REL-53),
/// the way Telegram's own parser reads them. Offsets count UTF-16 code units, as a .NET string does. A GitHub-style table
/// is Dalan's extension (REL-68): it is cut out first and becomes a table entity over its plain lines.
/// </summary>
internal static partial class TelegramMarkdown
{
    private const string ReservedV2 = "_*[]()~`>#+-=|{}.!";

    /// <summary>Null when all is well; otherwise what is wrong, to follow "can't parse entities: ".</summary>
    public static string? Parse(string source, bool v2, out string text, out List<TextEntity> entities)
    {
        var output = new StringBuilder(source.Length);
        var found = new List<TextEntity>();
        text = "";
        entities = found;

        var at = 0;
        foreach (var table in Tables(source, v2))
        {
            if (Inline(source[at..table.Start], ByteOffset(source, at), v2, true, output, found) is { } problem) return problem;

            var rows = new List<List<TableCell>>(table.Rows.Count);
            foreach (var row in table.Rows)
            {
                var cells = new List<TableCell>(row.Count);
                foreach (var (cell, byteAt) in row)
                {
                    var cellOutput = new StringBuilder(cell.Length);
                    var cellEntities = new List<TextEntity>();
                    if (Inline(cell, byteAt, v2, false, cellOutput, cellEntities) is { } cellProblem) return cellProblem;
                    cells.Add(new TableCell(cellOutput.ToString(), TelegramTable.CellEntities(cellEntities)));
                }

                rows.Add(cells);
            }

            TelegramTable.Append(output, found, rows, table.Align);
            at = table.End;
        }

        if (Inline(source[at..], ByteOffset(source, at), v2, true, output, found) is { } last) return last;

        text = output.ToString();
        entities = TelegramTable.Sorted(found);
        return null;
    }

    /// <summary>A table block in the source: <see cref="Start"/> at its first line, <see cref="End"/> after its last character.</summary>
    private sealed record Block(int Start, int End, List<List<(string Text, int ByteOffset)>> Rows, List<string?>? Align);

    [GeneratedRegex(@"^\s*(:?)-+(:?)\s*$")]
    private static partial Regex SeparatorCell();

    /// <summary>
    /// The tables of the source, in order. A table is a header line, a separator line (`---`, `:---`, `---:`, `:---:` cells)
    /// and more lines, all starting and ending with '|'. Lines inside a ``` block are never a table.
    /// </summary>
    private static List<Block> Tables(string source, bool v2)
    {
        var lines = new List<(int Start, int End)>();
        for (var start = 0; start <= source.Length;)
        {
            var newline = source.IndexOf('\n', start);
            var end = newline < 0 ? source.Length : newline;
            lines.Add((start, end > start && source[end - 1] == '\r' ? end - 1 : end));
            if (newline < 0) break;
            start = newline + 1;
        }

        var blocks = new List<Block>();
        var fenced = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var (start, end) = lines[i];
            if (fenced || !IsRow(source, start, end, v2))
            {
                if (Fences(source, start, end) % 2 == 1) fenced = !fenced;
                continue;
            }

            var last = i;
            while (last + 1 < lines.Count && IsRow(source, lines[last + 1].Start, lines[last + 1].End, v2)) last++;

            if (last > i && Table(source, lines, i, last, v2) is { } block) blocks.Add(block);
            i = last;
        }

        return blocks;
    }

    /// <summary>The block of lines first..last as a table, or null when it breaks a rule (it is then read as text).</summary>
    private static Block? Table(string source, List<(int Start, int End)> lines, int first, int last, bool v2)
    {
        var header = Cells(source, lines[first], v2);
        var separator = Cells(source, lines[first + 1], v2);
        if (separator.Count != header.Count) return null;

        var align = new List<string?>(separator.Count);
        foreach (var (cell, _) in separator)
        {
            var match = SeparatorCell().Match(cell);
            if (!match.Success) return null;
            var (left, right) = (match.Groups[1].Length > 0, match.Groups[2].Length > 0);
            align.Add(left && right ? "center" : left ? "left" : right ? "right" : null);
        }

        var rows = new List<List<(string, int)>> { header };
        for (var i = first + 2; i <= last; i++)
        {
            var row = Cells(source, lines[i], v2);
            if (row.Count > header.Count) return null;
            while (row.Count < header.Count) row.Add(("", ByteOffset(source, lines[i].End)));
            rows.Add(row);
        }

        return new Block(lines[first].Start, lines[last].End, rows, align.Any(a => a is not null) ? align : null);
    }

    /// <summary>A line that starts and ends with an unescaped '|' (spaces around are allowed).</summary>
    private static bool IsRow(string source, int start, int end, bool v2)
    {
        var line = source.AsSpan(start, end - start).Trim();
        return line.Length >= 2 && line[0] == '|' && line[^1] == '|' && !(v2 && line[^2] == '\\');
    }

    /// <summary>
    /// The cells of a table line, trimmed, with the byte offset of each. A '|' after '\' is part of a cell; in "Markdown",
    /// which has no such escape, the '\' goes.
    /// </summary>
    private static List<(string Text, int ByteOffset)> Cells(string source, (int Start, int End) line, bool v2)
    {
        var start = line.Start;
        while (char.IsWhiteSpace(source[start])) start++;
        var end = line.End;
        while (char.IsWhiteSpace(source[end - 1])) end--;

        var cells = new List<(string, int)>();
        var cell = new StringBuilder();
        var cellStart = start + 1;
        for (var i = start + 1; i < end - 1; i++)
        {
            var c = source[i];
            if (c == '\\' && i + 1 < end - 1)
            {
                if (source[i + 1] == '|' && !v2)
                {
                    cell.Append('|');
                }
                else
                {
                    cell.Append(c).Append(source[i + 1]);
                }

                i++;
            }
            else if (c == '|')
            {
                cells.Add(Trimmed(cell, source, cellStart));
                cell.Clear();
                cellStart = i + 1;
            }
            else
            {
                cell.Append(c);
            }
        }

        cells.Add(Trimmed(cell, source, cellStart));
        return cells;
    }

    private static (string, int) Trimmed(StringBuilder cell, string source, int cellStart)
    {
        var text = cell.ToString();
        var lead = text.Length - text.TrimStart().Length;
        return (text.Trim(), ByteOffset(source, cellStart + lead));
    }

    private static int Fences(string source, int start, int end)
    {
        var count = 0;
        for (var i = start; i + 2 < end; i++)
        {
            if (source[i] == '`' && source[i + 1] == '`' && source[i + 2] == '`')
            {
                count++;
                i += 2;
            }
        }

        return count;
    }

    private static string? Inline(string text, int byteBase, bool v2, bool blocks, StringBuilder output, List<TextEntity> found) =>
        v2 ? InlineV2(text, byteBase, blocks, output, found) : InlineLegacy(text, byteBase, output, found);

    private sealed class Open(string type, int start, int byteOffset)
    {
        public string Type { get; } = type;
        public int Start { get; } = start;
        public int ByteOffset { get; } = byteOffset;
        public string? Language { get; init; }
    }

    /// <summary>Telegram's MarkdownV2. Blockquote lines start with '>' (or "**>" for an expandable one) when <paramref name="blocks"/>.</summary>
    private static string? InlineV2(string text, int byteBase, bool blocks, StringBuilder output, List<TextEntity> found)
    {
        var open = new List<Open>();
        int? quote = null;
        var expandable = false;

        char At(int index) => index < text.Length ? text[index] : '\0';
        int Bytes(int index) => byteBase + ByteOffset(text, index);
        string Reserved(char c) => $"Character '{c}' is reserved and must be escaped with the preceding '\\'";

        string? CloseQuote()
        {
            if (open.Count > 0) return $"Can't find end of {Name(open[^1].Type)} entity at byte offset {open[^1].ByteOffset}";
            if (quote is not { } begin) return null;
            var end = output.Length;
            if (end > begin && output[end - 1] == '\n') end--;
            if (end > begin) found.Add(new TextEntity(expandable ? "expandable_blockquote" : "blockquote", begin, end - begin));
            quote = null;
            return null;
        }

        for (var i = 0; i < text.Length; i++)
        {
            var lineStart = i == 0 || text[i - 1] == '\n';
            if (blocks && lineStart)
            {
                if (quote is not null)
                {
                    if (text[i] == '>') continue;
                    if (CloseQuote() is { } problem) return problem;
                }

                if (open.Count == 0 && text[i] == '>')
                {
                    (quote, expandable) = (output.Length, false);
                    continue;
                }

                if (open.Count == 0 && text.AsSpan(i).StartsWith("**>", StringComparison.Ordinal))
                {
                    (quote, expandable) = (output.Length, true);
                    i += 2;
                    continue;
                }
            }

            var c = text[i];
            if (c == '\\' && At(i + 1) is > '\0' and <= '~')
            {
                output.Append(text[++i]);
                continue;
            }

            var top = open.Count > 0 ? open[^1] : null;
            var inCode = top?.Type is "code" or "pre";
            if (inCode ? c != '`' : !ReservedV2.Contains(c, StringComparison.Ordinal))
            {
                output.Append(c);
                continue;
            }

            // "||" at the end of a quote's last line makes it expandable.
            if (quote is not null && c == '|' && At(i + 1) == '|' && top?.Type != "spoiler" && open.Count == 0
                && At(i + 2) is '\0' or '\n' or '\r')
            {
                expandable = true;
                if (CloseQuote() is { } problem) return problem;
                i++;
                continue;
            }

            var isEnd = top?.Type switch
            {
                "bold" => c == '*',
                "italic" => c == '_' && At(i + 1) != '_',
                "underline" => c == '_' && At(i + 1) == '_',
                "strikethrough" => c == '~',
                "spoiler" => c == '|' && At(i + 1) == '|',
                "code" => c == '`',
                "pre" => c == '`' && At(i + 1) == '`' && At(i + 2) == '`',
                "text_link" or "custom_emoji" => c == ']',
                _ => false,
            };

            if (!isEnd)
            {
                if (inCode) return Reserved(c);

                var byteAt = Bytes(i);
                string type;
                string? language = null;
                switch (c)
                {
                    case '_':
                        if (At(i + 1) == '_')
                        {
                            type = "underline";
                            i++;
                        }
                        else
                        {
                            type = "italic";
                        }

                        break;
                    case '*':
                        type = "bold";
                        break;
                    case '~':
                        type = "strikethrough";
                        break;
                    case '|' when At(i + 1) == '|':
                        type = "spoiler";
                        i++;
                        break;
                    case '[':
                        type = "text_link";
                        break;
                    case '!' when At(i + 1) == '[':
                        type = "custom_emoji";
                        i++;
                        break;
                    case '`' when At(i + 1) == '`' && At(i + 2) == '`':
                        type = "pre";
                        i = PreStart(text, i + 3, out language) - 1;
                        break;
                    case '`':
                        type = "code";
                        break;
                    default:
                        return Reserved(c);
                }

                open.Add(new Open(type, output.Length, byteAt) { Language = language });
                continue;
            }

            open.RemoveAt(open.Count - 1);
            string? url = null;
            switch (top!.Type)
            {
                case "underline" or "spoiler":
                    i++;
                    break;
                case "pre":
                    i += 2;
                    break;
                case "text_link" or "custom_emoji":
                    if (At(i + 1) != '(')
                    {
                        url = output.ToString(top.Start, output.Length - top.Start);
                        break;
                    }

                    i += 2;
                    var urlStart = i;
                    var link = new StringBuilder();
                    while (i < text.Length && text[i] != ')')
                    {
                        if (text[i] == '\\' && At(i + 1) is > '\0' and <= '~') i++;
                        link.Append(text[i++]);
                    }

                    if (i >= text.Length) return $"Can't find end of a URL at byte offset {Bytes(urlStart)}";
                    url = link.ToString();
                    break;
            }

            if (output.Length == top.Start) continue;

            // A link Dalan cannot open (tg://user?id=, a custom emoji) keeps only its text.
            if (top.Type == "custom_emoji" || (top.Type == "text_link" && !TelegramTable.IsWebLink(url))) continue;
            found.Add(new TextEntity(top.Type, top.Start, output.Length - top.Start, top.Type == "text_link" ? url : null, top.Language));
        }

        if (open.Count > 0) return $"Can't find end of {Name(open[^1].Type)} entity at byte offset {open[^1].ByteOffset}";
        return quote is not null ? CloseQuote() : null;
    }

    /// <summary>
    /// After "```": a language up to the first space when more text follows on that line, then one line break is skipped,
    /// as Telegram does. Returns the index where the code starts.
    /// </summary>
    private static int PreStart(string text, int i, out string? language)
    {
        language = null;
        var languageEnd = i;
        while (languageEnd < text.Length && !char.IsWhiteSpace(text[languageEnd]) && text[languageEnd] != '`') languageEnd++;
        if (languageEnd != i && languageEnd < text.Length && text[languageEnd] != '`')
        {
            language = text[i..languageEnd];
            i = languageEnd;
        }

        if (i < text.Length && text[i] is '\n' or '\r')
        {
            i += i + 1 < text.Length && text[i + 1] is '\n' or '\r' && text[i] != text[i + 1] ? 2 : 1;
        }

        return i;
    }

    /// <summary>Telegram's legacy Markdown: *bold*, _italic_, `code`, ```pre```, [text](url); no nesting; '\' escapes _ * ` [.</summary>
    private static string? InlineLegacy(string text, int byteBase, StringBuilder output, List<TextEntity> found)
    {
        char At(int index) => index < text.Length ? text[index] : '\0';

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\\' && At(i + 1) is '_' or '*' or '`' or '[')
            {
                output.Append(text[++i]);
                continue;
            }

            if (c is not ('_' or '*' or '`' or '['))
            {
                output.Append(c);
                continue;
            }

            var begin = i;
            var endCharacter = c == '[' ? ']' : c;
            var isPre = false;
            string? language = null;
            i++;
            if (c == '`' && At(i) == '`' && At(i + 1) == '`')
            {
                isPre = true;
                i = PreStart(text, i + 2, out language);
            }

            var start = output.Length;
            while (i < text.Length && (text[i] != endCharacter || (isPre && !(At(i + 1) == '`' && At(i + 2) == '`'))))
            {
                output.Append(text[i++]);
            }

            if (i == text.Length) return $"Can't find end of the entity starting at byte offset {byteBase + ByteOffset(text, begin)}";

            if (output.Length > start)
            {
                var length = output.Length - start;
                switch (c)
                {
                    case '_':
                        found.Add(new TextEntity("italic", start, length));
                        break;
                    case '*':
                        found.Add(new TextEntity("bold", start, length));
                        break;
                    case '`':
                        found.Add(isPre ? new TextEntity("pre", start, length, Language: language) : new TextEntity("code", start, length));
                        break;
                    case '[':
                        string url;
                        if (At(i + 1) != '(')
                        {
                            url = text[(begin + 1)..i];
                        }
                        else
                        {
                            i += 2;
                            var urlStart = i;
                            while (i < text.Length && text[i] != ')') i++;
                            url = text[urlStart..i];
                        }

                        if (TelegramTable.IsWebLink(url)) found.Add(new TextEntity("text_link", start, length, url));
                        break;
                }
            }

            if (isPre) i += 2;
        }

        return null;
    }

    /// <summary>Telegram's names of the kinds in its error messages.</summary>
    private static string Name(string type) => type switch
    {
        "bold" => "Bold",
        "italic" => "Italic",
        "underline" => "Underline",
        "strikethrough" => "Strikethrough",
        "spoiler" => "Spoiler",
        "code" => "Code",
        "pre" => "Pre",
        "text_link" => "TextUrl",
        _ => "CustomEmoji",
    };

    private static int ByteOffset(string text, int index) => Encoding.UTF8.GetByteCount(text.AsSpan(0, Math.Min(index, text.Length)));
}
