using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobHuntHQ.Migrations
{
    /// <inheritdoc />
    public partial class AddInterviewRecordings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InterviewRecordings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    JobApplicationId = table.Column<int>(type: "int", nullable: false),
                    InterviewRoundId = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    BlobName = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ConsentAcceptedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConsentTextVersion = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InterviewRecordings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InterviewRecordings_InterviewRounds_InterviewRoundId",
                        column: x => x.InterviewRoundId,
                        principalTable: "InterviewRounds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InterviewRecordings_JobApplications_JobApplicationId",
                        column: x => x.JobApplicationId,
                        principalTable: "JobApplications",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_InterviewRecordings_InterviewRoundId",
                table: "InterviewRecordings",
                column: "InterviewRoundId");

            migrationBuilder.CreateIndex(
                name: "IX_InterviewRecordings_JobApplicationId_InterviewRoundId",
                table: "InterviewRecordings",
                columns: new[] { "JobApplicationId", "InterviewRoundId" });

            migrationBuilder.CreateIndex(
                name: "IX_InterviewRecordings_UserId",
                table: "InterviewRecordings",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InterviewRecordings");
        }
    }
}
