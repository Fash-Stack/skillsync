using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkillSync.Catalogue.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class AddCourseReviewWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Remap legacy status values: Unpublished (2) becomes Archived (3),
            // then Published moves from 1 to its new value 2.
            migrationBuilder.Sql(
                """
                UPDATE catalogue."Courses" SET "Status" = 3 WHERE "Status" = 2;
                UPDATE catalogue."Courses" SET "Status" = 2 WHERE "Status" = 1;
                """);

            migrationBuilder.AddColumn<bool>(
                name: "HasEverBeenPublished",
                schema: "catalogue",
                table: "Courses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ReturnedReason",
                schema: "catalogue",
                table: "Courses",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            // Pre-publish legacy courses were published by definition.
            migrationBuilder.Sql(
                """
                UPDATE catalogue."Courses" SET "HasEverBeenPublished" = TRUE WHERE "Status" IN (2, 3);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasEverBeenPublished",
                schema: "catalogue",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "ReturnedReason",
                schema: "catalogue",
                table: "Courses");

            // Best-effort reverse remap; Archived courses collapse into Published
            // because the legacy model has no Archived status.
            migrationBuilder.Sql(
                """
                UPDATE catalogue."Courses" SET "Status" = 1 WHERE "Status" = 2;
                UPDATE catalogue."Courses" SET "Status" = 2 WHERE "Status" = 3;
                """);
        }
    }
}
