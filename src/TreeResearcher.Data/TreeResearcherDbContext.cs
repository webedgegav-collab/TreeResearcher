using Microsoft.EntityFrameworkCore;
using TreeResearcher.Domain.Models;

namespace TreeResearcher.Data;

public class TreeResearcherDbContext(DbContextOptions<TreeResearcherDbContext> options) : DbContext(options)
{
    public DbSet<Person> Persons => Set<Person>();
    public DbSet<PersonFact> PersonFacts => Set<PersonFact>();
    public DbSet<Source> Sources => Set<Source>();
    public DbSet<ProvenanceLink> ProvenanceLinks => Set<ProvenanceLink>();
    public DbSet<PersonRelationship> PersonRelationships => Set<PersonRelationship>();
    public DbSet<SuggestionCandidate> SuggestionCandidates => Set<SuggestionCandidate>();
    public DbSet<SearchJob> SearchJobs => Set<SearchJob>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Person>(e =>
        {
            e.HasKey(p => p.Id);
            e.HasIndex(p => p.FamilySearchId).IsUnique().HasFilter("[FamilySearchId] IS NOT NULL");
            e.HasIndex(p => p.WikiTreeId).IsUnique().HasFilter("[WikiTreeId] IS NOT NULL");
            e.Property(p => p.FullName).HasMaxLength(500).IsRequired();
            e.Property(p => p.FamilySearchId).HasMaxLength(20);
            e.Property(p => p.WikiTreeId).HasMaxLength(50);
            e.Property(p => p.GivenName).HasMaxLength(250);
            e.Property(p => p.Surname).HasMaxLength(250);
            e.Property(p => p.BirthDate).HasMaxLength(100);
            e.Property(p => p.BirthPlace).HasMaxLength(500);
            e.Property(p => p.DeathDate).HasMaxLength(100);
            e.Property(p => p.DeathPlace).HasMaxLength(500);
        });

        modelBuilder.Entity<PersonFact>(e =>
        {
            e.HasKey(f => f.Id);
            e.HasOne(f => f.Person).WithMany(p => p.Facts).HasForeignKey(f => f.PersonId).OnDelete(DeleteBehavior.Cascade);
            e.Property(f => f.Value).HasMaxLength(1000);
            e.Property(f => f.Date).HasMaxLength(100);
            e.Property(f => f.DateFormal).HasMaxLength(100);
            e.Property(f => f.Place).HasMaxLength(500);
            e.Property(f => f.ConfidenceExplanation).HasMaxLength(2000);
            e.HasIndex(f => f.PersonId);
        });

        modelBuilder.Entity<Source>(e =>
        {
            e.HasKey(s => s.Id);
            e.HasIndex(s => new { s.ExternalId, s.SourceType }).HasFilter("[ExternalId] IS NOT NULL");
            e.Property(s => s.ExternalId).HasMaxLength(500);
            e.Property(s => s.Title).HasMaxLength(1000).IsRequired();
            e.Property(s => s.Url).HasMaxLength(2000);
            e.Property(s => s.Publisher).HasMaxLength(500);
            e.Property(s => s.PublishedDate).HasMaxLength(100);
            e.Property(s => s.RawData).HasColumnType("nvarchar(max)");
        });

        modelBuilder.Entity<ProvenanceLink>(e =>
        {
            e.HasKey(pl => pl.Id);
            e.HasOne(pl => pl.Fact).WithMany(f => f.ProvenanceLinks).HasForeignKey(pl => pl.FactId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(pl => pl.Source).WithMany(s => s.ProvenanceLinks).HasForeignKey(pl => pl.SourceId).OnDelete(DeleteBehavior.Restrict);
            e.Property(pl => pl.Notes).HasMaxLength(2000);
            e.HasIndex(pl => pl.FactId);
            e.HasIndex(pl => pl.SourceId);
        });

        modelBuilder.Entity<PersonRelationship>(e =>
        {
            e.HasKey(r => r.Id);
            e.HasOne(r => r.Person).WithMany(p => p.RelationshipsAsSubject).HasForeignKey(r => r.PersonId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.RelatedPerson).WithMany(p => p.RelationshipsAsObject).HasForeignKey(r => r.RelatedPersonId).OnDelete(DeleteBehavior.Restrict);
            e.Property(r => r.FamilySearchRelationshipId).HasMaxLength(100);
            e.HasIndex(r => r.PersonId);
            e.HasIndex(r => r.RelatedPersonId);
        });

        modelBuilder.Entity<SuggestionCandidate>(e =>
        {
            e.HasKey(s => s.Id);
            e.HasOne(s => s.Person).WithMany(p => p.Suggestions).HasForeignKey(s => s.PersonId).OnDelete(DeleteBehavior.Cascade);
            e.Property(s => s.ExternalId).HasMaxLength(500).IsRequired();
            e.Property(s => s.ExternalSource).HasMaxLength(100).IsRequired();
            e.Property(s => s.SuggestedName).HasMaxLength(500).IsRequired();
            e.Property(s => s.Evidence).HasColumnType("nvarchar(max)");
            e.Property(s => s.BirthDate).HasMaxLength(100);
            e.Property(s => s.BirthPlace).HasMaxLength(500);
            e.Property(s => s.WikiTreeId).HasMaxLength(100);
            e.HasIndex(s => s.PersonId);
        });

        modelBuilder.Entity<SearchJob>(e =>
        {
            e.HasKey(j => j.Id);
            e.Property(j => j.FamilySearchPersonId).HasMaxLength(20).IsRequired(false);
            e.Property(j => j.WikiTreeId).HasMaxLength(50);
            e.Property(j => j.IdentifierType).HasMaxLength(20).IsRequired();
            e.Property(j => j.ProgressMessage).HasMaxLength(1000);
            e.Property(j => j.ErrorMessage).HasMaxLength(4000);
            e.Property(j => j.FamilySearchAccessToken).HasMaxLength(4000);
            e.HasOne(j => j.ResultPerson).WithMany(p => p.SearchJobs).HasForeignKey(j => j.ResultPersonId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(j => j.Status);
            e.HasIndex(j => j.CreatedAt);
        });
    }
}
