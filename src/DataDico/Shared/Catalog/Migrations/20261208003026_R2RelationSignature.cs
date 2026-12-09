using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataDico.Shared.Catalog.Migrations
{
    /// <inheritdoc />
    public partial class R2RelationSignature : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Signature",
                table: "BusinessRelations",
                type: "TEXT",
                maxLength: 1400,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRelations_SourceId_Signature",
                table: "BusinessRelations",
                columns: new[] { "SourceId", "Signature" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BusinessRelations_SourceId_Signature",
                table: "BusinessRelations");

            migrationBuilder.DropColumn(
                name: "Signature",
                table: "BusinessRelations");
        }
    }
}
