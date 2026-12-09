using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataDico.Shared.Catalog.Migrations
{
    /// <inheritdoc />
    public partial class R2BusinessRelations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BusinessRelations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    SourceId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FromObjectId = table.Column<long>(type: "INTEGER", nullable: false),
                    ToObjectId = table.Column<long>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    OrphanReasonsJson = table.Column<string>(type: "TEXT", nullable: false, defaultValue: "[]"),
                    Version = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L),
                    CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessRelations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusinessRelations_CatalogObjects_FromObjectId",
                        column: x => x.FromObjectId,
                        principalTable: "CatalogObjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessRelations_CatalogObjects_ToObjectId",
                        column: x => x.ToObjectId,
                        principalTable: "CatalogObjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessRelations_Sources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "Sources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BusinessRelationColumns",
                columns: table => new
                {
                    RelationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Ordinal = table.Column<int>(type: "INTEGER", nullable: false),
                    FromColumnId = table.Column<long>(type: "INTEGER", nullable: false),
                    ToColumnId = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessRelationColumns", x => new { x.RelationId, x.Ordinal });
                    table.ForeignKey(
                        name: "FK_BusinessRelationColumns_BusinessRelations_RelationId",
                        column: x => x.RelationId,
                        principalTable: "BusinessRelations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BusinessRelationColumns_CatalogColumns_FromColumnId",
                        column: x => x.FromColumnId,
                        principalTable: "CatalogColumns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessRelationColumns_CatalogColumns_ToColumnId",
                        column: x => x.ToColumnId,
                        principalTable: "CatalogColumns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRelationColumns_FromColumnId",
                table: "BusinessRelationColumns",
                column: "FromColumnId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRelationColumns_ToColumnId",
                table: "BusinessRelationColumns",
                column: "ToColumnId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRelations_FromObjectId",
                table: "BusinessRelations",
                column: "FromObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRelations_Key",
                table: "BusinessRelations",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRelations_SourceId_Status",
                table: "BusinessRelations",
                columns: new[] { "SourceId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRelations_ToObjectId",
                table: "BusinessRelations",
                column: "ToObjectId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessRelationColumns");

            migrationBuilder.DropTable(
                name: "BusinessRelations");
        }
    }
}
