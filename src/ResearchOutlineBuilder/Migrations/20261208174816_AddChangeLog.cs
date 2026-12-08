using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResearchOutlineBuilder.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ResourceChanges",
                columns: table => new
                {
                    ResourceChangeId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ResourceId = table.Column<int>(type: "int", nullable: false),
                    DateChanged = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceChanges", x => x.ResourceChangeId);
                    table.ForeignKey(
                        name: "FK_ResourceChanges_Resources_ResourceId",
                        column: x => x.ResourceId,
                        principalTable: "Resources",
                        principalColumn: "ResourceId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ResourceChangeFields",
                columns: table => new
                {
                    ResourceChangeFieldId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ResourceChangeId = table.Column<int>(type: "int", nullable: false),
                    FieldName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OldValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceChangeFields", x => x.ResourceChangeFieldId);
                    table.ForeignKey(
                        name: "FK_ResourceChangeFields_ResourceChanges_ResourceChangeId",
                        column: x => x.ResourceChangeId,
                        principalTable: "ResourceChanges",
                        principalColumn: "ResourceChangeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ResourceChangeUsages",
                columns: table => new
                {
                    ResourceChangeUsageId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ResourceChangeId = table.Column<int>(type: "int", nullable: false),
                    OutlineId = table.Column<int>(type: "int", nullable: true),
                    OutlineTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SectionId = table.Column<int>(type: "int", nullable: true),
                    SectionName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceChangeUsages", x => x.ResourceChangeUsageId);
                    table.ForeignKey(
                        name: "FK_ResourceChangeUsages_Outlines_OutlineId",
                        column: x => x.OutlineId,
                        principalTable: "Outlines",
                        principalColumn: "OutlineId");
                    table.ForeignKey(
                        name: "FK_ResourceChangeUsages_ResourceChanges_ResourceChangeId",
                        column: x => x.ResourceChangeId,
                        principalTable: "ResourceChanges",
                        principalColumn: "ResourceChangeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResourceChangeUsages_Sections_SectionId",
                        column: x => x.SectionId,
                        principalTable: "Sections",
                        principalColumn: "SectionId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ResourceChangeFields_ResourceChangeId",
                table: "ResourceChangeFields",
                column: "ResourceChangeId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceChanges_ResourceId_DateChanged",
                table: "ResourceChanges",
                columns: new[] { "ResourceId", "DateChanged" });

            migrationBuilder.CreateIndex(
                name: "IX_ResourceChangeUsages_OutlineId",
                table: "ResourceChangeUsages",
                column: "OutlineId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceChangeUsages_ResourceChangeId",
                table: "ResourceChangeUsages",
                column: "ResourceChangeId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceChangeUsages_SectionId",
                table: "ResourceChangeUsages",
                column: "SectionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ResourceChangeFields");

            migrationBuilder.DropTable(
                name: "ResourceChangeUsages");

            migrationBuilder.DropTable(
                name: "ResourceChanges");
        }
    }
}
