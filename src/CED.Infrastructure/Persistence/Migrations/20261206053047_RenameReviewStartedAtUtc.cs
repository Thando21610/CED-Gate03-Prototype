using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CED.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RenameReviewStartedAtUtc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ReviewedAtUtc",
                table: "EnergySubmissions",
                newName: "ReviewStartedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ReviewStartedAtUtc",
                table: "EnergySubmissions",
                newName: "ReviewedAtUtc");
        }
    }
}
