using Dalan.Relay.Contracts;

namespace Dalan.Relay.Chats;

/// <summary>REL-53 and REL-68: the formatting rules of a text.</summary>
internal static class TextEntities
{
    private static readonly HashSet<string> Types = new(StringComparer.Ordinal)
    {
        "bold", "italic", "underline", "strikethrough", "spoiler", "code", "pre", "text_link", "blockquote", "expandable_blockquote", "table",
    };

    /// <summary>REL-68: a table cell holds only inline kinds.</summary>
    private static readonly HashSet<string> CellTypes = new(StringComparer.Ordinal)
    {
        "bold", "italic", "underline", "strikethrough", "spoiler", "code", "text_link",
    };

    private static readonly HashSet<string> Alignments = new(StringComparer.Ordinal) { "left", "center", "right" };

    /// <summary>
    /// True when the entities fit the text and the rules; <paramref name="stored"/> is then what to keep
    /// (a url only on text_link, a language only on pre, a table only on table; null for none).
    /// </summary>
    public static bool TryCheck(List<TextEntity>? entities, string text, RelayOptions options, out List<MessageEntity>? stored)
    {
        stored = null;
        if (entities is null or { Count: 0 }) return true;

        var count = 0;
        if (!TryCheck(entities, text, options, Types, ref count, out var checkedEntities)) return false;
        stored = checkedEntities;
        return true;
    }

    /// <summary><paramref name="count"/> adds up the entities of the text and of its table cells (REL-68).</summary>
    private static bool TryCheck(
        List<TextEntity> entities, string text, RelayOptions options, HashSet<string> types, ref int count, out List<MessageEntity> stored)
    {
        stored = [];
        count += entities.Count;
        if (count > options.MaxTextEntities) return false;

        var tables = new Dictionary<TextEntity, string>(ReferenceEqualityComparer.Instance);
        foreach (var entity in entities)
        {
            if (entity is null || !types.Contains(entity.Type) || entity.Offset < 0 || entity.Length <= 0
                || (long)entity.Offset + entity.Length > text.Length)
            {
                return false;
            }

            if (entity.Type == "text_link" && !IsWebLink(entity.Url, options)) return false;
            if (entity.Type == "table")
            {
                if (!TryTable(entity.Table, options, ref count, out var table)) return false;
                tables[entity] = table;
            }
        }

        // Two entities are apart, or one holds the other, so a client can draw them as a tree. A table holds nothing and
        // nothing holds a table: its cells have their own entities.
        var sorted = entities.OrderBy(e => e.Offset).ThenByDescending(e => e.Length).ToList();
        var open = new Stack<(int End, bool Table)>();
        foreach (var entity in sorted)
        {
            while (open.Count > 0 && open.Peek().End <= entity.Offset) open.Pop();
            var end = entity.Offset + entity.Length;
            if (open.Count > 0 && (end > open.Peek().End || open.Peek().Table || entity.Type == "table")) return false;
            open.Push((end, entity.Type == "table"));
        }

        stored = sorted.ConvertAll(e => new MessageEntity
        {
            Type = e.Type,
            Offset = e.Offset,
            Length = e.Length,
            Url = e.Type == "text_link" ? e.Url : null,
            Language = e.Type == "pre" && !string.IsNullOrEmpty(e.Language) ? e.Language : null,
            Table = tables.GetValueOrDefault(e),
        });
        return true;
    }

    /// <summary>REL-68: rows of one size inside the limits, known alignments, cells that follow REL-53. The table to keep, as JSON.</summary>
    private static bool TryTable(TextTable? table, RelayOptions options, ref int count, out string stored)
    {
        stored = "";
        if (table?.Rows is not { Count: > 0 } rows || rows.Count > options.MaxTableRows) return false;
        if (rows[0] is not { Count: > 0 } header || header.Count > options.MaxTableColumns) return false;

        var columns = header.Count;
        if (table.Align is { } align && (align.Count != columns || align.Any(a => a is not null && !Alignments.Contains(a)))) return false;

        var length = 0L;
        var kept = new List<List<TableCell>>(rows.Count);
        foreach (var row in rows)
        {
            if (row is null || row.Count != columns) return false;
            var cells = new List<TableCell>(columns);
            foreach (var cell in row)
            {
                if (cell?.Text is null) return false;
                length += cell.Text.Length;
                if (length > options.MaxTextLength) return false;

                List<TextEntity>? cellEntities = null;
                if (cell.Entities is { Count: > 0 })
                {
                    if (!TryCheck(cell.Entities, cell.Text, options, CellTypes, ref count, out var checkedCell)) return false;
                    cellEntities = MessageEntity.ToBot(checkedCell);
                }

                cells.Add(new TableCell(cell.Text, cellEntities));
            }

            kept.Add(cells);
        }

        var keptAlign = table.Align is { } given && given.Any(a => a is not null) ? given : null;
        stored = MessageEntity.TableText(new TextTable(kept, keptAlign))!;
        return true;
    }

    /// <summary>REL-20 and REL-53: an absolute http or https address within the length limit.</summary>
    public static bool IsWebLink(string? url, RelayOptions options) =>
        url is not null && url.Length <= options.MaxButtonUrlLength
        && Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
