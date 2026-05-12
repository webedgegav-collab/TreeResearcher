using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TreeResearcher.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWikiTreeIdentifiers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "FamilySearchPersonId",
                table: "SearchJobs",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<string>(
                name: "IdentifierType",
                table: "SearchJobs",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "WikiTreeId",
                table: "SearchJobs",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WikiTreeId",
                table: "Persons",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            // Conditional: PersonRelationships may already exist if the DB was seeded via EnsureCreatedAsync
            migrationBuilder.Sql(@"
                IF OBJECT_ID(N'[dbo].[PersonRelationships]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [PersonRelationships] (
                        [Id] uniqueidentifier NOT NULL,
                        [PersonId] uniqueidentifier NOT NULL,
                        [RelatedPersonId] uniqueidentifier NOT NULL,
                        [RelationshipType] int NOT NULL,
                        [ConfidenceScore] float NOT NULL,
                        [FamilySearchRelationshipId] nvarchar(100) NULL,
                        [CreatedAt] datetime2 NOT NULL,
                        CONSTRAINT [PK_PersonRelationships] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_PersonRelationships_Persons_PersonId] FOREIGN KEY ([PersonId])
                            REFERENCES [Persons] ([Id]) ON DELETE CASCADE,
                        CONSTRAINT [FK_PersonRelationships_Persons_RelatedPersonId] FOREIGN KEY ([RelatedPersonId])
                            REFERENCES [Persons] ([Id]) ON DELETE NO ACTION
                    );
                    CREATE INDEX [IX_PersonRelationships_PersonId] ON [PersonRelationships] ([PersonId]);
                    CREATE INDEX [IX_PersonRelationships_RelatedPersonId] ON [PersonRelationships] ([RelatedPersonId]);
                END");

            migrationBuilder.Sql(@"
                IF OBJECT_ID(N'[dbo].[SuggestionCandidates]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [SuggestionCandidates] (
                        [Id] uniqueidentifier NOT NULL,
                        [PersonId] uniqueidentifier NOT NULL,
                        [ExternalId] nvarchar(500) NOT NULL,
                        [ExternalSource] nvarchar(100) NOT NULL,
                        [SuggestedName] nvarchar(500) NOT NULL,
                        [SuggestedRelationshipType] int NOT NULL,
                        [ConfidenceScore] float NOT NULL,
                        [Evidence] nvarchar(max) NULL,
                        [BirthDate] nvarchar(100) NULL,
                        [BirthPlace] nvarchar(500) NULL,
                        [IsReviewed] bit NOT NULL,
                        [IsAccepted] bit NULL,
                        [CreatedAt] datetime2 NOT NULL,
                        CONSTRAINT [PK_SuggestionCandidates] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_SuggestionCandidates_Persons_PersonId] FOREIGN KEY ([PersonId])
                            REFERENCES [Persons] ([Id]) ON DELETE CASCADE
                    );
                    CREATE INDEX [IX_SuggestionCandidates_PersonId] ON [SuggestionCandidates] ([PersonId]);
                END");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SearchJobs_ResultPersonId' AND object_id = OBJECT_ID(N'[dbo].[SearchJobs]'))
                    CREATE INDEX [IX_SearchJobs_ResultPersonId] ON [SearchJobs] ([ResultPersonId]);");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Persons_WikiTreeId' AND object_id = OBJECT_ID(N'[dbo].[Persons]'))
                    CREATE UNIQUE INDEX [IX_Persons_WikiTreeId] ON [Persons] ([WikiTreeId]) WHERE [WikiTreeId] IS NOT NULL;");

            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_SearchJobs_Persons_ResultPersonId')
                    ALTER TABLE [SearchJobs] ADD CONSTRAINT [FK_SearchJobs_Persons_ResultPersonId]
                        FOREIGN KEY ([ResultPersonId]) REFERENCES [Persons] ([Id]) ON DELETE SET NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_SearchJobs_Persons_ResultPersonId') ALTER TABLE [SearchJobs] DROP CONSTRAINT [FK_SearchJobs_Persons_ResultPersonId];");
            migrationBuilder.Sql(@"IF OBJECT_ID(N'[dbo].[PersonRelationships]', N'U') IS NOT NULL DROP TABLE [PersonRelationships];");
            migrationBuilder.Sql(@"IF OBJECT_ID(N'[dbo].[SuggestionCandidates]', N'U') IS NOT NULL DROP TABLE [SuggestionCandidates];");
            migrationBuilder.Sql(@"IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SearchJobs_ResultPersonId' AND object_id = OBJECT_ID(N'[dbo].[SearchJobs]')) DROP INDEX [IX_SearchJobs_ResultPersonId] ON [SearchJobs];");
            migrationBuilder.Sql(@"IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Persons_WikiTreeId' AND object_id = OBJECT_ID(N'[dbo].[Persons]')) DROP INDEX [IX_Persons_WikiTreeId] ON [Persons];");

            migrationBuilder.DropColumn(name: "IdentifierType", table: "SearchJobs");
            migrationBuilder.DropColumn(name: "WikiTreeId", table: "SearchJobs");
            migrationBuilder.DropColumn(name: "WikiTreeId", table: "Persons");

            migrationBuilder.AlterColumn<string>(
                name: "FamilySearchPersonId",
                table: "SearchJobs",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);
        }
    }
}
