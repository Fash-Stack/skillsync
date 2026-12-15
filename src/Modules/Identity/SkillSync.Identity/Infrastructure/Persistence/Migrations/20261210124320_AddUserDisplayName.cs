using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkillSync.Identity.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class AddUserDisplayName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DisplayName",
                schema: "identity",
                table: "AspNetUsers",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            // Existing accounts get a safe, non-empty default before the
            // column becomes required for new users.
            migrationBuilder.Sql(
                """
                UPDATE identity."AspNetUsers"
                SET "DisplayName" = 'SkillSync User'
                WHERE "DisplayName" IS NULL;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "DisplayName",
                schema: "identity",
                table: "AspNetUsers",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DisplayName",
                schema: "identity",
                table: "AspNetUsers");
        }
    }
}
