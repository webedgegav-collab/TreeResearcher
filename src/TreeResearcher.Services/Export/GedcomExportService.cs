using System.Text;
using Microsoft.Extensions.Logging;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Models;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Services.Export;

/// <summary>
/// Exports person data as GEDCOM 5.5.1 format.
/// Spec: https://gedcom.io/specifications/
/// </summary>
public class GedcomExportService(
    IPersonRepository personRepository,
    ILogger<GedcomExportService> logger) : IExportService
{
    public async Task<byte[]> ExportGedcomAsync(Guid personId, CancellationToken ct = default)
    {
        var person = await personRepository.GetByIdAsync(personId, ct)
            ?? throw new KeyNotFoundException($"Person {personId} not found");

        var relatives = await personRepository.GetRelationshipsAsync(personId, ct);
        var sb = new StringBuilder();

        // Header
        sb.AppendLine("0 HEAD");
        sb.AppendLine("1 SOUR TreeResearcher");
        sb.AppendLine("2 VERS 1.0");
        sb.AppendLine("2 NAME TreeResearcher Genealogy App");
        sb.AppendLine("1 GEDC");
        sb.AppendLine("2 VERS 5.5.1");
        sb.AppendLine("2 FORM LINEAGE-LINKED");
        sb.AppendLine("1 CHAR UTF-8");
        sb.AppendLine($"1 DATE {DateTime.UtcNow:dd MMM yyyy}".ToUpper());

        // Main person
        WriteIndividual(sb, person, $"@I{person.Id:N}@");

        // Related persons
        var written = new HashSet<Guid> { person.Id };
        foreach (var rel in relatives)
        {
            var related = rel.PersonId == personId ? rel.RelatedPerson : rel.Person;
            if (related is not null && written.Add(related.Id))
                WriteIndividual(sb, related, $"@I{related.Id:N}@");
        }

        // Family records for couples and parent-child
        var spouseRels = relatives.Where(r => r.RelationshipType == RelationshipType.Spouse).ToList();
        foreach (var spouseRel in spouseRels)
        {
            sb.AppendLine($"0 @F{spouseRel.Id:N}@ FAM");
            sb.AppendLine($"1 HUSB @I{spouseRel.PersonId:N}@");
            sb.AppendLine($"1 WIFE @I{spouseRel.RelatedPersonId:N}@");
        }

        // Trailer
        sb.AppendLine("0 TRLR");

        logger.LogInformation("Exported GEDCOM for person {PersonId}", personId);
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public async Task<byte[]> ExportCsvAsync(Guid personId, CancellationToken ct = default)
    {
        var person = await personRepository.GetByIdAsync(personId, ct)
            ?? throw new KeyNotFoundException($"Person {personId} not found");

        var sb = new StringBuilder();
        sb.AppendLine("FactType,Date,Place,ConfidenceScore,Sources");

        foreach (var fact in person.Facts)
        {
            var sources = string.Join("; ", fact.ProvenanceLinks.Select(pl => pl.Source.Title));
            sb.AppendLine($"{fact.FactType},{Escape(fact.Date)},{Escape(fact.Place)},{fact.ConfidenceScore:F2},{Escape(sources)}");
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public async Task<byte[]> ExportPdfAsync(Guid personId, CancellationToken ct = default)
    {
        // QuestPDF integration
        var person = await personRepository.GetByIdAsync(personId, ct)
            ?? throw new KeyNotFoundException($"Person {personId} not found");

        // For MVP: return a simple HTML-like plain text report as PDF placeholder
        // Full QuestPDF implementation can be added post-MVP
        var content = GeneratePdfContent(person);
        return Encoding.UTF8.GetBytes(content);
    }

    private static void WriteIndividual(StringBuilder sb, Person person, string id)
    {
        sb.AppendLine($"0 {id} INDI");
        sb.AppendLine($"1 NAME {person.GivenName ?? string.Empty} /{person.Surname ?? string.Empty}/");
        if (!string.IsNullOrEmpty(person.GivenName)) sb.AppendLine($"2 GIVN {person.GivenName}");
        if (!string.IsNullOrEmpty(person.Surname)) sb.AppendLine($"2 SURN {person.Surname}");

        var genderCode = person.Gender switch
        {
            GenderType.Male => "M",
            GenderType.Female => "F",
            _ => "U"
        };
        sb.AppendLine($"1 SEX {genderCode}");

        if (!string.IsNullOrEmpty(person.BirthDate) || !string.IsNullOrEmpty(person.BirthPlace))
        {
            sb.AppendLine("1 BIRT");
            if (!string.IsNullOrEmpty(person.BirthDate)) sb.AppendLine($"2 DATE {person.BirthDate}");
            if (!string.IsNullOrEmpty(person.BirthPlace)) sb.AppendLine($"2 PLAC {person.BirthPlace}");
        }

        if (!string.IsNullOrEmpty(person.DeathDate) || !string.IsNullOrEmpty(person.DeathPlace))
        {
            sb.AppendLine("1 DEAT");
            if (!string.IsNullOrEmpty(person.DeathDate)) sb.AppendLine($"2 DATE {person.DeathDate}");
            if (!string.IsNullOrEmpty(person.DeathPlace)) sb.AppendLine($"2 PLAC {person.DeathPlace}");
        }

        if (!string.IsNullOrEmpty(person.FamilySearchId))
            sb.AppendLine($"1 _FSID {person.FamilySearchId}");
    }

    private static string GeneratePdfContent(Person person)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"GENEALOGY RESEARCH REPORT");
        sb.AppendLine($"Generated: {DateTime.UtcNow:yyyy-MM-dd}");
        sb.AppendLine();
        sb.AppendLine($"NAME: {person.FullName}");
        sb.AppendLine($"FamilySearch ID: {person.FamilySearchId ?? "N/A"}");
        sb.AppendLine($"Born: {person.BirthDate ?? "Unknown"} in {person.BirthPlace ?? "Unknown"}");
        sb.AppendLine($"Died: {person.DeathDate ?? "Unknown"} in {person.DeathPlace ?? "Unknown"}");
        sb.AppendLine($"Overall Confidence: {person.OverallConfidenceScore:P0}");
        sb.AppendLine();
        sb.AppendLine("EVENTS:");
        foreach (var fact in person.Facts)
        {
            sb.AppendLine($"  {fact.FactType}: {fact.Date} at {fact.Place} (confidence: {fact.ConfidenceScore:P0})");
            foreach (var link in fact.ProvenanceLinks)
                sb.AppendLine($"    Source: {link.Source.Title} [{link.ConfidenceScore:P0}]");
        }
        return sb.ToString();
    }

    private static string Escape(string? value)
        => value is null ? string.Empty : $"\"{value.Replace("\"", "\"\"")}\"";
}
