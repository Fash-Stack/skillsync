using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkillSync.Catalogue.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class AddLessonVideoColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "VideoAssetId",
                schema: "catalogue",
                table: "Lessons",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "VideoLengthSeconds",
                schema: "catalogue",
                table: "Lessons",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "VideoSizeBytes",
                schema: "catalogue",
                table: "Lessons",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VideoStatus",
                schema: "catalogue",
                table: "Lessons",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VideoAssetId",
                schema: "catalogue",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "VideoLengthSeconds",
                schema: "catalogue",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "VideoSizeBytes",
                schema: "catalogue",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "VideoStatus",
                schema: "catalogue",
                table: "Lessons");
        }
    }
}
