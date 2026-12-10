using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResearchOutlineBuilder.Migrations
{
    // Gives every existing resource a Created change, so every resource has a history
    // (decided on the v1.2 epic, #93): one per resource, dated the resource's own DateCreated,
    // with no usage rows, since a new resource isn't in any sections.
    //
    // Written by hand instead of EF's generated InsertData, which would add the sample data's
    // seed rows (ConfigureResourceChanges) unconditionally and fail on a database where a sample
    // resource no longer exists (for example, after the first account deleted itself), and
    // would do nothing for every other resource. SQL Server only: tests build their database
    // from the model, seed rows included, and don't run migrations.
    /// <inheritdoc />
    public partial class AddCreatedChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. the sample resources' Created changes, with the same ids and dates as the seed
            //    data, for the sample resources that still exist
            migrationBuilder.Sql("""
                SET IDENTITY_INSERT [ResourceChanges] ON;
                INSERT INTO [ResourceChanges] ([ResourceChangeId], [ResourceId], [DateChanged], [Action])
                SELECT s.[Id], s.[ResourceId], CAST(s.[DateChanged] AS datetime2), N'Created'
                FROM (VALUES (1, 1, '2026-11-10'), (2, 2, '2026-11-10'), (3, 3, '2026-11-12'),
                             (4, 4, '2026-11-14'), (5, 5, '2026-11-15'), (6, 6, '2026-11-18'),
                             (7, 7, '2026-11-18')) AS s ([Id], [ResourceId], [DateChanged])
                WHERE EXISTS (SELECT 1 FROM [Resources] r WHERE r.[ResourceId] = s.[ResourceId])
                  AND NOT EXISTS (SELECT 1 FROM [ResourceChanges] c WHERE c.[ResourceChangeId] = s.[Id]);
                SET IDENTITY_INSERT [ResourceChanges] OFF;
                """);

            // 2. every other resource without a Created change, dated its DateCreated
            migrationBuilder.Sql("""
                INSERT INTO [ResourceChanges] ([ResourceId], [DateChanged], [Action])
                SELECT r.[ResourceId], r.[DateCreated], N'Created'
                FROM [Resources] r
                WHERE NOT EXISTS (SELECT 1 FROM [ResourceChanges] c
                                  WHERE c.[ResourceId] = r.[ResourceId] AND c.[Action] = N'Created')
                ORDER BY r.[ResourceId];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // removes Created changes (they never have field or usage rows), including any the
            // app added after this migration ran
            migrationBuilder.Sql("""
                DELETE FROM [ResourceChanges]
                WHERE [Action] = N'Created'
                  AND NOT EXISTS (SELECT 1 FROM [ResourceChangeFields] f WHERE f.[ResourceChangeId] = [ResourceChanges].[ResourceChangeId])
                  AND NOT EXISTS (SELECT 1 FROM [ResourceChangeUsages] u WHERE u.[ResourceChangeId] = [ResourceChanges].[ResourceChangeId]);
                """);
        }
    }
}
