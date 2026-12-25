using System.Globalization;
using Dalan.Admin.Data;
using Dalan.Relay.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.Showcase;

internal sealed record ShowcaseText(string? Name, string? Line, string? Alt);

/// <summary>ADM-37: what the admin sends. No pictures on a change keeps the present ones.</summary>
internal sealed record ShowcaseItemRequest(string? Kind, string? Address, ShowcaseText? Fa, ShowcaseText? En, PicturesChange? Pictures);

/// <summary>ADM-41: the texts of a language with the address, on this server, of the picture it shows.</summary>
internal sealed record ShowcaseCopy(string Name, string Line, string Alt, string Picture);

/// <summary>ADM-36: as visitors and the admin read it. <see cref="Pictures"/>: the present ones, "both", or "fa" and "en".</summary>
internal sealed record ShowcaseItemJson(
    long Id, ShowcaseKind Kind, string Address, ShowcaseCopy Fa, ShowcaseCopy En, IReadOnlyList<string> Pictures);

internal enum ShowcaseOutcome
{
    Done,
    NotFound,
    BadAddress,
    BadPicture,
    BadText,
    Exists,
}

/// <summary>ADM-36 to ADM-38: the sites and games of the showcase. Each change holds the table, so places never clash.</summary>
internal sealed class ShowcaseItems(IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options)
{
    public async Task<IReadOnlyList<ShowcaseItemJson>> ListAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var items = await db.ShowcaseItems.AsNoTracking().OrderBy(i => i.Position).ThenBy(i => i.Id)
            .Select(i => new
            {
                i.Id, i.Kind, i.Address, i.NameFa, i.LineFa, i.AltFa, i.NameEn, i.LineEn, i.AltEn, i.PictureVersion, i.PictureLang,
                HasEn = i.PictureEn != null,
            })
            .ToListAsync(cancellationToken);
        return [.. items.Select(i =>
        {
            var present = ShowcasePictures.Present(
                i.PictureLang is null, i.PictureLang == ShowcasePictures.ForFa, i.PictureLang == ShowcasePictures.ForEn || i.HasEn);
            return new ShowcaseItemJson(i.Id, i.Kind, i.Address,
                new ShowcaseCopy(i.NameFa, i.LineFa, i.AltFa, PictureAddress(ShowcasePictures.ForFa)),
                new ShowcaseCopy(i.NameEn, i.LineEn, i.AltEn, PictureAddress(ShowcasePictures.ForEn)), present);

            string PictureAddress(string lang) =>
                string.Create(CultureInfo.InvariantCulture, $"/api/public/showcase/{i.Id}/picture") + ShowcasePictures.Query(lang, present, i.PictureVersion);
        })];
    }

    /// <summary>ADM-41: the picture a language shows; without a language, the first one.</summary>
    public async Task<ShowcasePicture?> PictureAsync(long id, string? lang, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var english = lang == ShowcasePictures.ForEn;
        var found = await db.ShowcaseItems.AsNoTracking().Where(i => i.Id == id)
            .Select(i => new
            {
                Bytes = english && i.PictureEn != null ? i.PictureEn : i.Picture,
                Type = english && i.PictureEnType != null ? i.PictureEnType : i.PictureType,
            })
            .FirstOrDefaultAsync(cancellationToken);
        return found is null ? null : new ShowcasePicture(found.Bytes, found.Type);
    }

    /// <summary>Adds (<paramref name="id"/> null) or changes an entry. The address is the checked one, for the audit log.</summary>
    public async Task<(ShowcaseOutcome Outcome, long Id, string Address)> SaveAsync(long? id, ShowcaseItemRequest? request, CancellationToken cancellationToken)
    {
        var limits = options.CurrentValue;
        if (Address(request?.Address, limits.ShowcaseTextMaxLength) is not { } address) return (ShowcaseOutcome.BadAddress, 0, "");
        if (!Enum.TryParse<ShowcaseKind>(request?.Kind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind)
            || Text(request?.Fa, limits) is not { } fa || Text(request?.En, limits) is not { } en)
            return (ShowcaseOutcome.BadText, 0, "");

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await LockAsync(db, cancellationToken);
        if (await db.ShowcaseItems.AnyAsync(i => i.Address == address && i.Id != id, cancellationToken)) return (ShowcaseOutcome.Exists, 0, "");

        var item = id is null ? null : await db.ShowcaseItems.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (id is not null && item is null) return (ShowcaseOutcome.NotFound, 0, "");
        var present = item is null ? ShowcasePictures.None : PicturesOf(item);
        var pictures = request?.Pictures is { } change ? present.After(change, limits.ShowcasePictureMaxKb, limits.ShowcasePictureMaxSide) : present;
        if (pictures is null || pictures.IsEmpty) return (ShowcaseOutcome.BadPicture, 0, "");
        if (item is null || item.Kind != kind)
        {
            var last = await db.ShowcaseItems.Where(i => i.Kind == kind).MaxAsync(i => (int?)i.Position, cancellationToken) ?? 0;
            if (item is null)
            {
                item = new ShowcaseItem
                {
                    Address = address, NameFa = "", LineFa = "", AltFa = "", NameEn = "", LineEn = "", AltEn = "", Picture = [], PictureType = "",
                };
                db.ShowcaseItems.Add(item);
            }

            item.Kind = kind;
            item.Position = last + 1;
        }

        item.Address = address;
        (item.NameFa, item.LineFa, item.AltFa) = fa;
        (item.NameEn, item.LineEn, item.AltEn) = en;
        if (request?.Pictures is not null) Keep(item, pictures);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (ShowcaseOutcome.Done, item.Id, address);
    }

    /// <summary>ADM-37: changes places with the neighbour of this moment, so a stale page can only move by one. The address, or null when it is gone.</summary>
    public async Task<string?> MoveAsync(long id, bool up, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await LockAsync(db, cancellationToken);
        var places = await db.ShowcaseItems.AsNoTracking().OrderBy(i => i.Position).ThenBy(i => i.Id)
            .Select(i => new { i.Id, i.Kind, i.Address }).ToListAsync(cancellationToken);
        if (places.Find(i => i.Id == id) is not { } moved) return null;

        var group = places.Where(i => i.Kind == moved.Kind).ToList();
        var at = group.IndexOf(moved);
        var to = up ? at - 1 : at + 1;
        if (to >= 0 && to < group.Count) (group[at], group[to]) = (group[to], group[at]);
        for (var i = 0; i < group.Count; i++)
        {
            var (item, position) = (group[i].Id, i + 1);
            await db.ShowcaseItems.Where(s => s.Id == item && s.Position != position)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.Position, position), cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return moved.Address;
    }

    /// <summary>The address of the removed entry, or null when it was already gone.</summary>
    public async Task<string?> RemoveAsync(long id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var address = await db.ShowcaseItems.Where(i => i.Id == id).Select(i => i.Address).FirstOrDefaultAsync(cancellationToken);
        return address is not null && await db.ShowcaseItems.Where(i => i.Id == id).ExecuteDeleteAsync(cancellationToken) > 0 ? address : null;
    }

    private static async Task<IDbContextTransaction> LockAsync(AdminDb db, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE admin.showcase_items IN SHARE ROW EXCLUSIVE MODE", cancellationToken);
        return transaction;
    }

    /// <summary>ADM-38: https, a host name with a dot, no user or password; without the slash of an empty path, so one site is one address.</summary>
    private static string? Address(string? text, int maxLength)
    {
        if (!Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0 || uri.HostNameType != UriHostNameType.Dns || !uri.Host.Trim('.').Contains('.', StringComparison.Ordinal))
            return null;
        var address = uri.PathAndQuery == "/" && uri.Fragment.Length == 0 ? uri.GetLeftPart(UriPartial.Authority) : uri.AbsoluteUri;
        return address.Length <= maxLength ? address : null;
    }

    private static (string Name, string Line, string Alt)? Text(ShowcaseText? text, AdminOptions limits)
    {
        var (name, line, alt) = (text?.Name?.Trim() ?? "", text?.Line?.Trim() ?? "", text?.Alt?.Trim() ?? "");
        return name.Length > 0 && name.Length <= limits.ShowcaseNameMaxLength && Fits(line) && Fits(alt) ? (name, line, alt) : null;

        bool Fits(string value) => value.Length > 0 && value.Length <= limits.ShowcaseTextMaxLength;
    }

    private static ShowcasePictures PicturesOf(ShowcaseItem item)
    {
        var picture = new ShowcasePicture(item.Picture, item.PictureType);
        return item.PictureLang switch
        {
            null => new ShowcasePictures(picture, null, null),
            ShowcasePictures.ForEn => new ShowcasePictures(null, null, picture),
            _ => new ShowcasePictures(null, picture, item.PictureEn is null ? null : new ShowcasePicture(item.PictureEn, item.PictureEnType!)),
        };
    }

    private static void Keep(ShowcaseItem item, ShowcasePictures pictures)
    {
        var first = (pictures.Both ?? pictures.Fa ?? pictures.En)!;
        (item.Picture, item.PictureType) = (first.Bytes, first.Type);
        item.PictureLang = pictures.Both is not null ? null : pictures.Fa is not null ? ShowcasePictures.ForFa : ShowcasePictures.ForEn;
        var second = pictures.Fa is null ? null : pictures.En;
        (item.PictureEn, item.PictureEnType) = (second?.Bytes, second?.Type);
        item.PictureVersion++;
    }
}
