using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FieldOps.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class LinkProductsToImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "import_id",
                table: "products",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_products_import_id",
                table: "products",
                column: "import_id");

            migrationBuilder.AddForeignKey(
                name: "fk_products_product_imports_import_id",
                table: "products",
                column: "import_id",
                principalTable: "product_imports",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_products_product_imports_import_id",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_import_id",
                table: "products");

            migrationBuilder.DropColumn(
                name: "import_id",
                table: "products");
        }
    }
}
