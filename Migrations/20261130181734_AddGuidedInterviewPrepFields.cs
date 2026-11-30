using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHuntHQ.Migrations
{
    /// <inheritdoc />
    public partial class AddGuidedInterviewPrepFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GapBridgesNotes",
                table: "JobApplications",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NoLiveAiPolicy",
                table: "JobApplications",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GapBridgesNotes",
                table: "JobApplications");

            migrationBuilder.DropColumn(
                name: "NoLiveAiPolicy",
                table: "JobApplications");
        }
    }
}
