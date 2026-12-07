# Design

## Storing voltage readings at scale

Voltage readings are stored one row per reading in `voltage_readings (transformer_id, timestamp, voltage real)`, with the primary key `(transformer_id, timestamp) INCLUDE (voltage)`. The key prevents duplicate readings on re-import and serves the chart query "readings of transformer X between two times"; the included voltage lets that query answer from the index alone (see below).

Measured on the sample data, most of the space is PostgreSQL's overhead rather than the readings themselves: every row carries a header, and the primary key adds an index entry for each row. The values are a small part of the total. At production scale, with about 100,000 transformers and years of hourly readings, this row and index overhead is what makes storage large, not the voltages.

**Chart query speed:** measured on a generated data set of 1,000 transformers over three years of hourly readings (26 million rows), the covering key made the chart queries several times faster, most of all with a cold cache. With a key of only `(transformer_id, timestamp)`, the index lookup is fast, but reading the rows is slow: one transformer's readings are spread over many table pages, shared with other transformers. The covering key, `(transformer_id, timestamp) INCLUDE (voltage)`, lets the chart query be answered from the index alone, at the cost of a larger index. The import is not measurably slower: parsing the JSON takes most of the time, and a freshly loaded table has no free space for in-place (HOT) updates anyway. EF Core cannot express `INCLUDE` on a key, so the `CoverVoltageInPrimaryKey` migration sets it with SQL. That rebuilds the key in one statement, which locks the table while the index is built. This is fine for the sample, but on a production table the new index would be built first with `CREATE UNIQUE INDEX CONCURRENTLY`.

**Longer ranges:** with years of data, a daily rollup table (average, minimum, maximum and count per transformer and day), updated by the import, would serve the day and week buckets exactly from 24 times fewer rows; hourly buckets would keep reading the raw readings.

### Considered: lossy approximation with an error bound

Storing a fitted curve or a few kept points per day, with a maximum error, would save space. On this data the error needed for a useful saving is about the width of the band that grid voltage is regulated within, and the largest errors fall on voltage dips, which are what monitoring is meant to show. The averages per time bucket would also become approximate, and the raw readings could not be recovered.

**Decision:** store raw readings, without loss. For production, lossless time-series compression, e.g. TimescaleDB, a PostgreSQL extension, should reduce the storage cost while queries keep seeing one row per reading. The saving is estimated, not yet measured. Lossy approximation would suit smooth signals with a tolerance larger than the sensor noise, which this data is not.

## Import in batches

The import reads the file as a stream and saves it in batches, each in its own transaction. A batch ends after the
transformer that reaches its limit, so a transformer's readings are always checked for duplicates and saved together
with it. Loading a production-sized file in memory, or in one statement and one transaction, would not work.

**Trade-off:** the import is no longer all-or-nothing. If it stops halfway, the batches already committed stay. That is
acceptable because the import is idempotent: running it again leaves the saved data alone and completes the rest. A
file that breaks off (for example an interrupted copy) is handled the same way: the complete records before the break
are saved, the import reports where it stopped and exits with code 1.

Measured on the sample, on files made of the sample repeated under new asset ids, and on a file with 100,000
transformers, each loaded into an empty database. Time grows in step with the number of readings, and memory stays
nearly flat, because only the asset ids already seen are kept in memory to report duplicates across batches. The
report counts add up exactly across batches. API requests on the 100,000-transformer database stayed in the tens of
milliseconds, including the last page of the table.

## Data problems

The data comes from field devices and is not clean. The import never stops for bad data: a record that cannot be used
is skipped and counted with its reason, and one that can be repaired safely is fixed and counted as fixed. The report
prints each count.

| Problem | What the import does |
|---|---|
| Transformer record malformed: not an object, missing or invalid `assetId`, missing name, unknown `health` | Transformer skipped, with its readings |
| Same `assetId` twice | First kept, later ones skipped |
| Stray whitespace in name or region; `health` in another case | Fixed |
| Missing region | Kept, shown as "Unknown" |
| Reading with a bad timestamp, or a voltage that is missing, not a number (`N/A`, `ERR`) or outside the plausible range (0–100,000 V) | Reading skipped |
| Timestamp with or without a time-zone offset | Converted to UTC; no offset means UTC |
| Same timestamp twice, same voltage | One kept |
| Same timestamp twice, different voltages | Both skipped: there is no way to tell which is right |

Skipping a transformer's readings along with it, and skipping both readings when they disagree, is deliberate: an
untrusted reading is worse for monitoring than a gap in the chart.

## Transformer table

`GET /api/assets/power-transformers` does search, filtering, sorting and paging in the database and returns one page
with the total count. Invalid values are rejected with 400 (problem details) rather than silently corrected. The
parameters are listed in the [README](README.md#api).

- **Sorting:** health sorts by severity, not alphabetically. Transformers without a region come last in both
  directions. Every sort ends with the id, so rows with equal values cannot move between pages.
- **Indexes:** a B-tree on `name` serves the default sort, one on `region` serves the region filter, and a trigram GIN
  index (`pg_trgm`) on `name` serves the `ILIKE '%term%'` search, which a B-tree cannot. Health has only five values,
  so an index on it would rarely help.
- **Paging:** offset paging with a total count lets the user jump to any page and stays cheap at this scale. With
  millions of rows, keyset (cursor) paging and an estimated count would replace them.
- **Shareable link:** the table state is in the URL, with the API's parameter names and default values left out.
  Filter, sort and page changes add a browser history entry, so Back works; typing in the search replaces the entry
  instead. A hand-edited link is cleaned up: invalid values fall back to the defaults, and a page past the end shows
  the last page.
- **Tabs in sync, last view restored:** the URL is the source of truth. The table and the chart also save their
  parameters in localStorage, and a page opened without them restores them from there; parameters given in the URL win
  and become the saved view. Other open tabs follow through the browser's `storage` event, updating their URL without
  adding history entries or writing back. So opening a shared link also changes the other open tabs, and a link to the
  default view shows the reader's saved view. If localStorage is unavailable, the page works from the URL alone.
  Readings are never stored there: a response is too large for localStorage, and would go stale after a re-import.
- **Requests:** the search is debounced, and a new request cancels the previous one, so an outdated response cannot
  overwrite a newer one.

## Use of AI tools

Claude Code is used for:

- Code generation
- Researching and comparing solutions
- Checking performance
- Checking for possible failures

## Further improvements

### Caching

The data changes only when the import runs, so the table, regions and voltage responses could be cached with ASP.NET
Core's built-in output caching, one entry per query string. The import runs as a separate process, so it cannot clear
the API's cache directly. Either the entries expire after a short time, such as a minute, or the cache is kept in Redis
and the import clears it when it finishes.

### Authentication

Authentication is out of scope in the brief. Users would sign in through the organization's identity provider with
OpenID Connect, using Microsoft's OpenID Connect and cookie handlers for ASP.NET Core.

### Structured logging

The API and the import log plain text today. Switching the console logger to JSON with the built-in `AddJsonConsole`
would turn values such as import counts and request durations into separate fields, which a log collector can filter
and chart.

### Cloud deployment

A GitHub Actions workflow would build and test the backend and the frontend on every push, and on the main branch build
the Docker images and push them to a registry. The images would run on a managed container service with a managed
PostgreSQL, the connection string given as a secret. The import would run as a one-off job of the same image, and
migrations would run as a separate step before each release instead of at API start.
