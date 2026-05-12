using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TreeResearcher.Api.Controllers;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Models;
using TreeResearcher.Domain.Services;
using Xunit;

namespace TreeResearcher.Api.Tests;

public class SearchControllerTests
{
    private readonly Mock<ISearchOrchestrationService> _orchestrationMock = new();
    private readonly Mock<ISearchJobRepository> _jobRepoMock = new();

    private SearchController CreateController()
        => new(_orchestrationMock.Object, _jobRepoMock.Object, NullLogger<SearchController>.Instance);

    [Fact]
    public async Task StartSearch_WithValidRequest_Returns202()
    {
        var expectedJobId = Guid.NewGuid();
        _orchestrationMock.Setup(o => o.StartSearchAsync("KWQM-VCX", "test-token", default))
            .ReturnsAsync(expectedJobId);

        var controller = CreateController();
        var result = await controller.StartSearch(new SearchPersonRequest("KWQM-VCX", "test-token"), default);

        var accepted = result.Should().BeOfType<AcceptedResult>().Subject;
        var body = accepted.Value.Should().BeOfType<SearchJobStatusResponse>().Subject;
        body.JobId.Should().Be(expectedJobId);
        body.Status.Should().Be("Pending");
    }

    [Fact]
    public async Task StartSearch_MissingPersonId_Returns400()
    {
        var controller = CreateController();
        var result = await controller.StartSearch(new SearchPersonRequest("", "token"), default);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task StartSearch_MissingToken_Returns400()
    {
        var controller = CreateController();
        var result = await controller.StartSearch(new SearchPersonRequest("KWQM-VCX", ""), default);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task GetJobStatus_ExistingJob_Returns200()
    {
        var jobId = Guid.NewGuid();
        var job = new SearchJob
        {
            Id = jobId,
            FamilySearchPersonId = "KWQM-VCX",
            Status = SearchJobStatus.Running,
            ProgressPercent = 50,
            ProgressMessage = "Searching external sources..."
        };

        _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, default)).ReturnsAsync(job);

        var controller = CreateController();
        var result = await controller.GetJobStatus(jobId, default);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var dto = ok.Value.Should().BeOfType<SearchJobStatusResponse>().Subject;
        dto.Status.Should().Be("Running");
        dto.ProgressPercent.Should().Be(50);
    }

    [Fact]
    public async Task GetJobStatus_NonExistentJob_Returns404()
    {
        _jobRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), default)).ReturnsAsync((SearchJob?)null);

        var controller = CreateController();
        var result = await controller.GetJobStatus(Guid.NewGuid(), default);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── WikiTree search endpoint ──────────────────────────────────────────────

    [Fact]
    public async Task StartWikiTreeSearch_ValidId_Returns202()
    {
        var expectedJobId = Guid.NewGuid();
        _orchestrationMock.Setup(o => o.StartWikiTreeSearchAsync("Dixon-123", null, default))
            .ReturnsAsync(expectedJobId);

        var controller = CreateController();
        var result = await controller.StartWikiTreeSearch(new WikiTreeSearchRequest("Dixon-123"), default);

        var accepted = result.Should().BeOfType<AcceptedResult>().Subject;
        var body = accepted.Value.Should().BeOfType<SearchJobStatusResponse>().Subject;
        body.JobId.Should().Be(expectedJobId);
        body.Status.Should().Be("Pending");
    }

    [Fact]
    public async Task StartWikiTreeSearch_ValidIdWithUnderscore_Returns202()
    {
        _orchestrationMock.Setup(o => o.StartWikiTreeSearchAsync(It.IsAny<string>(), null, default))
            .ReturnsAsync(Guid.NewGuid());

        var controller = CreateController();
        var result = await controller.StartWikiTreeSearch(new WikiTreeSearchRequest("van_den_Berg-456"), default);

        result.Should().BeOfType<AcceptedResult>();
    }

    [Fact]
    public async Task StartWikiTreeSearch_EmptyId_Returns400()
    {
        var controller = CreateController();
        var result = await controller.StartWikiTreeSearch(new WikiTreeSearchRequest(""), default);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task StartWikiTreeSearch_IdWithoutNumber_Returns400()
    {
        var controller = CreateController();
        var result = await controller.StartWikiTreeSearch(new WikiTreeSearchRequest("Dixon"), default);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task StartWikiTreeSearch_NumberOnlyId_Returns400()
    {
        var controller = CreateController();
        var result = await controller.StartWikiTreeSearch(new WikiTreeSearchRequest("123"), default);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task GetJobStatus_WikiTreeJob_Returns200()
    {
        var jobId = Guid.NewGuid();
        var job = new SearchJob
        {
            Id = jobId,
            WikiTreeId = "Dixon-123",
            FamilySearchPersonId = null,
            IdentifierType = "WikiTree",
            Status = SearchJobStatus.Completed,
            ProgressPercent = 100,
            ProgressMessage = "Research complete."
        };
        _jobRepoMock.Setup(r => r.GetByIdAsync(jobId, default)).ReturnsAsync(job);

        var controller = CreateController();
        var result = await controller.GetJobStatus(jobId, default);

        var ok = result.Should().BeOfType<OkObjectResult>().Subject;
        var dto = ok.Value.Should().BeOfType<SearchJobStatusResponse>().Subject;
        dto.Status.Should().Be("Completed");
        dto.ProgressPercent.Should().Be(100);
    }
}
