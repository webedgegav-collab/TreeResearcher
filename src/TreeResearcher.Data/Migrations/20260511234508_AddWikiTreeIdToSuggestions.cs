using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TreeResearcher.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWikiTreeIdToSuggestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WikiTreeId",
                table: "SuggestionCandidates",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WikiTreeId",
                table: "SuggestionCandidates");
        }
    }
}
