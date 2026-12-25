using Dalan.Relay.Contracts;
using Dalan.Relay.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Relay.Bots;

public enum IconResult
{
    Ok,
    NotAnImage,
    TooBig,
}

/// <summary>REL-51: the one icon of a bot. The builder REST call, the MCP tool and the Telegram adapter all end here.</summary>
internal sealed class BotIcons(IDbContextFactory<RelayDb> dbFactory, IOptionsMonitor<RelayOptions> options)
{
    public long MaxBytes => options.CurrentValue.MaxBotIconKb * 1024L;

    /// <summary>Checks the picture, then keeps it and raises the version.</summary>
    public async Task<IconResult> SetAsync(long botId, byte[] image, CancellationToken cancellationToken)
    {
        if (image.Length > MaxBytes) return IconResult.TooBig;
        if (Pictures.TypeOf(image) is not { } type) return IconResult.NotAnImage;

        // 0 by 0 when the header cannot be read: never fit for an app (REL-54), and never read again.
        var size = Pictures.SizeOf(image) ?? (0, 0);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Bots.Where(b => b.Id == botId).ExecuteUpdateAsync(set => set
            .SetProperty(b => b.Icon, image)
            .SetProperty(b => b.IconType, type)
            .SetProperty(b => b.IconWidth, size.Width)
            .SetProperty(b => b.IconHeight, size.Height)
            .SetProperty(b => b.IconVersion, b => b.IconVersion + 1), cancellationToken);
        return IconResult.Ok;
    }

    /// <summary>The version keeps growing after a removal, so a new icon never gets an old cache key; the JSON shows 0 while there is none.</summary>
    public async Task RemoveAsync(long botId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Bots.Where(b => b.Id == botId && b.IconType != null).ExecuteUpdateAsync(set => set
            .SetProperty(b => b.Icon, (byte[]?)null)
            .SetProperty(b => b.IconType, (string?)null)
            .SetProperty(b => b.IconWidth, (int?)null)
            .SetProperty(b => b.IconHeight, (int?)null)
            .SetProperty(b => b.IconVersion, b => b.IconVersion + 1), cancellationToken);
    }

    /// <summary>Reads a stream of at most <see cref="MaxBytes"/>; a longer one gives <see cref="IconResult.TooBig"/> without reading it all.</summary>
    public async Task<(IconResult Result, byte[] Image)> ReadAsync(Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes) return (IconResult.TooBig, []);
            buffer.Write(chunk, 0, read);
        }

        return (IconResult.Ok, buffer.ToArray());
    }
}
