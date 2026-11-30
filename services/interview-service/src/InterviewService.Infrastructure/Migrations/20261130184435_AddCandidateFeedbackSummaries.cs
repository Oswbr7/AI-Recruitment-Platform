using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCandidateFeedbackSummaries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CandidateFeedbackSummaries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CandidateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Summary = table.Column<string>(type: "text", nullable: false),
                    Strengths = table.Column<string>(type: "text", nullable: false),
                    Concerns = table.Column<string>(type: "text", nullable: false),
                    OverallRecommendation = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FeedbackCount = table.Column<int>(type: "integer", nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CandidateFeedbackSummaries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CandidateFeedbackSummaries_CandidateId",
                table: "CandidateFeedbackSummaries",
                column: "CandidateId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CandidateFeedbackSummaries");
        }
    }
}
