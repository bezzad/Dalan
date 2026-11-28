namespace Dalan.Sites.Names;

/// <summary>SITE-01: a site is a name owned by one builder. Its address is "name.(sites domain)".</summary>
public sealed class Site
{
    public long Id { get; set; }
    public long OwnerUserId { get; set; }
    public required string Name { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>SITE-28: when an agent first opened a session for it; null while the name is only reserved.</summary>
    public DateTimeOffset? ConnectedAt { get; set; }
}
