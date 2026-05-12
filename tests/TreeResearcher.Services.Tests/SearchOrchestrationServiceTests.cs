using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Models;
using TreeResearcher.Domain.Services;
using TreeResearcher.Services.Search;
using Xunit;

namespace TreeResearcher.Services.Tests;

public class SearchOrchestrationServiceTests
{
    private readonly Mock<IFamilySearchService> _fsMock = new();
    private readonly Mock<IWikiTreeService> _wtMock = new();
    private readonly Mock<IIdentityResolutionService> _irMock = new();
    private readonly Mock<IPersonRepository> _personRepoMock = new();
    private readonly Mock<ISearchJobRepository> _jobRepoMock = new();
    private readonly Mock<ISourceRepository> _sourceRepoMock = new();

    private SearchOrchestrationService MakeService(
        IEnumerable<IExternalSourceService>? externalSources = null)
    {
        // Default: identity resolution returns no matches
        _irMock.Setup(ir => ir.RankCandidates(
            It.IsAny<Person>(), It.IsAny<IReadOnlyList<MatchCandidate>>(), It.IsAny<double>()))
            .Returns([]);

        return new SearchOrchestrationService(
            _fsMock.Object,
            _wtMock.Object,
            externalSources ?? [],
            _irMock.Object,
            _personRepoMock.Object,
            _jobRepoMock.Object,
            _sourceRepoMock.Object,
            NullLogger<SearchOrchestrationService>.Instance);
    }

    private static SearchJob MakeJob(string identifierType, string? wikiTreeId = null,
        string? fsPersonId = null, SearchJobStatus status = SearchJobStatus.Pending)
        => new()
        {
            Id = Guid.NewGuid(),
            IdentifierType = identifierType,
            WikiTreeId = wikiTreeId,
            FamilySearchPersonId = fsPersonId,
            Status = status,
            ProgressPercent = 0
        };

    private static WikiTreePersonData MakeWikiTreeData(string id = "Dixon-123") =>
        new(WikiTreeId: id,
            FullName: "Thomas Dixon",
            GivenName: "Thomas",
            Surname: "Dixon",
            Gender: GenderType.Male,
            BirthDate: null,
            BirthPlace: null,
            DeathDate: null,
            DeathPlace: null,
            Relatives: []);

    // ── StartSearchAsync / StartWikiTreeSearchAsync ───────────────────────────

    [Fact]
    public async Task StartSearchAsync_CreatesJobWithFamilySearchIdentifierType()
    {
        SearchJob? captured = null;
        _jobRepoMock.Setup(r => r.CreateAsync(It.IsAny<SearchJob>(), default))
            .Callback<SearchJob, CancellationToken>((j, _) => captured = j)
            .ReturnsAsync((SearchJob j, CancellationToken _) => j);

        var svc = MakeService();
        await svc.StartSearchAsync("KWQM-VCX", "token");

        captured.Should().NotBeNull();
        captured!.IdentifierType.Should().Be("FamilySearch");
        captured.FamilySearchPersonId.Should().Be("KWQM-VCX");
        captured.WikiTreeId.Should().BeNull();
    }

    [Fact]
    public async Task StartWikiTreeSearchAsync_CreatesJobWithWikiTreeIdentifierType()
    {
        SearchJob? captured = null;
        _jobRepoMock.Setup(r => r.CreateAsync(It.IsAny<SearchJob>(), default))
            .Callback<SearchJob, CancellationToken>((j, _) => captured = j)
            .ReturnsAsync((SearchJob j, CancellationToken _) => j);

        var svc = MakeService();
        await svc.StartWikiTreeSearchAsync("Dixon-123");

        captured.Should().NotBeNull();
        captured!.IdentifierType.Should().Be("WikiTree");
        captured.WikiTreeId.Should().Be("Dixon-123");
        captured.FamilySearchPersonId.Should().BeNull();
    }

    // ── ExecuteSearchAsync ────────────────────────────────────────────────────

    [Fact]
    public async Task ExecuteSearchAsync_WikiTreePath_CallsWikiTreeServiceNotFamilySearch()
    {
        var job = MakeJob("WikiTree", wikiTreeId: "Dixon-123");
        SetupJobRepo(job);
        SetupPersonRepoForWikiTree();
        _wtMock.Setup(s => s.GetPersonAsync("Dixon-123", default))
            .ReturnsAsync(MakeWikiTreeData());

        var svc = MakeService();
        await svc.ExecuteSearchAsync(job.Id);

        _wtMock.Verify(s => s.GetPersonAsync("Dixon-123", default), Times.Once);
        _fsMock.Verify(s => s.GetPersonAsync(It.IsAny<string>(), It.IsAny<string>(), default), Times.Never);
    }

    [Fact]
    public async Task ExecuteSearchAsync_WikiTreePersonNotFound_SetsJobFailed()
    {
        var job = MakeJob("WikiTree", wikiTreeId: "Dixon-999");
        var capturedStatuses = new List<SearchJobStatus>();
        SetupJobRepoCapturing(job, capturedStatuses);
        _wtMock.Setup(s => s.GetPersonAsync("Dixon-999", default))
            .ReturnsAsync((WikiTreePersonData?)null);

        var svc = MakeService();
        var act = async () => await svc.ExecuteSearchAsync(job.Id);
        await act.Should().ThrowAsync<InvalidOperationException>();

        capturedStatuses.Should().Contain(SearchJobStatus.Failed);
    }

