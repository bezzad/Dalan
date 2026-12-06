using System.Text;
using Dalan.Relay.Contracts;

namespace Dalan.Telegram;

/// <summary>TG-25 and REL-68: the parts the HTML and Markdown parsers share.</summary>
internal static class TelegramTable
{
    /// <summary>
    /// Writes the table as plain lines ("cell | cell", one row per line) and adds a table entity over them, so a client
    /// that does not know tables still shows the cells.
    /// </summary>
    public static void Append(StringBuilder output, List<TextEntity> found, List<List<TableCell>> rows, List<string?>? align)
    {
        var start = output.Length;
        for (var r = 0; r < rows.Count; r++)
        {
            if (r > 0) output.Append('\n');
            for (var c = 0; c < rows[r].Count; c++)
            {
                if (c > 0) output.Append(" | ");
                output.Append(rows[r][c].Text);
            }
        }

        if (output.Length > start) found.Add(new TextEntity("table", start, output.Length - start, Table: new TextTable(rows, align)));
    }

    /// <summary>A cell holds inline kinds only: a pre becomes code, a quote keeps just its text. Null for none.</summary>
    public static List<TextEntity>? CellEntities(List<TextEntity> entities)
    {
        var kept = Sorted(entities
            .Where(e => e.Type is not ("blockquote" or "expandable_blockquote" or "table"))
            .Select(e => e.Type == "pre" ? new TextEntity("code", e.Offset, e.Length) : e)
            .ToList());
        return kept.Count > 0 ? kept : null;
    }

    /// <summary>In text order, an outer entity before the ones inside it, as Telegram gives them.</summary>
    public static List<TextEntity> Sorted(List<TextEntity> entities) =>
        [.. entities.OrderBy(e => e.Offset).ThenByDescending(e => e.Length)];

    public static bool IsWebLink(string? href) =>
        Uri.TryCreate(href, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
