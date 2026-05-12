# TreeResearcher

A production-ready genealogy research web application built with .NET 9, Blazor Server, and Azure.

Researches a person by FamilySearch ID across multiple free public sources, resolves identities with a confidence-weighted algorithm, and produces sourced biographies with provenance logs.

## Architecture Overview

```
┌──────────────────────────────────────────────────────────────┐
│                     Blazor Server (Web)                      │
│  Home → Search Progress (SignalR) → Person Summary           │
└──────────────────┬───────────────────────────────────────────┘
                   │ HTTP
┌──────────────────▼───────────────────────────────────────────┐
│                   ASP.NET Core API                           │
│  /api/search  /api/person  /api/export  /api/auth            │
│                                                              │
│  SearchOrchestrationService (BackgroundService)              │
│  ├── FamilySearchApiClient (OAuth2, GedcomX JSON)            │
│  ├── WikidataService (SPARQL, CC0)                           │
│  ├── ChroniclingAmericaService (LOC API)                     │
│  ├── NationalArchivesService (catalog.archives.gov)          │
│  └── IdentityResolutionService (FuzzySharp + scoring)        │
└──────────┬───────────────────┬───────────────────────────────┘
           │ EF Core           │ StackExchange.Redis
┌──────────▼──────────┐  ┌────▼──────────────┐
│   Azure SQL /        │  │  Azure Cache       │
│   SQL Server         │  │  for Redis         │
└─────────────────────┘  └───────────────────┘
```

**Key decisions:**
- **Blazor Server** over WASM: real-time SignalR job progress, no CORS, better for PII handling
- **Azure Container Apps** with `transport: http` (not http2) and `stickySessions: sticky` for Blazor Server SignalR circuit affinity
- **Azure SQL Serverless** (General Purpose vCore): auto-pauses, ~$15/mo at startup scale
- **FuzzySharp** + rule-based confidence scoring (Fellegi-Sunter inspired)

## Data Sources

| Source | Auth | Cost | Trust Level |
|--------|------|------|-------------|
| FamilySearch | OAuth2 (free dev key) | Free | 0.85 |
| Wikidata | None | Free (CC0) | 0.70 |
| Chronicling America | None | Free (public domain) | 0.55 |
| National Archives | Free API key | Free | 0.75 |
| FindAGrave | **N/A** | No public API | — |

## Confidence Scoring Algorithm

```
Score = 0.30×Name + 0.25×Date + 0.20×Place + 0.15×Family + 0.10×Source

Name:   max(TokenSort, TokenSet, Ratio, Partial) with nickname boost
Date:   linear decay over ±20 years from birth/death year
Place:  hierarchical component matching (city/county/state/country)
Family: shared family member co-occurrence ratio
Source: configured per source type (FamilySearch=0.85, Wikidata=0.70...)
```

## Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- FamilySearch developer account — [register here](https://developers.familysearch.org/)
- (Optional) National Archives API key — email: Catalog_API@nara.gov

## Quick Start (Local)

### 1. Clone and configure

```bash
git clone https://github.com/your-org/treeresearcher.git
cd treeresearcher

# Copy environment template
cp .env.example .env

# Edit .env with your FamilySearch credentials
nano .env
```

### 2. Register FamilySearch App

