using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Sites.Data.Migrations
{
    /// <summary>ADM-32: who gets beta versions of the agent, and which versions an admin made public. Only raw SQL reads them.</summary>
    [DbContext(typeof(SitesDb))]
    [Migration("20261202100000_AgentChannels")]
    public partial class AgentChannels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE sites.agent_beta (
                    user_id bigint NOT NULL,
                    created_at timestamp with time zone NOT NULL,
                    CONSTRAINT pk_agent_beta PRIMARY KEY (user_id)
                );
                CREATE TABLE sites.agent_public (
                    version text NOT NULL,
                    made_public_at timestamp with time zone NOT NULL,
                    CONSTRAINT pk_agent_public PRIMARY KEY (version)
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TABLE sites.agent_public;
                DROP TABLE sites.agent_beta;
                """);
        }
    }
}
