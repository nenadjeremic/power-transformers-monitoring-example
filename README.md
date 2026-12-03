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
| `docker compose up` starting everything, with the data imported | Done |
| Health-check endpoint | Done |
| Line chart of voltages (per-transformer checkboxes, time range, hourly/daily/weekly buckets; shareable link) | Done |
| Table and chart state synced across browser tabs, last view restored on the next visit | Done |
| API documentation | In this README; no generated OpenAPI yet |

## Run with Docker

Needs only [Docker](https://docs.docker.com/get-docker/) with Compose. In the repository root:

```bash
docker compose up
```

Open <http://localhost:8080>. Compose starts PostgreSQL, runs the import, then starts the API and the page:

| Service | What it does |
|---|---|
| `db` | PostgreSQL 18; data kept in the volume `db-data` |
| `import` | Applies the migrations, imports the data file, prints the report and exits |
| `api` | The API; starts after the import has succeeded |
| `frontend` | nginx serving the page and forwarding `/api` to the API, so the API is also at <http://localhost:8080/api>; responses are gzip-compressed |

The page is ready when `docker compose up --wait` returns, or when `api` reports healthy. With the full data set
(500 transformers, 716,295 readings) the first start, on an empty database, took about 20 seconds here.

By default the small sample in this repository is imported. To import another file, such as the full data set:

```bash
DATA_FILE=/path/to/sampledata.json docker compose up
```

The import runs on every `docker compose up`. That is safe: the import changes only what differs
from the database, so a second run with the same file changes nothing. Its report is in the import's log: `docker compose logs import`.

Settings, as environment variables or in a `.env` file next to `docker-compose.yml`:

| Variable | Default | Meaning |
|---|---|---|
| `DATA_FILE` | `./sample-data/sampledata-small.json` | The JSON file to import |
| `WEB_PORT` | `8080` | Host port of the page (and the API behind it) |
| `DB_PORT` | `5432` | Host port of PostgreSQL, for local development and database tools |

`docker compose down` stops everything; `docker compose down -v` also deletes the database. After changing the code,
`docker compose up --build` rebuilds the images.

## Run locally for development

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js](https://nodejs.org/) 22 and Yarn 4
(`corepack enable` provides it), and Docker for the database. All commands start in the repository root.

### 1. Start the database

```bash
docker compose up -d db
```

PostgreSQL listens on `localhost:5432`, with database, user and password all `ptm`.

### 2. Import the data

```bash
dotnet run --project backend/Ptm.Api -- import sample-data/sampledata-small.json
```

The path is relative to the folder you run the command from. The command applies pending migrations first, so it
also works on an empty database.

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

Open <http://localhost:5173>. Changes to the frontend code appear in the page without a restart.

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

## Data import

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

The file is streamed and saved in batches of up to 1,000 transformers or 1,000,000 readings, whichever comes first,
each batch in its own transaction, so memory use does not grow with the file size. A transformer is never split
between batches. If the import stops halfway, the batches already saved stay; running it again completes the rest.

A file that is broken as a whole (cut off, empty, or not a JSON array) stops the import with a message that says
after which record it broke, instead of a stack trace. The records before that point are saved, and the command
exits with code 1, so `docker compose` does not start the API on partial data. Fix the file and run the import again.

## Use

The page shows one row per transformer with name, region and health.

- **Search** matches any part of the name, ignoring case.
- **Region** and **health** filters each accept several values; a transformer must match one of the selected regions
  and one of the selected health values.
- Click a **column header** to sort; click again to reverse. Health sorts by severity, from Excellent to Critical.
- **Paging** at the bottom, with 10, 25, 50 or 100 rows per page.
- **Copy link** copies the address of the current view. The search, filters, sorting and page are all in the URL, so
  anyone who opens it sees the same view. The browser's Back button steps back through earlier views.
- **Open tabs stay in sync:** a change in one tab (filters, page, selected transformers, chart range) shows in the
  others. Opening the page without parameters restores the last view; opening a link shows the linked view and makes
  it the saved one.

Below the table, the **Voltage** chart shows one line per selected transformer: the average voltage per time bucket.

- Tick transformers in the table's **Chart** column, or click their name, up to 10. They stay selected while you search, filter or page
  through the table. The chips above the chart show their colours; **✕** removes one from the chart.
- **From** and **To** set the range, as whole days in UTC (both days included). **Latest 7 days** returns to the
  default: the 7 days up to the latest reading of the selected transformers.
- **Buckets:** hourly (ranges up to 31 days), daily or weekly (up to 366 days). A longer range shows a message
  instead of a chart.
- Hover over the chart to see every selected transformer's average, minimum and maximum voltage and number of
  readings for that bucket. A bucket without readings shows as a gap in the line.
- The selection, range and bucket are in the URL too, so **Copy link** shares the chart as well.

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

The backend's voltage tests cover the bucket averages (readings just outside the range not counted), hours without
readings, the default range, and invalid requests.

The frontend tests cover reading and writing the table and chart state in the URL, including links with invalid or
outdated values; the table and the chart keeping each other's URL parameters; and the chart's time buckets (gaps,
weeks starting on Monday). The chart's drawing is left to Chart.js and not tested.

`yarn build` type-checks the frontend before building it.

## API

Base URL: `http://localhost:8080` with Docker, `http://localhost:5000` when run locally. Responses are JSON. Health values are the strings `Excellent`, `Good`, `Fair`,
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

### `GET /api/assets/power-transformers/voltage`

Voltage per time bucket for the line chart, one series per transformer. Bucketing runs in the database
(`date_trunc`, in UTC), so the response size depends on the range and bucket, not on the number of readings.

| Parameter | Description | Default | Limit |
|---|---|---|---|
| `id` | Transformer ids. Repeat for several: `id=1&id=2`. Series come back in this order. | | 1–10 |
| `from` | Start of the range, included, with an offset: `2026-09-01T00:00:00Z` | see below | |
| `to` | End of the range, excluded | see below | |
| `bucket` | `hour`, `day` or `week` (ISO week, from Monday) | `hour` | |

The range is at most 31 days for `hour` buckets (744 points per line) and 366 days for `day` and `week`. Give both
`from` and `to`, or neither: without them the range is the 7 days up to the latest reading of the selected
transformers, so the chart shows data even when the readings stopped before today. The response always contains the
range used.

Each point has the average, minimum and maximum voltage of the readings in the bucket, and their number (`count`), which
shows a bucket that is only partly covered. A bucket without readings is left out rather than returned empty.

Example, without a range (from the sample data, first two points of each series shown):

```http
GET /api/assets/power-transformers/voltage?id=1&id=2&bucket=day
```

```json
{
  "from": "2026-09-23T00:00:00Z",
  "to": "2026-09-30T00:00:00Z",
  "bucket": "Day",
  "series": [
    {
      "id": 1,
      "name": "Oakham Grid T1",
      "points": [
        { "time": "2026-09-23T00:00:00Z", "avg": 34078.5, "min": 32584, "max": 35428, "count": 24 },
        { "time": "2026-09-24T00:00:00Z", "avg": 33914.875, "min": 32604, "max": 35216, "count": 24 }
      ]
    },
    {
      "id": 2,
      "name": "Ditchwick Bulk Supply T4",
      "points": [
        { "time": "2026-09-23T00:00:00Z", "avg": 32242.375, "min": 31181, "max": 33423, "count": 24 },
        { "time": "2026-09-24T00:00:00Z", "avg": 32204.791666666668, "min": 30920, "max": 33264, "count": 24 }
      ]
    }
  ]
}
```

A range over the limit, `from` after `to`, only one of them, an unknown id or more than 10 ids are rejected with `400`
and problem details:

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "Id": ["Unknown transformer ids: 999999."] }
}
```

### `GET /api/health`

`200` with the body `Healthy` when the API runs and can reach the database; `503` with `Unhealthy` otherwise. Docker
Compose uses it to know when the API is ready.

## Project layout

```text
backend/
  Ptm.Api/
    Controllers/     API endpoints
    Transformers/    query parameters, filtering and sorting of the transformer list
    Voltage/         query parameters, limits and SQL of the voltage chart
    Import/          the import command: parsing, validation, de-duplication, bulk writing, report
    Models/          database entities
    Data/            EF Core DbContext
    Migrations/      EF Core migrations
    Dockerfile       image for the API and the import
  Ptm.Api.Tests/     xUnit tests (Testcontainers for PostgreSQL)
frontend/
  src/
    components/table/                 the table; filters/, pagination/ and logic/ (state <-> URL, loading, API calls)
    components/chart/                 the voltage chart (Chart.js) and its controls; logic/ (state <-> URL, buckets, loading)
    components/common/                components not tied to the table: multi-select dropdown, copy link
    composables/useUrlState.ts        keeps a component's state in its own URL parameters and the browser history
    api/http.ts                       shared HTTP helper
    styles/shared.css                 health colours and small shared styles
  Dockerfile, nginx.conf              image: the built page, served by nginx
sample-data/         the small sample data set
docker-compose.yml   database, import, API and frontend
DESIGN.md            design decisions and trade-offs
```
