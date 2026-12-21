using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prode.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTournamentTopScorers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TopScorerName",
                table: "Tournaments");

            migrationBuilder.CreateTable(
                name: "TournamentTopScorers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TournamentId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TournamentTopScorers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TournamentTopScorers_Tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "Tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TournamentTopScorers_TournamentId",
                table: "TournamentTopScorers",
                column: "TournamentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TournamentTopScorers");

            migrationBuilder.AddColumn<string>(
                name: "TopScorerName",
                table: "Tournaments",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }
    }
}
