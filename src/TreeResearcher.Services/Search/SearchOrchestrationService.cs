using Microsoft.Extensions.Logging;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Models;
using TreeResearcher.Domain.Services;
using TreeResearcher.Services.IdentityResolution;

namespace TreeResearcher.Services.Search;

/// <summary>
/// Orchestrates the full research pipeline for a FamilySearch or WikiTree person:
/// 1. Fetch from FamilySearch or WikiTree API
/// 2. Search external free sources (Wikidata, Chronicling America, National Archives)
/// 3. Score candidates with identity resolution
/// 4. Persist results and suggestions
/// </summary>
public class SearchOrchestrationService(
    IFamilySearchService familySearchService,
    IWikiTreeService wikiTreeService,
    IEnumerable<IExternalSourceService> externalSources,
    IIdentityResolutionService identityResolution,
    IPersonRepository personRepository,
    ISearchJobRepository jobRepository,
    ISourceRepository sourceRepository,
    ILogger<SearchOrchestrationService> logger) : ISearchOrchestrationService
{
    public async Task<Guid> StartSearchAsync(string familySearchPersonId, string accessToken, CancellationToken ct = default)
    {
        var job = new SearchJob
        {
            FamilySearchPersonId = familySearchPersonId,
            FamilySearchAccessToken = accessToken,
            IdentifierType = "FamilySearch",
            Status = SearchJobStatus.Pending,
            ProgressPercent = 0,
            ProgressMessage = "Job queued"
        };

        await jobRepository.CreateAsync(job, ct);
        logger.LogInformation("Created search job {JobId} for FS person {PersonId}", job.Id, familySearchPersonId);
        return job.Id;
    }

    public async Task<Guid> StartWikiTreeSearchAsync(string wikiTreeId, string? familySearchAccessToken = null, CancellationToken ct = default)
    {
        var job = new SearchJob
        {
            WikiTreeId = wikiTreeId,
            IdentifierType = "WikiTree",
            FamilySearchAccessToken = familySearchAccessToken,
            Status = SearchJobStatus.Pending,
            ProgressPercent = 0,
            ProgressMessage = "Job queued"
        };

        await jobRepository.CreateAsync(job, ct);
        logger.LogInformation("Created search job {JobId} for WikiTree person {WikiTreeId}", job.Id, wikiTreeId);
        return job.Id;
    }

    public async Task ExecuteSearchAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await jobRepository.GetByIdAsync(jobId, ct)
            ?? throw new KeyNotFoundException($"Job {jobId} not found");

        // Prevent duplicate concurrent executions
        if (job.Status != SearchJobStatus.Pending)
        {
            logger.LogInformation("Job {JobId} already in {Status} state, skipping", jobId, job.Status);
            return;
        }

        job.Status = SearchJobStatus.Running;
        await jobRepository.UpdateAsync(job, ct);

        try
        {
            Person person;
            IReadOnlyList<FamilySearchRelationship> fsRelationships = [];
            WikiTreePersonData? wtData = null;

            if (job.IdentifierType == "WikiTree")
            {
                await Progress(job, 5, $"Connecting to WikiTree for {job.WikiTreeId}...", ct);

                wtData = await wikiTreeService.GetPersonAsync(job.WikiTreeId!, ct)
                    ?? throw new InvalidOperationException($"WikiTree person {job.WikiTreeId} was not found or is set to private.");

                await Progress(job, 30, $"Found {wtData.FullName} on WikiTree — {wtData.Relatives.Count} family members. Saving record...", ct);
                person = await BuildPersonFromWikiTreeAsync(wtData, ct);
            }
            else
            {
                await Progress(job, 5, "Connecting to FamilySearch...", ct);

                var fsData = await familySearchService.GetPersonAsync(
                    job.FamilySearchPersonId!, job.FamilySearchAccessToken!, ct);

                await Progress(job, 15, $"Found {fsData.FullName} in FamilySearch. Fetching relationships...", ct);
                fsRelationships = await familySearchService.GetRelationshipsAsync(
                    job.FamilySearchPersonId!, job.FamilySearchAccessToken!, ct);

                await Progress(job, 25, $"Fetching source citations for {fsData.FullName} from FamilySearch...", ct);
                var sources = await familySearchService.GetSourcesAsync(
                    job.FamilySearchPersonId!, job.FamilySearchAccessToken!, ct);

                await Progress(job, 33, $"Saving FamilySearch data for {fsData.FullName}...", ct);
                person = await BuildPersonAsync(fsData, sources, ct);
            }

            // Run external sources (both paths)
            await RunExternalSourcesAsync(job, person, ct);

            if (job.IdentifierType == "WikiTree" && wtData!.Relatives.Count > 0)
            {
                await Progress(job, 85, $"Building WikiTree family connections for {person.FullName}...", ct);
                await PersistWikiTreeRelationshipsAsync(wtData.Relatives, person, ct);
            }

            if (job.IdentifierType == "WikiTree" && !string.IsNullOrEmpty(job.FamilySearchAccessToken))
            {
                await Progress(job, 88, $"Searching FamilySearch for a matching record for {person.FullName}...", ct);
                await MergeWithFamilySearchAsync(person, job.FamilySearchAccessToken, ct);
            }

            if (job.IdentifierType != "WikiTree" && fsRelationships.Count > 0)
            {
                await Progress(job, 85, $"Building family tree connections for {person.FullName}...", ct);
                await PersistRelationshipsAsync(fsRelationships, person, job.FamilySearchAccessToken!, ct);
            }

            await Progress(job, 93, "Calculating confidence scores...", ct);
            person.OverallConfidenceScore = CalculateOverallConfidence(person);
            await personRepository.UpdateAsync(person, ct);

            job.Status = SearchJobStatus.Completed;
            job.ResultPersonId = person.Id;
            job.ProgressPercent = 100;
            job.ProgressMessage = $"Research complete — {person.FullName}.";
            job.CompletedAt = DateTime.UtcNow;
            await jobRepository.UpdateAsync(job, ct);

            logger.LogInformation("Search job {JobId} completed. Person {PersonId}", jobId, person.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Search job {JobId} failed", jobId);
            job.Status = SearchJobStatus.Failed;
            job.ErrorMessage = ex.Message;
            job.CompletedAt = DateTime.UtcNow;
            await jobRepository.UpdateAsync(job, ct);
            throw;
        }
    }

    private async Task Progress(SearchJob job, int percent, string message, CancellationToken ct)
    {
        job.ProgressPercent = percent;
        job.ProgressMessage = message;
        await jobRepository.UpdateAsync(job, ct);
    }

    private static string FriendlySourceName(string sourceName) => sourceName switch
    {
        "Wikidata" => "Wikidata",
        "ChroniclingAmerica" => "Chronicling America newspaper archives",
        "NationalArchives" => "US National Archives",
        "NationalArchivesUk" => "UK National Archives",
        "IrishGenealogy" => "Irish genealogy records",
        "FindMyPast" => "FindMyPast",
        _ => sourceName
    };

    private async Task<Person> BuildPersonAsync(
        FamilySearchPersonData fsData,
        IReadOnlyList<FamilySearchSource> fsSources,
        CancellationToken ct)
    {
        // Reuse existing person record if already fetched
        var existing = await personRepository.GetByFamilySearchIdAsync(fsData.Id, ct);
        if (existing is not null)
        {
            // Enrich existing facts with source provenance if we have sources and none are linked yet
            if (fsSources.Count > 0)
            {
                var factsWithProvenance = await personRepository.GetFactsAsync(existing.Id, ct);
                foreach (var fact in factsWithProvenance.Where(f => !f.ProvenanceLinks.Any()))
                {
                    foreach (var fsSource in fsSources.Take(3))
                    {
                        var source = await GetOrCreateSourceAsync(fsSource, ct);
                        await sourceRepository.AddProvenanceLinkAsync(new ProvenanceLink
                        {
                            FactId = fact.Id,
                            SourceId = source.Id,
                            ConfidenceScore = 0.85,
                            Notes = $"FamilySearch source: {fsSource.Citation ?? fsSource.Title}"
                        }, ct);
                    }
                }
            }
            return existing;
        }

        var person = new Person
        {
            FamilySearchId = fsData.Id,
            FullName = fsData.FullName,
            GivenName = fsData.GivenName,
            Surname = fsData.Surname,
            Gender = fsData.Gender,
            BirthDate = fsData.BirthDate,
            BirthPlace = fsData.BirthPlace,
            DeathDate = fsData.DeathDate,
            DeathPlace = fsData.DeathPlace
        };

        await personRepository.CreateAsync(person, ct);

        // Persist facts with provenance
        foreach (var fsFact in fsData.Facts)
        {
            var factType = MapFactType(fsFact.Type);
            var fact = new PersonFact
            {
                PersonId = person.Id,
                FactType = factType,
                Date = fsFact.Date,
                DateFormal = fsFact.DateFormal,
                Place = fsFact.Place,
                Value = fsFact.Value,
                ConfidenceScore = 0.85 // FamilySearch facts start at 85% confidence
            };
            await personRepository.AddFactAsync(fact, ct);

            // Link to FamilySearch as source
            foreach (var fsSource in fsSources.Take(3))
            {
                var source = await GetOrCreateSourceAsync(fsSource, ct);
                var link = new ProvenanceLink
                {
                    FactId = fact.Id,
                    SourceId = source.Id,
                    ConfidenceScore = 0.85,
                    Notes = $"FamilySearch source: {fsSource.Citation ?? fsSource.Title}"
                };
                await sourceRepository.AddProvenanceLinkAsync(link, ct);
            }
        }

        return person;
    }

    private async Task<Source> GetOrCreateSourceAsync(FamilySearchSource fsSource, CancellationToken ct)
    {
        var existing = fsSource.Id is not null
            ? await sourceRepository.GetByExternalIdAsync(fsSource.Id, SourceType.FamilySearchRecord, ct)
            : null;

        if (existing is not null) return existing;

        var source = new Source
        {
            ExternalId = fsSource.Id,
            SourceType = SourceType.FamilySearchRecord,
            Title = fsSource.Title,
            Url = fsSource.Url,
            TrustLevel = 0.80
        };
        return await sourceRepository.CreateAsync(source, ct);
    }

    private async Task PersistRelationshipsAsync(
        IReadOnlyList<FamilySearchRelationship> relationships,
        Person person,
        string accessToken,
        CancellationToken ct)
    {
        // Clear any relationships from a previous run before re-persisting
        await personRepository.DeleteRelationshipsAsync(person.Id, ct);

        var seenRelatedIds = new HashSet<Guid>();

        foreach (var rel in relationships.Take(50)) // cap to avoid runaway
        {
            var relatedFsId = rel.Person1Id == person.FamilySearchId ? rel.Person2Id : rel.Person1Id;
            if (string.IsNullOrEmpty(relatedFsId)) continue;

            var relatedPerson = await personRepository.GetByFamilySearchIdAsync(relatedFsId, ct);
            if (relatedPerson is null)
            {
                try
                {
                    var relatedData = await familySearchService.GetPersonAsync(relatedFsId, accessToken, ct);
                    relatedPerson = await BuildPersonAsync(relatedData, [], ct);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to fetch related person {RelatedId}", relatedFsId);
                    continue;
                }
            }

            // Skip duplicates within this run (same person appearing in multiple endpoint responses)
            if (!seenRelatedIds.Add(relatedPerson.Id)) continue;

            var relType = MapRelationshipType(rel.Type, rel.Person1Id == person.FamilySearchId);
            var relationship = new PersonRelationship
            {
                PersonId = person.Id,
                RelatedPersonId = relatedPerson.Id,
                RelationshipType = relType,
                ConfidenceScore = Math.Round(0.90 * RelationshipPlausibilityScorer.Score(relType, person.BirthDate, relatedPerson.BirthDate), 2),
                FamilySearchRelationshipId = rel.Id
            };
            await personRepository.AddRelationshipAsync(relationship, ct);
        }
    }

    private async Task PersistWikiTreeRelationshipsAsync(
        IReadOnlyList<WikiTreeRelative> relatives,
        Person person,
        CancellationToken ct)
    {
        await personRepository.DeleteRelationshipsAsync(person.Id, ct);
        var seenIds = new HashSet<Guid>();

        foreach (var rel in relatives.Take(50))
        {
            var relatedPerson = await personRepository.GetByWikiTreeIdAsync(rel.WikiTreeId, ct);
            if (relatedPerson is null)
            {
                relatedPerson = new Person
                {
                    WikiTreeId = rel.WikiTreeId,
                    FullName = rel.FullName,
                    GivenName = rel.GivenName,
                    Surname = rel.Surname,
                    Gender = rel.Gender,
                    BirthDate = rel.BirthDate,
                    BirthPlace = rel.BirthPlace,
                    DeathDate = rel.DeathDate,
                    DeathPlace = rel.DeathPlace
                };
                await personRepository.CreateAsync(relatedPerson, ct);

                if (rel.BirthDate is not null || rel.BirthPlace is not null)
                    await personRepository.AddFactAsync(new PersonFact
                    {
                        PersonId = relatedPerson.Id,
                        FactType = FactType.Birth,
                        Date = rel.BirthDate,
                        Place = rel.BirthPlace,
                        ConfidenceScore = 0.80
                    }, ct);

                if (rel.DeathDate is not null || rel.DeathPlace is not null)
                    await personRepository.AddFactAsync(new PersonFact
                    {
                        PersonId = relatedPerson.Id,
                        FactType = FactType.Death,
                        Date = rel.DeathDate,
                        Place = rel.DeathPlace,
                        ConfidenceScore = 0.80
                    }, ct);
            }

            if (!seenIds.Add(relatedPerson.Id)) continue;

            await personRepository.AddRelationshipAsync(new PersonRelationship
            {
                PersonId = person.Id,
                RelatedPersonId = relatedPerson.Id,
                RelationshipType = rel.RelationType,
                ConfidenceScore = Math.Round(0.90 * RelationshipPlausibilityScorer.Score(rel.RelationType, person.BirthDate, relatedPerson.BirthDate), 2)
            }, ct);
        }
    }

    private async Task MergeWithFamilySearchAsync(Person person, string accessToken, CancellationToken ct)
    {
        try
        {
            var candidates = await familySearchService.SearchPersonsAsync(
                person.GivenName, person.Surname,
                ExtractYear(person.BirthDate), person.BirthPlace,
                accessToken, ct);

            if (candidates.Count == 0)
            {
                logger.LogInformation("No FamilySearch candidates found for WikiTree person {Name}", person.FullName);
                return;
            }

            // Score each candidate using identity resolution
            var matchCandidates = candidates.Select(c => new MatchCandidate(
                c.Id, "FamilySearch", c.FullName,
                c.BirthDate, c.BirthPlace, c.DeathDate, c.DeathPlace, []
            )).ToList();

            var ranked = identityResolution.RankCandidates(person, matchCandidates, minScore: 0.65);
            if (ranked.Count == 0)
            {
                logger.LogInformation("No FamilySearch match above threshold for {Name}", person.FullName);
                return;
            }

            var best = ranked[0];
            logger.LogInformation("Matched {WikiTreeId} → FamilySearch {FsId} (score {Score:F2})",
                person.WikiTreeId, best.Candidate.ExternalId, best.OverallScore);

            // Fetch full FS data for the best match
            var fsData = await familySearchService.GetPersonAsync(best.Candidate.ExternalId, accessToken, ct);
            var fsSources = await familySearchService.GetSourcesAsync(best.Candidate.ExternalId, accessToken, ct);

            // Update the person record with the FS ID and any missing facts/dates
            person.FamilySearchId = fsData.Id;
            if (person.BirthDate is null) person.BirthDate = fsData.BirthDate;
            if (person.BirthPlace is null) person.BirthPlace = fsData.BirthPlace;
            if (person.DeathDate is null) person.DeathDate = fsData.DeathDate;
            if (person.DeathPlace is null) person.DeathPlace = fsData.DeathPlace;
            await personRepository.UpdateAsync(person, ct);

            // Merge FS facts that aren't already covered by WikiTree facts
            var existingFactTypes = person.Facts.Select(f => f.FactType).ToHashSet();
            foreach (var fsFact in fsData.Facts)
            {
                var factType = MapFactType(fsFact.Type);
                if (existingFactTypes.Contains(factType)) continue;

                var fact = new PersonFact
                {
                    PersonId = person.Id,
                    FactType = factType,
                    Date = fsFact.Date,
                    DateFormal = fsFact.DateFormal,
                    Place = fsFact.Place,
                    Value = fsFact.Value,
                    ConfidenceScore = 0.85
                };
                await personRepository.AddFactAsync(fact, ct);

                foreach (var src in fsSources.Take(2))
                {
                    var source = await GetOrCreateSourceAsync(src, ct);
                    await sourceRepository.AddProvenanceLinkAsync(new ProvenanceLink
                    {
                        FactId = fact.Id,
                        SourceId = source.Id,
                        ConfidenceScore = 0.85,
                        Notes = $"FamilySearch: {src.Citation ?? src.Title}"
                    }, ct);
                }
            }

            // Fetch and merge FS relationships (fill in FS IDs on existing related persons, add new ones)
            var fsRelationships = await familySearchService.GetRelationshipsAsync(fsData.Id, accessToken, ct);
            await MergeRelationshipsAsync(fsRelationships, person, accessToken, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "FamilySearch merge failed for WikiTree person {Name} — continuing without FS data", person.FullName);
        }
    }

    private async Task MergeRelationshipsAsync(
        IReadOnlyList<FamilySearchRelationship> fsRelationships,
        Person person,
        string accessToken,
        CancellationToken ct)
    {
        // Load existing relationships to avoid duplicates
        var existing = await personRepository.GetRelationshipsAsync(person.Id, ct);
        var existingNames = existing
            .Select(r => r.RelatedPerson?.FullName?.ToLowerInvariant())
            .Where(n => n is not null)
            .ToHashSet();

        foreach (var rel in fsRelationships.Take(30))
        {
            var relatedFsId = rel.Person1Id == person.FamilySearchId ? rel.Person2Id : rel.Person1Id;
            if (string.IsNullOrEmpty(relatedFsId)) continue;

            try
            {
                var relatedData = await familySearchService.GetPersonAsync(relatedFsId, accessToken, ct);

                // If a WikiTree relative with the same name already exists, link it to FS instead of creating a new record
                var relatedPerson = await personRepository.GetByFamilySearchIdAsync(relatedFsId, ct);
                if (relatedPerson is null)
                {
                    // Try to match by name against existing WikiTree relatives
                    relatedPerson = existing
                        .Select(r => r.RelatedPerson)
                        .FirstOrDefault(p => p is not null &&
                            string.Equals(p.FullName, relatedData.FullName, StringComparison.OrdinalIgnoreCase));

                    if (relatedPerson is not null)
                    {
                        relatedPerson.FamilySearchId = relatedFsId;
                        await personRepository.UpdateAsync(relatedPerson, ct);
                        continue; // relationship already stored via WikiTree path
                    }

                    relatedPerson = await BuildPersonAsync(relatedData, [], ct);
                }

                if (existingNames.Contains(relatedPerson.FullName?.ToLowerInvariant())) continue;

                var relType = MapRelationshipType(rel.Type, rel.Person1Id == person.FamilySearchId);
                await personRepository.AddRelationshipAsync(new PersonRelationship
                {
                    PersonId = person.Id,
                    RelatedPersonId = relatedPerson.Id,
                    RelationshipType = relType,
                    ConfidenceScore = Math.Round(0.90 * RelationshipPlausibilityScorer.Score(relType, person.BirthDate, relatedPerson.BirthDate), 2),
                    FamilySearchRelationshipId = rel.Id
                }, ct);

                existingNames.Add(relatedPerson.FullName?.ToLowerInvariant());
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to merge FS relative {RelatedId}", relatedFsId);
            }
        }
    }

    private static double CalculateOverallConfidence(Person person)
    {
        if (!person.Facts.Any()) return 0.5;
        return person.Facts.Average(f => f.ConfidenceScore);
    }

    private static FactType MapFactType(string fsType) => fsType switch
    {
        var t when t.EndsWith("Birth") => FactType.Birth,
        var t when t.EndsWith("Death") => FactType.Death,
        var t when t.EndsWith("Marriage") => FactType.Marriage,
        var t when t.EndsWith("Divorce") => FactType.Divorce,
        var t when t.EndsWith("Baptism") => FactType.Baptism,
        var t when t.EndsWith("Burial") => FactType.Burial,
        var t when t.EndsWith("Residence") => FactType.Residence,
        var t when t.EndsWith("Occupation") => FactType.Occupation,
        var t when t.EndsWith("MilitaryService") => FactType.Military,
        var t when t.EndsWith("Immigration") => FactType.Immigration,
        var t when t.EndsWith("Naturalization") => FactType.Naturalization,
        var t when t.EndsWith("Census") => FactType.Census,
        _ => FactType.Other
    };

    private static RelationshipType MapRelationshipType(string fsType, bool isSubjectPerson1) => fsType switch
    {
        var t when t.EndsWith("ParentChild") => isSubjectPerson1 ? RelationshipType.Child : RelationshipType.Parent,
        var t when t.EndsWith("Couple") => RelationshipType.Spouse,
        _ => RelationshipType.Other
    };

    private async Task RunExternalSourcesAsync(SearchJob job, Person person, CancellationToken ct)
    {
        var birthYear = ExtractYear(person.BirthDate);
        var sourceList = externalSources.ToList();
        int basePercent = 35, range = 30; // 35% → 65% across all sources
        var allExternalRecords = new List<ExternalRecord>();

        for (int i = 0; i < sourceList.Count; i++)
        {
            var svc = sourceList[i];
            int pct = basePercent + (int)Math.Round((double)i / sourceList.Count * range);
            await Progress(job, pct, $"Checking {FriendlySourceName(svc.SourceName)} for {person.FullName}...", ct);
            try
            {
                var records = await svc.SearchAsync(person.FullName, birthYear, person.BirthPlace, ct);
                allExternalRecords.AddRange(records);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "External source {Source} failed for {Name}", svc.SourceName, person.FullName);
            }
        }

        logger.LogInformation("External sources returned {Total} records for {Name}: {Breakdown}",
            allExternalRecords.Count, person.FullName,
            string.Join(", ", allExternalRecords.GroupBy(r => r.Source).Select(g => $"{g.Key}={g.Count()}")));
        await Progress(job, 68, $"Comparing {allExternalRecords.Count} external records against {person.FullName}...", ct);
        var wikiTreeIdByExternalId = allExternalRecords
            .Where(r => r.WikiTreeId is not null)
            .GroupBy(r => r.ExternalId)
            .ToDictionary(g => g.Key, g => g.First().WikiTreeId!);
        var candidates = allExternalRecords.Select(r => new MatchCandidate(
            r.ExternalId, r.Source, r.Name ?? string.Empty,
            r.BirthDate, r.BirthPlace, r.DeathDate, r.DeathPlace, [],
            SourceTrustLevel: r.SourceTrustLevel
        )).ToList();
        var matches = identityResolution.RankCandidates(person, candidates, minScore: 0.5);

        logger.LogInformation("Identity resolution: {Candidates} candidates → {Matches} passed threshold (minScore=0.5) for {Name}",
            candidates.Count, matches.Count, person.FullName);
        if (candidates.Count > 0 && matches.Count == 0)
            logger.LogInformation("Top candidate scores for {Name}: {Scores}",
                person.FullName,
                string.Join(", ", candidates.Take(5).Select(c =>
                    $"{c.Name}={identityResolution.Score(person, c).OverallScore:F2}")));
        await Progress(job, 75, $"Saving {matches.Count} matching records for {person.FullName}...", ct);
        await personRepository.DeleteSuggestionsAsync(person.Id, ct);
        foreach (var match in matches.Take(20))
        {
            wikiTreeIdByExternalId.TryGetValue(match.Candidate.ExternalId, out var wtId);
            var plausibility = RelationshipPlausibilityScorer.ScoreSamePerson(person.BirthDate, match.Candidate.BirthDate);
            await personRepository.AddSuggestionAsync(new SuggestionCandidate
            {
                PersonId = person.Id,
                ExternalId = match.Candidate.ExternalId,
                ExternalSource = match.Candidate.ExternalSource,
                SuggestedName = match.Candidate.Name,
                ConfidenceScore = Math.Round(match.OverallScore * plausibility, 2),
                Evidence = match.Explanation,
                BirthDate = match.Candidate.BirthDate,
                BirthPlace = match.Candidate.BirthPlace,
                WikiTreeId = wtId,
                SuggestedRelationshipType = RelationshipType.Other
            }, ct);
        }
    }

    private async Task<Person> BuildPersonFromWikiTreeAsync(WikiTreePersonData wtData, CancellationToken ct)
    {
        var existing = await personRepository.GetByWikiTreeIdAsync(wtData.WikiTreeId, ct);
        if (existing is not null) return existing;

        var person = new Person
        {
            WikiTreeId = wtData.WikiTreeId,
            FullName = wtData.FullName,
            GivenName = wtData.GivenName,
            Surname = wtData.Surname,
            Gender = wtData.Gender,
            BirthDate = wtData.BirthDate,
            BirthPlace = wtData.BirthPlace,
            DeathDate = wtData.DeathDate,
            DeathPlace = wtData.DeathPlace
        };

        await personRepository.CreateAsync(person, ct);

        // Add Birth and Death facts if dates are known
        if (wtData.BirthDate is not null || wtData.BirthPlace is not null)
        {
            await personRepository.AddFactAsync(new PersonFact
            {
                PersonId = person.Id,
                FactType = FactType.Birth,
                Date = wtData.BirthDate,
                Place = wtData.BirthPlace,
                ConfidenceScore = 0.80
            }, ct);
        }

        if (wtData.DeathDate is not null || wtData.DeathPlace is not null)
        {
            await personRepository.AddFactAsync(new PersonFact
            {
                PersonId = person.Id,
                FactType = FactType.Death,
                Date = wtData.DeathDate,
                Place = wtData.DeathPlace,
                ConfidenceScore = 0.80
            }, ct);
        }

        return person;
    }

    private static string? ExtractYear(string? date)
    {
        if (date is null) return null;
        var match = System.Text.RegularExpressions.Regex.Match(date, @"\b(1[0-9]{3}|20[0-2][0-9])\b");
        return match.Success ? match.Value : null;
    }
}
