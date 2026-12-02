# Power Transformers Monitoring

Imports power transformers and their hourly voltage readings from a JSON file into PostgreSQL, serves them through
an ASP.NET Core API, and shows them in a Vue 3 page as a searchable, filterable, sortable and paged table.

- **Backend:** C# / .NET 10, ASP.NET Core, EF Core with PostgreSQL ([backend/Ptm.Api](backend/Ptm.Api))
- **Frontend:** Vue 3 with TypeScript, Vite ([frontend](frontend))
- **Database:** PostgreSQL 18, schema created by EF Core migrations

Design decisions and trade-offs are in [DESIGN.md](DESIGN.md).

## Status

| Part | State |
|---|---|
| Data import (migrations, re-runnable without duplicates, bad data skipped and reported) | Done |
| Transformer table (search, filters, sorting and paging done by the API; shareable link) | Done |
| Line chart of voltages | Not yet |
| `docker compose up` starting everything | Partly: it starts the database only. The API and frontend are run locally (below). |
| API documentation | In this README; no generated OpenAPI yet |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 22 and Yarn 4 (`corepack enable` provides Yarn)
- [Docker](https://docs.docker.com/get-docker/), for the database and for the backend tests

## Run

All commands start in the repository root.

### 1. Start the database

```bash
docker compose up -d
```

PostgreSQL listens on `localhost:5432`, with database, user and password all `ptm`. The data is kept in the Docker
volume `db-data`; `docker compose down -v` deletes it.

### 2. Import the data

The import is a single command; it does not run when the API starts. It applies pending migrations first, so it
also works on an empty database.

```bash
dotnet run --project backend/Ptm.Api -- import sample-data/sampledata-small.json
```

The path is relative to the folder you run the command from. Only the small sample (5 transformers, 7 days) is in the
repository; to import the full data set, pass the path to your copy of `sampledata.json`.

Running the import again is safe: it inserts new records, updates changed ones and leaves identical ones alone. When
it finishes it prints a report. For a file with problems in it (the one in the import tests) it looks like this:

```text
Import finished.
  Transformers
    Read:               5
    Inserted:           2
    Updated:            0
    Unchanged:          0
    Skipped:            3
              1  missing name
              1  duplicate assetId (different values, first kept)
              1  record is not a JSON object
    Fixed:              2
              1  name: whitespace trimmed
              1  health: case or whitespace normalized
    Notes:              1
              1  region missing (stored as unknown)
  Voltage readings
    Read:               9
    Inserted:           3
    Updated:            0
    Unchanged:          0
    Skipped:            6
              2  duplicate timestamp, different voltages (all skipped)
              1  voltage not a number (e.g. N/A, ERR)
              1  missing or invalid timestamp
              1  duplicate timestamp, same voltage (one kept)
              1  transformer skipped
```

Bad data never stops the import. A record or reading that cannot be used is skipped and counted with its reason; one
that can be repaired safely is fixed and counted as fixed:

| Problem | What the import does |
|---|---|
| Entry not an object; missing or invalid `assetId`; missing name; unknown `health` | Transformer skipped, with its readings |
| Same `assetId` twice | First record kept, later ones skipped |
| Whitespace around name or region; `health` in other case (`" critical "`) | Fixed |
| Missing region | Kept, shown as "Unknown" |
| Reading with an invalid timestamp, or a voltage that is missing, empty, not a number (`N/A`, `ERR`) or outside 0–100,000 V | Reading skipped |
| Timestamp with a time-zone offset, or without one | Converted to UTC (no offset means UTC) |
| Same timestamp twice with the same voltage | One kept |
| Same timestamp twice with different voltages | All skipped: there is no way to tell which is right |

### 3. Start the API

```bash
dotnet run --project backend/Ptm.Api --urls http://localhost:5000
```

The frontend's development server forwards `/api` to port 5000, so use that port.

### 4. Start the frontend

```bash
cd frontend
yarn install
yarn dev
```

Open <http://localhost:5173>.

### Configuration

The API and the import read the connection string `ConnectionStrings:Default` from
[appsettings.json](backend/Ptm.Api/appsettings.json). To use another database, set an environment variable:

```bash
export ConnectionStrings__Default="Host=myhost;Port=5432;Database=ptm;Username=ptm;Password=secret"
```

or, for the import, add it after the file path:

```bash
dotnet run --project backend/Ptm.Api -- import data.json --ConnectionStrings:Default="Host=..."
```

## Use

The page shows one row per transformer with name, region and health.

- **Search** matches any part of the name, ignoring case.
- **Region** and **health** filters each accept several values; a transformer must match one of the selected regions
  and one of the selected health values.
- Click a **column header** to sort; click again to reverse. Health sorts by severity, from Excellent to Critical.
- **Paging** at the bottom, with 10, 25, 50 or 100 rows per page.
- **Copy link** copies the address of the current view. The search, filters, sorting and page are all in the URL, so
  anyone who opens it sees the same view. The browser's Back button steps back through earlier views.

## Test

```bash
# Backend: needs Docker running
dotnet test --project backend/Ptm.Api.Tests

# Frontend
cd frontend
yarn test
```

The backend tests start their own PostgreSQL 18 container with [Testcontainers](https://dotnet.testcontainers.org/),
separate from the one in `docker-compose.yml`, and give each test class a fresh database. They cover:

- **Import:** a file full of typical field-data problems (only valid data is saved, every skip and fix is reported);
  importing the same file again (no duplicates); importing a changed file (rows updated, not added).
- **API:** paging (no row repeated or missing between pages), search, combined filters, sort order, rejection of
  invalid parameters, the region list. These run over HTTP against the real database, so they also cover model
  binding, validation and the SQL that EF Core generates.
- **Parsing:** one case for each kind of bad record or reading.

The frontend tests cover reading and writing the table state in the URL, including links with invalid or outdated
values.

`yarn build` type-checks the frontend before building it.

## API

Base URL: `http://localhost:5000`. Responses are JSON. Health values are the strings `Excellent`, `Good`, `Fair`,
`Poor` and `Critical`.

### `GET /api/assets/power-transformers`

One page of transformers. Search, filtering, sorting and paging all run in the database.

| Parameter | Description | Default | Limit |
|---|---|---|---|
| `search` | Part of the name, any case. `%` and `_` match themselves. | | 100 characters |
| `region` | Only these regions. Repeat for several: `region=York&region=Leeds`. | all | 50 values |
| `health` | Only these health values. Repeat for several: `health=Poor&health=Critical`. | all | |
| `sort` | `name`, `region` or `health` (by severity) | `name` | |
| `dir` | `asc` or `desc` | `asc` | |
| `page` | Page number, from 1 | `1` | |
| `pageSize` | Rows per page | `25` | 1–100 |

Rows with the same value in the sort column are ordered by id, so a row never moves between pages. Transformers
without a region come last when sorting by region, in both directions. A page past the end returns no items, with
the correct `total`.

Example:

```http
GET /api/assets/power-transformers?search=grid&health=Critical&sort=region&pageSize=2
```

```json
{
  "items": [
    { "id": 422, "assetId": 422, "name": "Hazelwood Grid T3", "region": "Belfast", "health": "Critical" },
    { "id": 295, "assetId": 295, "name": "Northley Grid T3", "region": "Birmingham", "health": "Critical" }
  ],
  "total": 10,
  "page": 1,
  "pageSize": 2
}
```

`total` is the number of transformers that match, on all pages.

Invalid parameters (an unknown `sort` or `health` value, a `pageSize` over 100, a `page` below 1) are rejected with
`400 Bad Request` and a [problem details](https://www.rfc-editor.org/rfc/rfc9457) body naming each invalid parameter:

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "Sort": ["The value 'voltage' is not valid for Sort."] }
}
```

### `GET /api/assets/power-transformers/regions`

All regions that at least one transformer has, sorted, for the region filter. Transformers without a region are not
represented.

```json
["Aberdeen", "Belfast", "Birmingham", "..."]
```

## Project layout

```text
backend/
  Ptm.Api/
    Controllers/     API endpoints
    Transformers/    query parameters, filtering and sorting of the transformer list
    Import/          the import command: parsing, validation, de-duplication, bulk writing, report
    Models/          database entities
    Data/            EF Core DbContext
    Migrations/      EF Core migrations
  Ptm.Api.Tests/     xUnit tests (Testcontainers for PostgreSQL)
frontend/
  src/
    components/TransformerTable.vue   the table
    tableState.ts                     table state <-> URL parameters
    api.ts                            API client
sample-data/         the small sample data set
docker-compose.yml   PostgreSQL
DESIGN.md            design decisions and trade-offs
```
