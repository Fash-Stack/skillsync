using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkillSync.Catalogue.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class AddLessonVideoStatusChangedAtUtc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "VideoStatusChangedAtUtc",
                schema: "catalogue",
                table: "Lessons",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VideoStatusChangedAtUtc",
                schema: "catalogue",
                table: "Lessons");
        }
    }
}
