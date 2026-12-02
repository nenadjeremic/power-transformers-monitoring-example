# Design

## Storing voltage readings at scale

Voltage readings are stored one row per reading in `voltage_readings (transformer_id, timestamp, voltage real)`, with the primary key `(transformer_id, timestamp)`. The key prevents duplicate readings on re-import and serves the chart query "readings of transformer X between two times".

Measured on the sample data (716,295 readings): the table takes about 52 bytes per reading and the index about 32, roughly 84 bytes in total. Most of that is PostgreSQL's per-row and per-index-entry overhead, not data. At production scale (100,000 transformers × 5 years ≈ 4.4 billion readings) this would be roughly 370 GB, so the per-row overhead, not the data, dominates storage.

### Considered: lossy approximation with an error bound

One way to store less is to replace the raw values with an approximation plus its maximum error: a polynomial per day, or straight-line segments that only keep the points needed to stay within a given error (the "swinging door" method used by industrial data historians). Measured on the sample data:

| Method | Size reduction | Error |
|---|---|---|
| Polynomial per day, degree 3 | 4.8× | max error per day: median 701 V, 95% of days below 4,087 V |
| Polynomial per day, degree 8 | 2.4× | median 608 V, 95% of days below 3,554 V |
| Line segments, max error 250 V (0.8%) | 1.6× | ≤ 250 V |
| Line segments, max error 1,000 V (3%) | 4.2× | ≤ 1,000 V |

Line-segment figures are before storing the timestamps of the kept points, which reduces the saving further.

The signal is too noisy for this: the voltage changes by a median of 366 V from hour to hour, and 5% of changes exceed 2,300 V. A useful size reduction needs an error of 3% or more, about the width of the band that grid voltage is regulated within. The largest errors also fall on voltage dips, which are what monitoring is meant to show. In addition, the required average per time bucket would become approximate, and the raw readings could not be recovered.

**Decision:** store raw readings, without loss. For production, the storage problem is better solved with lossless time-series compression, e.g. TimescaleDB, a PostgreSQL extension: delta encoding of the voltages (a typical hour-to-hour change fits in about 10–11 bits) and of the regular hourly timestamps should bring a reading to an estimated 1.5–2 bytes with no error (not yet measured), while queries keep seeing one row per reading. Lossy approximation would suit smooth signals with an agreed tolerance larger than the sensor noise, which this data is not.

## Transformer table

`GET /api/assets/power-transformers` does search, filtering, sorting and paging in the database and returns one page with the total count:

| Parameter | Meaning | Limit / default |
|---|---|---|
| `search` | case-insensitive substring of the name (`%` and `_` are matched literally) | max 100 characters |
| `region` | repeatable, any of the given regions | max 50 values |
| `health` | repeatable, any of `Excellent`, `Good`, `Fair`, `Poor`, `Critical` | |
| `sort`, `dir` | `name` / `region` / `health`, `asc` / `desc` | `name`, `asc` |
| `page`, `pageSize` | 1-based page | page size 1–100, default 25 |

Invalid values are rejected with 400 (problem details) rather than silently corrected. `GET /api/assets/power-transformers/regions` lists the regions for the filter.

- **Sort order:** health sorts by severity (Excellent → Critical), not alphabetically. Transformers without a region come last in both directions. Every sort ends with the id, so rows with equal values cannot move between pages.
- **Indexes:** a B-tree on `name` serves the default sort (the first page is read straight from the index); a B-tree on `region` serves the region filter; a trigram GIN index (`pg_trgm`) on `name` serves the `ILIKE '%term%'` search, which a B-tree cannot. Health has only five values, so an index on it would rarely be used. Checked with 100,000 generated transformers: each of these queries took about 1 ms.
- **Offset paging and the total count:** simple and lets the user jump to any page. At 100,000 rows the count and deep offsets are still cheap. With millions of rows, keyset (cursor) paging and an estimated count would replace them.
- **Shareable link:** the table state is kept in the URL with the same parameter names as the API, leaving out default values. Changes to filters, sort and page add a browser history entry, so Back works; typing in the search replaces the entry instead of adding one per keystroke. A hand-edited or outdated link is cleaned up: invalid values fall back to the defaults, and a page past the end shows the last page.
- **Requests:** the search is debounced (300 ms), and a new request cancels the previous one, so a slow, outdated response cannot overwrite a newer one.

## Use of AI tools

Claude Code is used for:

- Code generation
- Researching and comparing solutions
- Checking performance
- Checking for possible failures
