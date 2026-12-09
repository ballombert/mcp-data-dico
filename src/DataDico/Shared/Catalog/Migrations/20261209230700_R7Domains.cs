using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataDico.Shared.Catalog.Migrations
{
    /// <inheritdoc />
    public partial class R7Domains : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CatalogDomains",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Icon = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Color = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                    ParentId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false, defaultValue: 1L),
                    CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogDomains", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CatalogDomains_CatalogDomains_ParentId",
                        column: x => x.ParentId,
                        principalTable: "CatalogDomains",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogObjectDomains",
                columns: table => new
                {
                    ObjectId = table.Column<long>(type: "INTEGER", nullable: false),
                    DomainId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAtTicks = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogObjectDomains", x => new { x.ObjectId, x.DomainId });
                    table.ForeignKey(
                        name: "FK_CatalogObjectDomains_CatalogDomains_DomainId",
                        column: x => x.DomainId,
                        principalTable: "CatalogDomains",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CatalogObjectDomains_CatalogObjects_ObjectId",
                        column: x => x.ObjectId,
                        principalTable: "CatalogObjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogDomains_Key",
                table: "CatalogDomains",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogDomains_ParentId_Name",
                table: "CatalogDomains",
                columns: new[] { "ParentId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogObjectDomains_DomainId",
                table: "CatalogObjectDomains",
                column: "DomainId");

            migrationBuilder.Sql("""
                INSERT INTO CatalogDomains (Id, Key, Name, Icon, Color, ParentId, Version, CreatedAt, UpdatedAt)
                SELECT lower(hex(randomblob(16))),
                       lower(hex(randomblob(16))),
                       trim(Domain),
                       'mdi-folder-outline',
                       '#226B66',
                       NULL,
                       1,
                       0,
                       0
                FROM (
                    SELECT DISTINCT trim(Domain) AS Domain
                    FROM CatalogObjects
                    WHERE Domain IS NOT NULL
                      AND trim(Domain) <> ''
                );

                INSERT INTO CatalogObjectDomains (ObjectId, DomainId, CreatedAtTicks)
                SELECT o.Id, d.Id, 0
                FROM CatalogObjects o
                JOIN CatalogDomains d ON d.ParentId IS NULL AND d.Name = trim(o.Domain)
                WHERE o.Domain IS NOT NULL
                  AND trim(o.Domain) <> '';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogObjectDomains");

            migrationBuilder.DropTable(
                name: "CatalogDomains");
        }
    }
}
