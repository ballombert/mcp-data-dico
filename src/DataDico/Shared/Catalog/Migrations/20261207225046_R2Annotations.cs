using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataDico.Shared.Catalog.Migrations
{
    /// <inheritdoc />
    public partial class R2Annotations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "AnnotatedAt",
                table: "Sources",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "AnnotationVersion",
                table: "Sources",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "DescriptionStatus",
                table: "Sources",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "undocumented");

            migrationBuilder.Sql(
                "UPDATE \"Sources\" SET \"DescriptionStatus\" = 'documented' " +
                "WHERE \"Description\" IS NOT NULL AND trim(\"Description\") <> '';");

            migrationBuilder.AddColumn<long>(
                name: "AnnotatedAt",
                table: "CatalogObjects",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "AnnotationVersion",
                table: "CatalogObjects",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "CatalogObjects",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DescriptionStatus",
                table: "CatalogObjects",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "undocumented");

            migrationBuilder.AddColumn<string>(
                name: "Domain",
                table: "CatalogObjects",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsIgnored",
                table: "CatalogObjects",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "AnnotatedAt",
                table: "CatalogColumns",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "AnnotationVersion",
                table: "CatalogColumns",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "CatalogColumns",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DescriptionStatus",
                table: "CatalogColumns",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "undocumented");

            migrationBuilder.AddColumn<string>(
                name: "EnumValuesJson",
                table: "CatalogColumns",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<bool>(
                name: "IsSensitive",
                table: "CatalogColumns",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogObjects_SourceId_Domain",
                table: "CatalogObjects",
                columns: new[] { "SourceId", "Domain" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CatalogObjects_SourceId_Domain",
                table: "CatalogObjects");

            migrationBuilder.DropColumn(
                name: "AnnotatedAt",
                table: "Sources");

            migrationBuilder.DropColumn(
                name: "AnnotationVersion",
                table: "Sources");

            migrationBuilder.DropColumn(
                name: "DescriptionStatus",
                table: "Sources");

            migrationBuilder.DropColumn(
                name: "AnnotatedAt",
                table: "CatalogObjects");

            migrationBuilder.DropColumn(
                name: "AnnotationVersion",
                table: "CatalogObjects");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "CatalogObjects");

            migrationBuilder.DropColumn(
                name: "DescriptionStatus",
                table: "CatalogObjects");

            migrationBuilder.DropColumn(
                name: "Domain",
                table: "CatalogObjects");

            migrationBuilder.DropColumn(
                name: "IsIgnored",
                table: "CatalogObjects");

            migrationBuilder.DropColumn(
                name: "AnnotatedAt",
                table: "CatalogColumns");

            migrationBuilder.DropColumn(
                name: "AnnotationVersion",
                table: "CatalogColumns");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "CatalogColumns");

            migrationBuilder.DropColumn(
                name: "DescriptionStatus",
                table: "CatalogColumns");

            migrationBuilder.DropColumn(
                name: "EnumValuesJson",
                table: "CatalogColumns");

            migrationBuilder.DropColumn(
                name: "IsSensitive",
                table: "CatalogColumns");
        }
    }
}
