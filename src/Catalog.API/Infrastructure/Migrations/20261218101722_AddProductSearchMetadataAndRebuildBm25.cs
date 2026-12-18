using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Catalog.API.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProductSearchMetadataAndRebuildBm25 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "search_metadata",
                table: "products",
                type: "text",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE products p
                SET search_metadata = TRIM(CONCAT_WS(' ',
                    (SELECT c.name FROM categories c WHERE c.id = p.category_id),
                    (SELECT CASE WHEN b.name IS NOT NULL AND LOWER(TRIM(b.name)) <> 'khác' THEN b.name END FROM brands b WHERE b.id = p.brand_id)
                ));
                """);

            migrationBuilder.Sql("DROP INDEX IF EXISTS idx_products_bm25;");
            migrationBuilder.Sql(
                "CREATE INDEX IF NOT EXISTS idx_products_bm25 ON products USING paradedb (id, (name::pdb.unicode_words('ascii_folding=true')), (search_metadata::pdb.unicode_words('ascii_folding=true')), (description::pdb.unicode_words('ascii_folding=true')), specifications);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS idx_products_bm25;");
            migrationBuilder.DropColumn(
                name: "search_metadata",
                table: "products");
            migrationBuilder.Sql(
                "CREATE INDEX IF NOT EXISTS idx_products_bm25 ON products USING paradedb (id, (name::pdb.unicode_words('ascii_folding=true')), (description::pdb.unicode_words('ascii_folding=true')), specifications);");
        }
    }
}