    [Fact]
    public async Task ExecuteSearchAsync_AlreadyRunningJob_SkipsExecution()
    {
        var job = MakeJob("WikiTree", wikiTreeId: "Dixon-123", status: SearchJobStatus.Running);
        _jobRepoMock.Setup(r => r.GetByIdAsync(job.Id, default)).ReturnsAsync(job);

        var svc = MakeService();
        await svc.ExecuteSearchAsync(job.Id);

        // Should return immediately — no UpdateAsync called
        _jobRepoMock.Verify(r => r.UpdateAsync(It.IsAny<SearchJob>(), default), Times.Never);
    }

    [Fact]
    public async Task ExecuteSearchAsync_ExternalSourceThrows_JobStillCompletes()
    {
        var job = MakeJob("WikiTree", wikiTreeId: "Dixon-123");
        var capturedStatuses = new List<SearchJobStatus>();
        SetupJobRepoCapturing(job, capturedStatuses);
        SetupPersonRepoForWikiTree();
        _wtMock.Setup(s => s.GetPersonAsync("Dixon-123", default))
            .ReturnsAsync(MakeWikiTreeData());

        var throwingSource = new Mock<IExternalSourceService>();
        throwingSource.Setup(s => s.SourceName).Returns("BrokenSource");
        throwingSource.Setup(s => s.SearchAsync(It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<string?>(), default))
            .ThrowsAsync(new HttpRequestException("network error"));

        var svc = MakeService([throwingSource.Object]);
        var act = async () => await svc.ExecuteSearchAsync(job.Id);
        await act.Should().NotThrowAsync();

        capturedStatuses.Should().Contain(SearchJobStatus.Completed);
    }

    [Fact]
    public async Task ExecuteSearchAsync_UnhandledException_SetsJobStatusFailed()
    {
        var job = MakeJob("WikiTree", wikiTreeId: "Dixon-123");
        var capturedStatuses = new List<SearchJobStatus>();
        var capturedErrors = new List<string?>();
        _jobRepoMock.Setup(r => r.GetByIdAsync(job.Id, default)).ReturnsAsync(job);
        _jobRepoMock.Setup(r => r.UpdateAsync(It.IsAny<SearchJob>(), default))
            .Callback<SearchJob, CancellationToken>((j, _) =>
            {
                capturedStatuses.Add(j.Status);
                capturedErrors.Add(j.ErrorMessage);
            })
            .ReturnsAsync((SearchJob j, CancellationToken _) => j);

        _wtMock.Setup(s => s.GetPersonAsync("Dixon-123", default))
            .ReturnsAsync(MakeWikiTreeData());

        _personRepoMock.Setup(r => r.GetByWikiTreeIdAsync("Dixon-123", default))
            .ReturnsAsync((Person?)null);
        _personRepoMock.Setup(r => r.CreateAsync(It.IsAny<Person>(), default))
            .ThrowsAsync(new InvalidOperationException("db constraint"));

        var svc = MakeService();
        var act = async () => await svc.ExecuteSearchAsync(job.Id);
        await act.Should().ThrowAsync<InvalidOperationException>();

        capturedStatuses.Should().Contain(SearchJobStatus.Failed);
        capturedErrors.Should().Contain(e => e == "db constraint");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void SetupJobRepo(SearchJob job)
    {
        _jobRepoMock.Setup(r => r.GetByIdAsync(job.Id, default)).ReturnsAsync(job);
        _jobRepoMock.Setup(r => r.UpdateAsync(It.IsAny<SearchJob>(), default))
            .ReturnsAsync((SearchJob j, CancellationToken _) => j);
    }

    private void SetupJobRepoCapturing(SearchJob job, List<SearchJobStatus> capturedStatuses)
    {
        _jobRepoMock.Setup(r => r.GetByIdAsync(job.Id, default)).ReturnsAsync(job);
        _jobRepoMock.Setup(r => r.UpdateAsync(It.IsAny<SearchJob>(), default))
            .Callback<SearchJob, CancellationToken>((j, _) => capturedStatuses.Add(j.Status))
            .ReturnsAsync((SearchJob j, CancellationToken _) => j);
    }

    private void SetupPersonRepoForWikiTree(string wikiTreeId = "Dixon-123")
    {
        _personRepoMock.Setup(r => r.GetByWikiTreeIdAsync(wikiTreeId, default))
            .ReturnsAsync((Person?)null);
        _personRepoMock.Setup(r => r.CreateAsync(It.IsAny<Person>(), default))
            .ReturnsAsync((Person p, CancellationToken _) => p);
        _personRepoMock.Setup(r => r.UpdateAsync(It.IsAny<Person>(), default))
            .ReturnsAsync((Person p, CancellationToken _) => p);
        _personRepoMock.Setup(r => r.AddFactAsync(It.IsAny<PersonFact>(), default))
            .Returns(Task.CompletedTask);
        _personRepoMock.Setup(r => r.DeleteSuggestionsAsync(It.IsAny<Guid>(), default))
            .Returns(Task.CompletedTask);
        _personRepoMock.Setup(r => r.DeleteRelationshipsAsync(It.IsAny<Guid>(), default))
            .Returns(Task.CompletedTask);
        _personRepoMock.Setup(r => r.AddSuggestionAsync(It.IsAny<SuggestionCandidate>(), default))
            .Returns(Task.CompletedTask);
    }
}
