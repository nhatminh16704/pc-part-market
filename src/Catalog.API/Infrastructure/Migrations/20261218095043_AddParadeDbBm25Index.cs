using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Catalog.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddParadeDbBm25Index : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_search;");
            migrationBuilder.Sql(
                "CREATE INDEX IF NOT EXISTS idx_products_bm25 ON products USING paradedb (id, (name::pdb.unicode_words('ascii_folding=true')), (description::pdb.unicode_words('ascii_folding=true')), specifications);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS idx_products_bm25;");
        }
    }
}
