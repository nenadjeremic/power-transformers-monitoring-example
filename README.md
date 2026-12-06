# Power Transformers Monitoring

Imports power transformers and their hourly voltage readings from a JSON file into PostgreSQL, serves them through
an ASP.NET Core API, and shows them in a Vue 3 page as a table and a line chart. Design decisions and trade-offs are
in [DESIGN.md](DESIGN.md).

Stack: C# / .NET 10 with ASP.NET Core and EF Core, Vue 3 with TypeScript and Vite, PostgreSQL 18.

## Run with Docker

Needs only [Docker](https://docs.docker.com/get-docker/) with Compose. In the repository root:

```bash
docker compose up
```

Open <http://localhost:8080> when it is ready (`docker compose up --wait` returns, or `api` reports healthy). Compose
starts PostgreSQL, runs the import, then starts the API and the page. On an empty database, the first start with the
full data set (500 transformers, 716,295 readings) took about 20 seconds here.

The import runs on every `docker compose up`. A second run with the same file changes nothing. Its report is in
`docker compose logs import`.

To import another file, such as the full data set:

```bash
DATA_FILE=/path/to/sampledata.json docker compose up
```

Settings, as environment variables or in a `.env` file next to `docker-compose.yml`:

| Variable | Default | Meaning |
|---|---|---|
| `DATA_FILE` | `./sample-data/sampledata-small.json` | The JSON file to import |
| `WEB_PORT` | `8080` | Host port of the page (and the API behind it) |
| `DB_PORT` | `5432` | Host port of PostgreSQL, for local development and database tools |

`docker compose down` stops everything; `docker compose down -v` also deletes the database. After changing the code,
`docker compose up --build` rebuilds the images.

## Run locally for development

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js](https://nodejs.org/) 22, Yarn 4
(`corepack enable` provides it) and Docker, for the database.

1. **Start the database**

   ```bash
   docker compose up -d db
   ```

   PostgreSQL listens on `localhost:5432`, with database, user and password all `ptm`.

2. **Import the data**

   ```bash
   cd backend/Ptm.Api
   dotnet run -- import ../../sample-data/sampledata-small.json
   ```

   Run it from the project folder: `dotnet run` uses that folder as its working directory, so the path is relative to
   it. The command applies pending migrations first.

3. **Start the API** (from the repository root)

   ```bash
   dotnet run --project backend/Ptm.Api
   ```

   The API listens on port 5000.

4. **Start the frontend**

   ```bash
   cd frontend
   yarn install
   yarn dev
   ```

   Open <http://localhost:5173>. Changes to the frontend code appear in the page without a restart.

## Data import

The import inserts new transformers and readings, updates the ones that changed and leaves identical ones alone, so
running it again is safe. With Docker Compose it runs at start-up; locally it is the command in step 2. Its report is
printed at the end, and the rules for bad data are in [DESIGN.md](DESIGN.md#data-problems).

## Use

- The table lists transformers with name, region and health. **Search** matches any part of the name, ignoring case.
  The **region** and **health** filters each take several values. Click a column header to sort; health sorts by
  severity. Paging offers 10, 25, 50 or 100 rows per page.
- Tick transformers in the **Chart** column (up to 10) to show them in the voltage chart below, one line each. Their
  selection stays while you search, filter or page.
- **From** and **To** set the range, as whole days in UTC (both included). **Latest 7 days** resets it to the default:
  the 7 days up to the latest reading of the selected transformers. Buckets are hourly (up to 31 days), daily or weekly
  (up to 366 days); a longer range shows a message instead of a chart.
- The search, filters, sorting, page, selection, range and bucket are all in the URL. **Copy link** shares the view,
  and anyone who opens it sees the same one. Open tabs stay in sync.

## Test

```bash
# Backend: needs Docker running
dotnet test --project backend/Ptm.Api.Tests

# Frontend
cd frontend
yarn test
```

- **Backend** (xUnit): starts its own PostgreSQL 18 container with [Testcontainers](https://dotnet.testcontainers.org/),
  separate from the one in `docker-compose.yml`. It covers the import (bad data is skipped and reported, re-importing
  creates no duplicates, a changed file updates rows), the transformer API (paging, search, filters, sorting, invalid
  parameters) and the voltage API (bucket averages, default range, invalid requests).
- **Frontend** (Vitest): reading and writing the table and chart state in the URL, including invalid or outdated links.

`yarn build` type-checks the frontend before building it.

## API

Base URL: `http://localhost:8080` with Docker, `http://localhost:5000` when run locally. Responses are JSON. Invalid
parameters return `400 Bad Request` with problem details naming each parameter.

### `GET /api/assets/power-transformers`

One page of transformers, with search, filters, sorting and paging done in the database. The response has `items`
(`id`, `assetId`, `name`, `region`, `health`), `total` (all matching transformers, not just this page), `page` and `pageSize`.

| Parameter | Description | Default | Limit |
|---|---|---|---|
| `search` | Part of the name, any case | | 100 characters |
| `region` | Only these regions; repeat for several | all | 50 values |
| `health` | Only these values (`Excellent`, `Good`, `Fair`, `Poor`, `Critical`); repeat for several | all | |
| `sort` | `name`, `region` or `health` (by severity) | `name` | |
| `dir` | `asc` or `desc` | `asc` | |
| `page` | Page number, from 1 | `1` | |
| `pageSize` | Rows per page | `25` | 1–100 |

### `GET /api/assets/power-transformers/regions`

The regions that at least one transformer has, for the region filter.

### `GET /api/assets/power-transformers/voltage`

Voltage per time bucket for the line chart: one series per transformer, each with `id`, `name` and `points`. A point
has `time`, `avg`, `min`, `max` and `count` (the readings in the bucket). Buckets without readings are left out.

| Parameter | Description | Default | Limit |
|---|---|---|---|
| `id` | Transformer ids; repeat for several | | 1–10 |
| `from`, `to` | Range, with an offset, e.g. `2026-09-01T00:00:00Z`; `to` is excluded. Give both or neither | last 7 days of data | 31 days for `hour`, 366 days for `day` and `week` |
| `bucket` | `hour`, `day` or `week` (ISO week, from Monday) | `hour` | |

### `GET /api/health`

`200` with `Healthy` when the API can reach the database; `503` with `Unhealthy` otherwise.

## Project layout

```text
backend/Ptm.Api/        the API and the import command (Controllers, Import, Transformers, Voltage, Migrations)
backend/Ptm.Api.Tests/  backend tests
frontend/               Vue 3 page (src/), built and served by nginx in Docker
sample-data/            the small sample data set
docker-compose.yml      database, import, API and frontend
DESIGN.md               design decisions and trade-offs
```
