using Azure.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Events;
using TreeResearcher.Data;
using TreeResearcher.Data.Repositories;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Services;
using TreeResearcher.Services.ExternalSources;
using TreeResearcher.Services.Export;
using TreeResearcher.Services.FamilySearch;
using TreeResearcher.Services.IdentityResolution;
using TreeResearcher.Services.Search;
using TreeResearcher.Services.WikiTree;

var builder = WebApplication.CreateBuilder(args);

// --- Key Vault (production only) ---
if (!builder.Environment.IsDevelopment())
{
    var kvUri = builder.Configuration["Azure:KeyVaultUri"];
    if (!string.IsNullOrEmpty(kvUri))
    {
        builder.Configuration.AddAzureKeyVault(new Uri(kvUri), new DefaultAzureCredential());
    }
}

// --- Serilog ---
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .WriteTo.ApplicationInsights(
        builder.Configuration["ApplicationInsights:ConnectionString"],
        TelemetryConverter.Traces)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("App", "TreeResearcher.Api")
    .CreateLogger();

builder.Host.UseSerilog();

// --- Database ---
builder.Services.AddDbContext<TreeResearcherDbContext>(opts =>
    opts.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.MigrationsAssembly("TreeResearcher.Data")));

// --- Redis Cache ---
var redisConnection = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrEmpty(redisConnection))
{
    builder.Services.AddStackExchangeRedisCache(opts =>
        opts.Configuration = redisConnection);
}
else
{
    builder.Services.AddMemoryCache();
    builder.Services.AddDistributedMemoryCache();
}

// --- Application Insights ---
builder.Services.AddApplicationInsightsTelemetry();

// --- Repositories ---
builder.Services.AddScoped<IPersonRepository, PersonRepository>();
builder.Services.AddScoped<ISearchJobRepository, SearchJobRepository>();
builder.Services.AddScoped<ISourceRepository, SourceRepository>();

// --- FamilySearch ---
builder.Services.Configure<FamilySearchOptions>(
    builder.Configuration.GetSection("FamilySearch"));
builder.Services.AddHttpClient<FamilySearchOAuthService>()
    .AddStandardResilienceHandler();
builder.Services.AddHttpClient<FamilySearchApiClient>()
    .AddStandardResilienceHandler();
builder.Services.AddScoped<IFamilySearchService, FamilySearchApiClient>();

// --- External Sources ---
builder.Services.AddHttpClient<WikidataService>()
    .AddStandardResilienceHandler();
builder.Services.AddHttpClient<ChroniclingAmericaService>()
    .AddStandardResilienceHandler();
builder.Services.Configure<NationalArchivesOptions>(
    builder.Configuration.GetSection("NationalArchives"));
builder.Services.AddHttpClient<NationalArchivesService>()
    .AddStandardResilienceHandler();

builder.Services.AddScoped<IExternalSourceService, WikidataService>();
builder.Services.AddScoped<IExternalSourceService, ChroniclingAmericaService>();
builder.Services.AddScoped<IExternalSourceService, NationalArchivesService>();

// --- British & Irish Sources ---
builder.Services.AddHttpClient<NationalArchivesUkService>()
    .AddStandardResilienceHandler();
builder.Services.AddHttpClient<IrishGenealogyService>()
    .AddStandardResilienceHandler();
builder.Services.Configure<FindMyPastOptions>(builder.Configuration.GetSection("FindMyPast"));
builder.Services.AddHttpClient<FindMyPastService>()
    .AddStandardResilienceHandler();

builder.Services.AddScoped<IExternalSourceService, NationalArchivesUkService>();
builder.Services.AddScoped<IExternalSourceService, IrishGenealogyService>();
builder.Services.AddScoped<IExternalSourceService, FindMyPastService>();

// --- WikiTree ---
// WikiTree's server does TLS renegotiation; configure a handler that allows it.
builder.Services.AddHttpClient<IWikiTreeService, WikiTreeApiClient>(client =>
{
    client.BaseAddress = new Uri("https://api.wikitree.com");
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; TreeResearcher/1.0)");
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    SslOptions = new System.Net.Security.SslClientAuthenticationOptions
    {
        EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13,
        AllowRenegotiation = true,
    },
    PooledConnectionLifetime = TimeSpan.FromMinutes(2)
});

// --- Identity Resolution ---
builder.Services.AddSingleton<ConfidenceWeights>();
builder.Services.AddScoped<IIdentityResolutionService>(sp =>
    new IdentityResolutionService(sp.GetRequiredService<ConfidenceWeights>()));

// --- Search Orchestration ---
builder.Services.AddScoped<ISearchOrchestrationService, SearchOrchestrationService>();

// --- Export ---
builder.Services.AddScoped<IExportService, GedcomExportService>();

// --- Background Job Support ---
builder.Services.AddHostedService<PendingJobsBackgroundService>();

// --- API ---
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opts =>
{
    opts.SwaggerDoc("v1", new() { Title = "TreeResearcher API", Version = "v1" });
});

builder.Services.AddCors(opts =>
    opts.AddDefaultPolicy(policy =>
        policy.WithOrigins(builder.Configuration["AllowedOrigins"] ?? "http://localhost:5100")
              .AllowAnyHeader()
              .AllowAnyMethod()));

var app = builder.Build();

// --- Create database schema on startup ---
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TreeResearcherDbContext>();
    var startupLog = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        startupLog.LogInformation("Applying database migrations…");
        await db.Database.MigrateAsync();
        startupLog.LogInformation("Database schema ready.");
    }
    catch (Exception ex)
    {
        startupLog.LogError(ex, "Database initialization failed on startup.");
        throw;
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();
app.UseCors();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/health", () => Results.Ok(new { Status = "Healthy", Time = DateTime.UtcNow }))
   .WithTags("Health");

app.Run();

// Background service to pick up pending jobs
public class PendingJobsBackgroundService(IServiceProvider services, ILogger<PendingJobsBackgroundService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Give migration time to complete before first query
        await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = services.CreateScope();
                var jobRepo = scope.ServiceProvider.GetRequiredService<ISearchJobRepository>();
                var orchestration = scope.ServiceProvider.GetRequiredService<ISearchOrchestrationService>();

                var recentJobs = await jobRepo.GetRecentJobsAsync(50, stoppingToken);
                var pendingJobs = recentJobs
                    .Where(j => j.Status == TreeResearcher.Domain.Models.SearchJobStatus.Pending)
                    .ToList();

                foreach (var job in pendingJobs)
                {
                    var jobId = job.Id;
                    logger.LogInformation("Executing pending job {JobId}", jobId);
                    _ = Task.Run(async () =>
                    {
                        using var jobScope = services.CreateScope();
                        var jobOrchestration = jobScope.ServiceProvider.GetRequiredService<ISearchOrchestrationService>();
                        await jobOrchestration.ExecuteSearchAsync(jobId, stoppingToken);
                    }, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in PendingJobsBackgroundService");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }
}
