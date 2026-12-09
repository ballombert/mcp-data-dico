using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataDico.Shared.Catalog.Migrations
{
    /// <inheritdoc />
    public partial class DomainDescription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "CatalogDomains",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Description",
                table: "CatalogDomains");
        }
    }
}
