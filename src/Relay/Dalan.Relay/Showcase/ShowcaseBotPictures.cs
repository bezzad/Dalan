using System.Globalization;
using Dalan.Relay.Contracts;

namespace Dalan.Relay.Showcase;

/// <summary>
/// ADM-42, REL-73: the admin's pictures of a bot in the public list, never the bot's own icon. The row goes with the
/// showcase entry; it stays when the admin takes the pictures away, so a later one has a new address.
/// </summary>
public sealed class ShowcaseBotPictures
{
    public long BotId { get; set; }

    public byte[]? Both { get; set; }
    public string? BothType { get; set; }
    public byte[]? Fa { get; set; }
    public string? FaType { get; set; }
    public byte[]? En { get; set; }
    public string? EnType { get; set; }

    public string AltFa { get; set; } = "";
    public string AltEn { get; set; } = "";

    /// <summary>Part of the public address, so a changed picture is never read from a cache.</summary>
    public int Version { get; set; }
}

/// <summary>What the lists read of <see cref="ShowcaseBotPictures"/>: no bytes.</summary>
internal sealed record ShownBotPictures(int Version, bool Both, bool Fa, bool En, string AltFa, string AltEn)
{
    public IReadOnlyList<string> Present => ShowcasePictures.Present(Both, Fa, En);

    /// <summary>REL-73: the address and the text for a language; null with no picture.</summary>
    public ShownPicture? For(long botId, string lang) => Present is { Count: > 0 } present
        ? new ShownPicture(
            string.Create(CultureInfo.InvariantCulture, $"/api/showcase/{botId}/picture") + ShowcasePictures.Query(lang, present, Version),
            lang == ShowcasePictures.ForEn ? AltEn : AltFa)
        : null;
}
