using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ResearchOutlineBuilder.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Outlines",
                columns: table => new
                {
                    OutlineId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DateCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DateModified = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Outlines", x => x.OutlineId);
                });

            migrationBuilder.CreateTable(
                name: "Resources",
                columns: table => new
                {
                    ResourceId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ResourceType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    DateCreated = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DateArchived = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Authors = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Year = table.Column<int>(type: "int", nullable: true),
                    JournalName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Volume = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Issue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Pages = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Doi = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Url = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MediaKind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Creator = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SourcePublisher = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Publication = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DatePublished = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Resources", x => x.ResourceId);
                });

            migrationBuilder.CreateTable(
                name: "Sections",
                columns: table => new
                {
                    SectionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OutlineId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sections", x => x.SectionId);
                    table.ForeignKey(
                        name: "FK_Sections_Outlines_OutlineId",
                        column: x => x.OutlineId,
                        principalTable: "Outlines",
                        principalColumn: "OutlineId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SectionResources",
                columns: table => new
                {
                    SectionResourceId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SectionId = table.Column<int>(type: "int", nullable: false),
                    ResourceId = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DateAdded = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SectionResources", x => x.SectionResourceId);
                    table.ForeignKey(
                        name: "FK_SectionResources_Resources_ResourceId",
                        column: x => x.ResourceId,
                        principalTable: "Resources",
                        principalColumn: "ResourceId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SectionResources_Sections_SectionId",
                        column: x => x.SectionId,
                        principalTable: "Sections",
                        principalColumn: "SectionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Outlines",
                columns: new[] { "OutlineId", "DateCreated", "DateModified", "Description", "Title" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 11, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), "How hybrid and fully remote schedules affect output, job satisfaction, and office use.", "Remote Work and Employee Productivity" },
                    { 2, new DateTime(2026, 11, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), "Early plan for a paper on city heat, tree cover, and heat-related illness.", "Urban Heat Islands and Public Health" }
                });

            migrationBuilder.InsertData(
                table: "Resources",
                columns: new[] { "ResourceId", "Authors", "DateArchived", "DateCreated", "Description", "Doi", "IsArchived", "Issue", "JournalName", "Pages", "ResourceType", "Title", "Url", "Volume", "Year" },
                values: new object[,]
                {
                    { 1, "Morgan, T.; Patel, R.", null, new DateTime(2026, 11, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), "Compares output of employees on two-day, three-day, and fully in-office schedules over one year.", "10.5555/jws.2022.0142", false, "2", "Journal of Workplace Studies", "45-67", "JournalArticle", "Productivity Effects of Hybrid Work Schedules", "https://example.org/jws/2022/0142", "14", 2022 },
                    { 2, "Nguyen, H.", new DateTime(2026, 11, 20, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), "Survey of office workers linking longer commutes to lower job satisfaction.", "10.5555/jws.2019.0417", true, "4", "Journal of Workplace Studies", "301-318", "JournalArticle", "Commute Time and Job Satisfaction", null, "11", 2019 }
                });

            migrationBuilder.InsertData(
                table: "Resources",
                columns: new[] { "ResourceId", "Authors", "DateArchived", "DateCreated", "DatePublished", "Description", "IsArchived", "Publication", "ResourceType", "Title", "Url" },
                values: new object[] { 3, "Lee, J.", null, new DateTime(2026, 11, 12, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2025, 3, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), "News coverage of employers shrinking or redesigning offices after hybrid schedules stuck.", false, "The Example Times", "NewsArticle", "Companies Rethink Office Space as Hybrid Work Holds Steady", "https://example.com/news/hybrid-office-space" });

            migrationBuilder.InsertData(
                table: "Resources",
                columns: new[] { "ResourceId", "Creator", "DateArchived", "DateCreated", "Description", "IsArchived", "MediaKind", "ResourceType", "SourcePublisher", "Title", "Url", "Year" },
                values: new object[] { 4, "Example Labor Statistics Office", null, new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), "Yearly percentage of employees working remotely at least part of the week, by industry.", false, "Dataset", "Media", "Example Open Data Portal", "Share of Remote Workers by Industry, 2020-2024", "https://example.gov/data/remote-work-by-industry", 2024 });

            migrationBuilder.InsertData(
                table: "Resources",
                columns: new[] { "ResourceId", "DateArchived", "DateCreated", "Description", "IsArchived", "ResourceType", "Title" },
                values: new object[] { 5, null, new DateTime(2026, 11, 15, 0, 0, 0, 0, DateTimeKind.Unspecified), "Bar chart with one pair of bars per team. Look for a dataset or build it from the hybrid schedules article.", false, "Placeholder", "Need a chart comparing output before and after hybrid schedules" });

            migrationBuilder.InsertData(
                table: "Resources",
                columns: new[] { "ResourceId", "Authors", "DateArchived", "DateCreated", "Description", "Doi", "IsArchived", "Issue", "JournalName", "Pages", "ResourceType", "Title", "Url", "Volume", "Year" },
                values: new object[] { 6, "Alvarez, M.; Okafor, D.", null, new DateTime(2026, 11, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), "Measures how neighborhood tree cover relates to afternoon surface temperatures in three cities.", "10.5555/ucr.2021.0088", false, null, "Urban Climate Review", null, "JournalArticle", "Tree Canopy Cover and Summer Surface Temperatures", null, null, 2021 });

            migrationBuilder.InsertData(
                table: "Resources",
                columns: new[] { "ResourceId", "Creator", "DateArchived", "DateCreated", "Description", "IsArchived", "MediaKind", "ResourceType", "SourcePublisher", "Title", "Url", "Year" },
                values: new object[] { 7, "Example Earth Imaging Lab", null, new DateTime(2026, 11, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), "Satellite thermal image showing surface temperature differences across a downtown area.", false, "Image", "Media", null, "Thermal Map of Downtown Heat Islands", null, 2023 });

            migrationBuilder.InsertData(
                table: "Sections",
                columns: new[] { "SectionId", "Name", "Notes", "OutlineId", "Position" },
                values: new object[,]
                {
                    { 1, "Introduction", "Set up the shift to hybrid work and why productivity is the open question.", 1, 1 },
                    { 2, "Literature Review", null, 1, 2 },
                    { 3, "Methodology", null, 1, 3 },
                    { 4, "Discussion", null, 1, 4 },
                    { 5, "Introduction", null, 2, 1 },
                    { 6, "Literature Review", null, 2, 2 }
                });

            migrationBuilder.InsertData(
                table: "SectionResources",
                columns: new[] { "SectionResourceId", "DateAdded", "Notes", "ResourceId", "SectionId" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 11, 12, 0, 0, 0, 0, DateTimeKind.Unspecified), "Opening hook about where office work stands now.", 3, 1 },
                    { 2, new DateTime(2026, 11, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), "Main study for the productivity numbers.", 1, 2 },
                    { 3, new DateTime(2026, 11, 11, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, 2 },
                    { 4, new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), "Source for the industry breakdown.", 4, 3 },
                    { 5, new DateTime(2026, 11, 15, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 5, 4 },
                    { 6, new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), "Come back to the limits of this study.", 1, 4 },
                    { 7, new DateTime(2026, 11, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 7, 5 },
                    { 8, new DateTime(2026, 11, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 6, 6 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_SectionResources_ResourceId",
                table: "SectionResources",
                column: "ResourceId");

            migrationBuilder.CreateIndex(
                name: "IX_SectionResources_SectionId_ResourceId",
                table: "SectionResources",
                columns: new[] { "SectionId", "ResourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sections_OutlineId",
                table: "Sections",
                column: "OutlineId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SectionResources");

            migrationBuilder.DropTable(
                name: "Resources");

            migrationBuilder.DropTable(
                name: "Sections");

            migrationBuilder.DropTable(
                name: "Outlines");
        }
    }
}
