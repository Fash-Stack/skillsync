using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkillSync.Catalogue.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class AddRealMuxVideoIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Old column held a Guid hashed from the provider id. Real Mux
            // ids are strings, so the column is replaced (dev data only).
            migrationBuilder.DropColumn(
                name: "VideoAssetId",
                schema: "catalogue",
                table: "Lessons");

            migrationBuilder.AddColumn<string>(
                name: "VideoAssetId",
                schema: "catalogue",
                table: "Lessons",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VideoPlaybackId",
                schema: "catalogue",
                table: "Lessons",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VideoUploadId",
                schema: "catalogue",
                table: "Lessons",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VideoAssetId",
                schema: "catalogue",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "VideoPlaybackId",
                schema: "catalogue",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "VideoUploadId",
                schema: "catalogue",
                table: "Lessons");

            migrationBuilder.AddColumn<System.Guid>(
                name: "VideoAssetId",
                schema: "catalogue",
                table: "Lessons",
                type: "uuid",
                nullable: false,
                defaultValue: new System.Guid("00000000-0000-0000-0000-000000000000"));
        }
    }
}
