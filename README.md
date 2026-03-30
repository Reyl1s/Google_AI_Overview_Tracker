# Google AI Overview Tracker

API-driven backend service for checking whether selected domains appear in Google AI Overviews for targeted search queries. The service accepts JSON input with one or more websites, uses either provided queries or Gemini-generated queries, retrieves SERP data through Bright Data, stores run data in PostgreSQL, and returns an Excel report for review or client delivery.

**Key Features**

- `POST /run` endpoint for launching a full tracking run
- Two input modes: provided queries or automatic query generation
- Bright Data integration for Google SERP retrieval
- Gemini integration for structured query generation
- PostgreSQL persistence for runs, sites, queries, checks, and artifacts
- Excel export with detailed checks, summary metrics, and confirmed hits
- Dockerized setup with automatic EF Core migrations on startup

**Tech Stack**

- .NET 10 / ASP.NET Core minimal API
- Entity Framework Core 10 + Npgsql
- PostgreSQL 16
- Gemini Generative Language API
- Bright Data SERP API
- ClosedXML
- Serilog
- Docker / Docker Compose

**Workflow**

`Input JSON -> provided queries or Gemini generation -> SERP retrieval -> AI Overview analysis -> PostgreSQL -> Excel report`

## Business Use Case

This project automates a repetitive SEO analysis workflow: take a list of domains, run market-specific Google searches, detect AI Overview presence, check whether the target domain is cited, save the run history, and produce a report that can be reviewed internally or sent to clients. It is a practical backend service for agencies, SEO teams, and reporting-heavy automation work.

## Processing Flow

1. The client sends a `POST /run` request with one or more sites.
2. For each site, the service either:
   - uses the provided `queries`, or
   - fetches site content and generates queries with Gemini
3. Each query is checked through Bright Data against Google SERP.
4. The service determines:
   - whether an AI Overview is present
   - whether the target host appears in AI Overview references
5. Results are stored in PostgreSQL.
6. Confirmed hits write a `meta.json` artifact.
7. The API returns an Excel workbook.

## Architecture / Main Components

- **API**
  - Minimal API entry point
  - Exposes `POST /run`
  - Applies EF Core migrations on startup
- **Application**
  - `RunService` coordinates validation, query preparation, SERP checks, persistence, and report generation
- **Infrastructure**
  - `GeminiQueryGenerator` for structured query generation
  - `SiteContentExtractor` for extracting title, description, `h1`, and body snippet
  - `GoogleSearchRunner` for Bright Data requests and AI Overview detection
  - `ArtifactStorageService` for artifact persistence
  - `ExcelReportBuilder` for `.xlsx` output
- **Persistence**
  - `TrackerDbContext` with `runs`, `sites`, `queries`, `checks`, and `artifacts`

## Input Format

The API accepts JSON with this structure:

```json
{
  "runParams": {
    "geo": "TH",
    "language": "en",
    "device": "mobile"
  },
  "sites": [
    {
      "url": "https://example.com",
      "topic": "home coffee grinders"
    },
    {
      "url": "https://example.org",
      "queries": [
        "best coffee grinder for espresso",
        "how to choose a burr grinder"
      ]
    }
  ]
}
```

### Fields

- `runParams` optional search settings
- `sites` required array with at least one site

### `runParams`

- `geo` optional Google market code, sent as `gl`
  - implementation default: `RU`
- `language` optional Google language code, sent as `hl`
  - implementation default: `ru`
- `device` optional device mode
  - `mobile` -> `brd_mobile=1`
  - `desktop`, omitted, or `null` -> `brd_mobile=0`

### `sites[]`

- `url` required absolute URL
- `topic` optional topic hint for query generation
- `queries` optional list of explicit search queries

### Processing Rules

- If `queries` is present and non-empty, the service uses those queries directly.
- If `queries` is omitted, the service extracts page content and generates queries with Gemini.
- Queries are normalized, deduplicated, and limited to the first `100`.

### Minimal Valid Request

```json
{
  "sites": [
    {
      "url": "https://example.com"
    }
  ]
}
```

## Output / Results

### HTTP Response

`POST /run` returns an Excel file:

- content type: `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`
- file name pattern: `report_<runId>.xlsx`

### Excel Workbook

The workbook contains three sheets:

- `Checks`
  - one row per query check
  - columns: `SiteUrl`, `Host`, `Query`, `CheckedAtUtc`, `HasAiBlock`, `HasDomainInAiBlock`, `Status`, `ErrorMessage`, `ScreenshotPath`
- `Summary`
  - host-level totals and percentages
- `Hits`
  - only queries where an AI Overview exists and the target host was found

### Persisted Data

Each run stores:

- run metadata and serialized run parameters
- sites and queries
- Bright Data request IDs when available
- per-query check results
- artifact records

### Artifacts

For confirmed hits, the service writes a `meta.json` artifact using this path structure:

```text
<runId>/<host>/<sha256(query)>/meta.json
```

## Quick Start

### Prerequisites

- .NET 10 SDK
- PostgreSQL
- Bright Data API credentials
- Gemini API key for automatic query generation