1. Go to [developers.familysearch.org](https://developers.familysearch.org/)
2. Sign in and create a new application
3. Set redirect URI to `http://localhost:5100`
4. Copy Client ID and Client Secret to `.env`

### 3. Run with Docker Compose

```bash
docker compose up --build
```

Services:
- **Web UI**: http://localhost:5100
- **API + Swagger**: http://localhost:5000/swagger
- **SQL Server**: localhost:1433
- **Redis**: localhost:6379

### 4. Run locally without Docker

```bash
# Start SQL Server and Redis (Docker)
docker compose up sqlserver redis -d

# Run API
cd src/TreeResearcher.Api
dotnet run

# Run Web (new terminal)
cd src/TreeResearcher.Web
dotnet run
```

## Running Tests

```bash
# All tests
dotnet test TreeResearcher.sln -c Release -v minimal

# With coverage
dotnet test TreeResearcher.sln --collect:"XPlat Code Coverage" \
  --results-directory TestResults/

# Specific project
dotnet test tests/TreeResearcher.Services.Tests/ -v normal
```

## API Reference

### POST /api/search/person
Start a research job.
```json
// Request
{
  "familySearchPersonId": "KWQM-VCX",
  "accessToken": "Bearer eyJ...",
  "maxGenerations": 3,
  "searchExternalSources": true
}

// Response (202 Accepted)
{
  "jobId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "status": "Pending",
  "progressPercent": 0,
  "progressMessage": "Job queued"
}
```

### GET /api/search/jobs/{jobId}
Poll job status. Status values: `Pending`, `Running`, `Completed`, `Failed`.

### GET /api/person/{id}
Get full person record with facts and provenance.

### GET /api/person/{id}/suggestions
Get candidate relatives from external sources.

### GET /api/export/{id}?format=gedcom|csv|pdf
Export person data.

### GET /api/auth/familysearch/authorize
Get FamilySearch OAuth2 authorization URL.

### POST /api/auth/familysearch/token
Exchange authorization code for access token.

## Deploy to Azure

### Prerequisites
```bash
# Install Azure CLI
az login
az account set --subscription YOUR_SUBSCRIPTION_ID
```

### 1. Create Resource Group
```bash
az group create --name rg-treeresearcher-prod --location eastus
```

### 2. Deploy Infrastructure
```bash
az deployment group create \
  --resource-group rg-treeresearcher-prod \
  --template-file infra/bicep/main.bicep \
  --parameters \
    sqlAdminPassword="YourStrongPassword123!" \
    familySearchClientId="$FAMILYSEARCH_CLIENT_ID" \
    familySearchClientSecret="$FAMILYSEARCH_CLIENT_SECRET"
```

### 3. Configure GitHub Actions

Add these secrets to your GitHub repository (`Settings → Secrets`):
- `AZURE_CREDENTIALS` — output of: `az ad sp create-for-rbac --name "treeresearcher-ci" --role contributor --scopes /subscriptions/{subId}/resourceGroups/rg-treeresearcher-prod --json-auth`
- `SQL_ADMIN_PASSWORD`
- `FAMILYSEARCH_CLIENT_ID`
- `FAMILYSEARCH_CLIENT_SECRET`
- `NARA_API_KEY`

Add these variables (`Settings → Variables`):
- `ACR_NAME` — Azure Container Registry name (from Bicep output)
- `AZURE_RESOURCE_GROUP` — `rg-treeresearcher-prod`

### 4. Build & Deploy via GitHub Actions
```bash
git push origin main
# CI runs automatically; CD triggers on push to main
```

### 5. Update FamilySearch Redirect URI
After deployment, get the Web App URL:
```bash
az containerapp show \
  --name trprod-web \
  --resource-group rg-treeresearcher-prod \
  --query 'properties.configuration.ingress.fqdn' -o tsv
```
Add `https://<web-fqdn>` to your FamilySearch app's allowed redirect URIs.

## EF Core Migrations

```bash
# Apply migrations
dotnet ef database update \
  --project src/TreeResearcher.Data \
  --startup-project src/TreeResearcher.Api \
  --connection "Server=localhost,1433;Database=TreeResearcher;..."

# Add new migration
dotnet ef migrations add MigrationName \
  --project src/TreeResearcher.Data \
  --startup-project src/TreeResearcher.Api
```

## Project Structure

```
TreeResearcher/
├── src/
│   ├── TreeResearcher.Domain/        # Domain models, interfaces (no dependencies)
│   ├── TreeResearcher.Data/          # EF Core DbContext, repositories, migrations
│   ├── TreeResearcher.Services/      # Business logic, external API clients
│   │   ├── FamilySearch/             # OAuth2 + GedcomX API client
│   │   ├── ExternalSources/          # Wikidata, Chronicling America, NARA
│   │   ├── IdentityResolution/       # Confidence scoring algorithm
│   │   ├── Search/                   # Search orchestration pipeline
│   │   └── Export/                   # GEDCOM, CSV, PDF export
│   ├── TreeResearcher.Api/           # ASP.NET Core REST API
│   └── TreeResearcher.Web/           # Blazor Server frontend
├── tests/
│   ├── TreeResearcher.Api.Tests/     # Controller unit tests
│   └── TreeResearcher.Services.Tests/ # Service unit tests
├── infra/
│   └── bicep/                        # Azure infrastructure as code
│       ├── main.bicep                # Orchestrator
│       └── modules/                  # ACR, SQL, Redis, KeyVault, ContainerApps, AppInsights
├── .github/workflows/
│   ├── ci.yml                        # Build, test, validate Docker images
│   └── cd.yml                        # Deploy to Azure Container Apps
├── docker-compose.yml                # Local development environment
├── .env.example                      # Environment variable template
└── TreeResearcher.sln
```

## Estimated Timeline

| Phase | Scope | Effort |
|-------|-------|--------|
| **MVP (this codebase)** | FamilySearch + 3 free sources, basic Blazor UI | 2–3 weeks solo dev |
| **Phase 2** | GEDCOM import, PDF reports (QuestPDF), admin pages | +1–2 weeks |
| **Phase 3** | FindAGrave integration (if API becomes available), BillionGraves, paid archive connectors | +2–4 weeks per connector |
| **Phase 4** | ML-based identity resolution, geocoding, full tree visualization | +4–8 weeks |
| **Full production** | Multi-tenant, billing, compliance audit | +3–6 months |

## Legal & Compliance Notes

- **FamilySearch**: Official API, free for registered apps. Review [ToS](https://www.familysearch.org/service/records/legal/privacy).
- **Wikidata**: CC0 licensed. Attribution not required but appreciated.
- **Chronicling America**: Public domain. Library of Congress.
- **National Archives**: U.S. government works, public domain.
- **GDPR/CCPA**: Do not store living persons' data without consent. The app stores only fetched genealogy data; implement consent flows if storing user PII.
- **FindAGrave**: No public API. Do not scrape. Contact Ancestry/Find A Grave for licensing.
