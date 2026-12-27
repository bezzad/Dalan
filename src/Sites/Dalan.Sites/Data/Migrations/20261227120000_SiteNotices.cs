using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Sites.Data.Migrations
{
    /// <summary>
    /// SITE-25: the site names each builder has given a notice for. Filled from the sites there are, so they are not told again.
    /// Only raw SQL reads it, so the model snapshot does not change.
    /// </summary>
    [DbContext(typeof(SitesDb))]
    [Migration("20261227120000_SiteNotices")]
    public partial class SiteNotices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE sites.site_notices (
                    owner_user_id bigint NOT NULL,
                    name text NOT NULL,
                    CONSTRAINT pk_site_notices PRIMARY KEY (owner_user_id, name)
                );
                INSERT INTO sites.site_notices (owner_user_id, name) SELECT owner_user_id, name FROM sites.sites;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE sites.site_notices;");
        }
    }
}