### Restore and build

```bash
dotnet restore
dotnet build
```

### Configure environment variables

Required for SERP retrieval:

```bash
export BRIGHTDATA_API_KEY=your_brightdata_api_key
export BRIGHTDATA_ZONE=your_brightdata_zone
```

Required only when queries must be generated:

```bash
export GEMINI_API_KEY=your_gemini_api_key
```

For local non-Docker runs, the default application connection string is:

```text
Host=localhost;Port=5433;Database=ai_overview_tracker;Username=postgres;Password=postgres
```

You can override it with:

```bash
export ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=ai_overview_tracker;Username=postgres;Password=postgres"
```

PowerShell equivalents use `$env:VARIABLE_NAME="value"`.

### Run the API

```bash
dotnet run --project src/AiOverviewTracker.Api
```

### Send a request

```bash
curl -X POST "http://localhost:8080/run" \
  -H "Content-Type: application/json" \
  --data @sample-request.json \
  --output report.xlsx
```

### Run tests

```bash
dotnet test AiOverviewTracker.sln
```

## Running with Docker

The Docker Compose setup includes:

- `db` -> PostgreSQL 16
- `app` -> ASP.NET Core API

### Start

```bash
docker compose up --build -d
```

### Logs

```bash
docker compose logs -f app
```

### API

```text
http://localhost:8080
```

### Stop

```bash
docker compose down
```

### Remove volumes

```bash
docker compose down -v
```

The containerized app applies EF Core migrations automatically on startup, stores artifacts in the configured artifacts volume, and writes logs to `./logs`.

## Configuration / Environment Variables

The service reads configuration from `appsettings.json`, environment variables, and Docker Compose.

### Main environment variables

- `BRIGHTDATA_API_KEY` - required for Bright Data requests
- `BRIGHTDATA_ZONE` - required for Bright Data requests
- `GEMINI_API_KEY` - required only for generated-query mode
- `ConnectionStrings__Postgres` - PostgreSQL connection string
- `ARTIFACTS_ROOT` - artifact storage root, default `/data/artifacts`
- `POSTGRES_DB` - Docker Compose PostgreSQL database name, default `ai_overview_tracker`
- `POSTGRES_USER` - Docker Compose PostgreSQL user, default `postgres`
- `POSTGRES_PASSWORD` - Docker Compose PostgreSQL password, default `postgres`
- `ASPNETCORE_ENVIRONMENT` - ASP.NET Core environment, default `Production`
- `TZ` - container timezone in Docker Compose, implementation default `Europe/Moscow`

### Example `.env`

```dotenv
BRIGHTDATA_API_KEY=your_brightdata_api_key
BRIGHTDATA_ZONE=your_brightdata_zone
GEMINI_API_KEY=your_gemini_api_key
POSTGRES_DB=ai_overview_tracker
POSTGRES_USER=postgres
POSTGRES_PASSWORD=postgres
ARTIFACTS_ROOT=/data/artifacts
ASPNETCORE_ENVIRONMENT=Production
TZ=Europe/Moscow
```

## API / Endpoints

### `POST /run`

Launches a tracking run and returns the generated Excel report.

#### Request example

```json
{
  "sites": [
    {
      "url": "https://example.com",
      "queries": [
        "best coffee grinder",
        "how to choose burr grinder"
      ]
    }
  ]
}
```

#### Responses

- `200 OK` - `.xlsx` file in the response body
- `400 Bad Request` - validation failure or invalid payload
- `500 Internal Server Error` - unhandled run failure

There are no list/history/report download endpoints in the current API surface.

## Repository Structure

```text
.
├── src
│   ├── AiOverviewTracker.Api
│   ├── AiOverviewTracker.Application
│   ├── AiOverviewTracker.Domain
│   └── AiOverviewTracker.Infrastructure
├── tests
│   └── AiOverviewTracker.Tests
├── docker-compose.yml
├── Dockerfile
└── sample-request.json
```

- `AiOverviewTracker.Api` - startup, endpoint mapping, logging
- `AiOverviewTracker.Application` - orchestration and validation
- `AiOverviewTracker.Domain` - entities, enums, interfaces, models
- `AiOverviewTracker.Infrastructure` - persistence, external integrations, artifacts, Excel export
- `AiOverviewTracker.Tests` - automated tests for core behavior

## Notes / Limitations

- The solution currently targets `.NET 10` preview packages rather than a stable LTS runtime.
- The API is intentionally narrow and exposes only `POST /run`.
- Bright Data credentials are required for real SERP checks.
- `GEMINI_API_KEY` is required only when the request does not provide queries.
- The report includes a `ScreenshotPath` column, but screenshot capture is not active in the current run pipeline.
- If `geo` and `language` are omitted, the current implementation defaults to `gl=RU` and `hl=ru`.

## Possible Future Improvements

- Add run history and artifact retrieval endpoints
- Expose structured JSON results alongside Excel export
- Re-enable screenshot capture for confirmed hits
- Support background job execution for larger batches
- Replace preview framework dependencies with stable releases
