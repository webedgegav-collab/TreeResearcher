using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TreeResearcher.Data.Migrations
{
    [DbContext(typeof(TreeResearcherDbContext))]
    [Migration("20250410000001_InitialCreate")]
    public partial class InitialCreate : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Persons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FamilySearchId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    FullName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    GivenName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Surname = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Gender = table.Column<int>(type: "int", nullable: false),
                    BirthDate = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BirthPlace = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DeathDate = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DeathPlace = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OverallConfidenceScore = table.Column<double>(type: "float", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Persons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Sources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Publisher = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PublishedDate = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TrustLevel = table.Column<double>(type: "float", nullable: false),
                    RawData = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sources", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PersonFacts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FactType = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Date = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DateFormal = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Place = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ConfidenceScore = table.Column<double>(type: "float", nullable: false),
                    ConfidenceExplanation = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonFacts", x => x.Id);
                    table.ForeignKey(name: "FK_PersonFacts_Persons_PersonId", column: x => x.PersonId,
                        principalTable: "Persons", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PersonRelationships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelatedPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelationshipType = table.Column<int>(type: "int", nullable: false),
                    ConfidenceScore = table.Column<double>(type: "float", nullable: false),
                    FamilySearchRelationshipId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonRelationships", x => x.Id);
                    table.ForeignKey(name: "FK_PersonRelationships_Persons_PersonId", column: x => x.PersonId,
                        principalTable: "Persons", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(name: "FK_PersonRelationships_Persons_RelatedPersonId", column: x => x.RelatedPersonId,
                        principalTable: "Persons", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SuggestionCandidates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ExternalSource = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SuggestedName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SuggestedRelationshipType = table.Column<int>(type: "int", nullable: false),
                    ConfidenceScore = table.Column<double>(type: "float", nullable: false),
                    Evidence = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BirthDate = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BirthPlace = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsReviewed = table.Column<bool>(type: "bit", nullable: false),
                    IsAccepted = table.Column<bool>(type: "bit", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuggestionCandidates", x => x.Id);
                    table.ForeignKey(name: "FK_SuggestionCandidates_Persons_PersonId", column: x => x.PersonId,
                        principalTable: "Persons", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SearchJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FamilySearchPersonId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ProgressPercent = table.Column<int>(type: "int", nullable: false),
                    ProgressMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ResultPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    FamilySearchAccessToken = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchJobs", x => x.Id);
                    table.ForeignKey(name: "FK_SearchJobs_Persons_ResultPersonId", column: x => x.ResultPersonId,
                        principalTable: "Persons", principalColumn: "Id", onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ProvenanceLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConfidenceScore = table.Column<double>(type: "float", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProvenanceLinks", x => x.Id);
                    table.ForeignKey(name: "FK_ProvenanceLinks_PersonFacts_FactId", column: x => x.FactId,
                        principalTable: "PersonFacts", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(name: "FK_ProvenanceLinks_Sources_SourceId", column: x => x.SourceId,
                        principalTable: "Sources", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                });

            // Indexes
            migrationBuilder.CreateIndex(name: "IX_Persons_FamilySearchId", table: "Persons", column: "FamilySearchId", unique: true, filter: "[FamilySearchId] IS NOT NULL");
            migrationBuilder.CreateIndex(name: "IX_PersonFacts_PersonId", table: "PersonFacts", column: "PersonId");
            migrationBuilder.CreateIndex(name: "IX_Sources_ExternalId_SourceType", table: "Sources", columns: ["ExternalId", "SourceType"], filter: "[ExternalId] IS NOT NULL");
            migrationBuilder.CreateIndex(name: "IX_ProvenanceLinks_FactId", table: "ProvenanceLinks", column: "FactId");
            migrationBuilder.CreateIndex(name: "IX_ProvenanceLinks_SourceId", table: "ProvenanceLinks", column: "SourceId");
            migrationBuilder.CreateIndex(name: "IX_PersonRelationships_PersonId", table: "PersonRelationships", column: "PersonId");
            migrationBuilder.CreateIndex(name: "IX_PersonRelationships_RelatedPersonId", table: "PersonRelationships", column: "RelatedPersonId");
            migrationBuilder.CreateIndex(name: "IX_SuggestionCandidates_PersonId", table: "SuggestionCandidates", column: "PersonId");
            migrationBuilder.CreateIndex(name: "IX_SearchJobs_Status", table: "SearchJobs", column: "Status");
            migrationBuilder.CreateIndex(name: "IX_SearchJobs_CreatedAt", table: "SearchJobs", column: "CreatedAt");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ProvenanceLinks");
            migrationBuilder.DropTable(name: "PersonFacts");
            migrationBuilder.DropTable(name: "Sources");
            migrationBuilder.DropTable(name: "PersonRelationships");
            migrationBuilder.DropTable(name: "SuggestionCandidates");
            migrationBuilder.DropTable(name: "SearchJobs");
            migrationBuilder.DropTable(name: "Persons");
        }
    }
}
