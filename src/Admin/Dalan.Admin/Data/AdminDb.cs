using Dalan.Admin.AccessLog;
using Dalan.Admin.Audit;
using Dalan.Admin.Contact;
using Dalan.Admin.Settings;
using Dalan.Admin.Showcase;
using Dalan.Admin.Stats;
using Microsoft.EntityFrameworkCore;

namespace Dalan.Admin.Data;

public sealed class AdminDb(DbContextOptions<AdminDb> options) : DbContext(options)
{
    public const string Schema = "admin";

    public DbSet<AccessLogEntry> AccessLog => Set<AccessLogEntry>();
    public DbSet<SettingRow> Settings => Set<SettingRow>();
    public DbSet<AuditEntry> Audit => Set<AuditEntry>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<SupportReply> SupportReplies => Set<SupportReply>();
    public DbSet<SupportChallenge> SupportChallenges => Set<SupportChallenge>();
    public DbSet<SupportGuestLink> SupportGuestLinks => Set<SupportGuestLink>();
    public DbSet<SupportJob> SupportJobs => Set<SupportJob>();
    public DbSet<PageView> PageViews => Set<PageView>();
    public DbSet<SiteDay> SiteDays => Set<SiteDay>();
    public DbSet<ShowcaseItem> ShowcaseItems => Set<ShowcaseItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<AccessLogEntry>(entry =>
        {
            entry.ToTable("access_log");
            // Text ("User", "Bot", "Phone", "Email"), so the table can be read with plain SQL until the admin screen exists.
            entry.Property(e => e.Actor).HasConversion<string>();
            // "The addresses of this user or bot", newest first: the question a complaint asks.
            entry.HasIndex(e => new { e.Actor, e.ActorId, e.At });
            // "Who asked for the codes sent to this number" (ADM-04).
            entry.HasIndex(e => e.Phone).HasFilter("phone IS NOT NULL");
            // ADM-16: the same for email codes.
            entry.HasIndex(e => e.Email).HasFilter("email IS NOT NULL");
            // For the retention delete (ADM-03).
            entry.HasIndex(e => e.At);
            // ADM-10: "who else used this address".
            entry.HasIndex(e => e.Address);
        });

        modelBuilder.Entity<SettingRow>(setting =>
        {
            setting.ToTable("settings");
            setting.HasKey(s => s.Key);
        });

        modelBuilder.Entity<AuditEntry>(entry => entry.ToTable("audit_log"));

        modelBuilder.Entity<ContactMessage>(message =>
        {
            message.ToTable("contact_messages");
            // ADM-17: "how many did this address send today".
            message.HasIndex(m => new { m.Address, m.At });
            message.HasIndex(m => new { m.UserId, m.Id });
            message.HasIndex(m => m.Email).HasFilter("user_id IS NULL AND guest_verified_at IS NOT NULL");
            message.HasMany(m => m.Replies).WithOne().HasForeignKey(reply => reply.ConversationId);
        });
        modelBuilder.Entity<SupportReply>(reply =>
        {
            reply.ToTable("support_replies");
            reply.HasIndex(r => new { r.ConversationId, r.Id });
            reply.HasIndex(r => new { r.ConversationId, r.AdminId, r.RequestId }).IsUnique();
        });

        modelBuilder.Entity<SupportChallenge>(challenge =>
        {
            challenge.ToTable("support_challenges");
            challenge.HasIndex(c => new { c.Address, c.CreatedAt });
            challenge.HasIndex(c => c.CreatedAt);
        });

        modelBuilder.Entity<SupportGuestLink>(link =>
        {
            link.ToTable("support_guest_links");
            link.HasOne<ContactMessage>().WithMany().HasForeignKey(l => l.ConversationId);
            link.HasIndex(l => l.TokenHash).IsUnique();
            link.HasIndex(l => new { l.Email, l.CreatedAt });
            link.HasIndex(l => new { l.Address, l.CreatedAt });
            link.HasIndex(l => l.NextAttemptAt).HasFilter("protected_token IS NOT NULL");
        });

        modelBuilder.Entity<SupportJob>(job =>
        {
            job.ToTable("support_jobs");
            job.HasOne<ContactMessage>().WithMany().HasForeignKey(j => j.ConversationId);
            job.HasIndex(j => j.NextAttemptAt);
            job.HasIndex(j => j.ReplyId);
        });

        // ADM-23, ADM-24: only days, paths and numbers.
        modelBuilder.Entity<PageView>(view =>
        {
            view.ToTable("page_views");
            view.HasKey(v => new { v.Day, v.Path });
        });
        modelBuilder.Entity<SiteDay>(day =>
        {
            day.ToTable("site_days");
            day.HasKey(d => d.Day);
        });

        // ADM-36: the sites and games of the showcase.
        modelBuilder.Entity<ShowcaseItem>(item =>
        {
            item.ToTable("showcase_items");
            item.Property(i => i.Kind).HasConversion<string>();
            item.HasIndex(i => i.Address).IsUnique();
        });
    }
}
