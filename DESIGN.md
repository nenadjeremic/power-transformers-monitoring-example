# Design

## Storing voltage readings at scale

Voltage readings are stored one row per reading in `voltage_readings (transformer_id, timestamp, voltage real)`, with the primary key `(transformer_id, timestamp) INCLUDE (voltage)`. The key prevents duplicate readings on re-import and serves the chart query "readings of transformer X between two times"; the included voltage lets that query answer from the index alone (see below).

Measured on the sample data (716,295 readings): the table takes about 52 bytes per reading and the index about 32 (about 46 since the voltage is included in it, measured on a file 10 times the sample), roughly 98 bytes in total. Most of that is PostgreSQL's per-row and per-index-entry overhead, not data. At production scale (100,000 transformers × 5 years ≈ 4.4 billion readings) this would be roughly 430 GB, so the per-row overhead, not the data, dominates storage.

**Chart query speed**, measured on 1,000 generated transformers × 3 years of hourly readings (26 M rows), stored in arrival order (every transformer's reading for one hour, then the next hour):

| Request | Key without voltage: cold / warm cache | Covering key (current): cold / warm |
|---|---|---|
| Largest allowed: 10 transformers, 366 days, daily buckets (87,840 readings) | 825 ms / 110 ms | 54 ms / 42 ms |
| 10 transformers, 31 days, hourly buckets (7,440 readings) | 58 ms / 17 ms | 16 ms / 4 ms |

With a key of only `(transformer_id, timestamp)`, the index lookup is cheap but the time goes into reading the table, because one transformer's year of readings is spread over ~8,800 pages shared with other transformers. A covering primary key, `(transformer_id, timestamp) INCLUDE (voltage)`, turns the query into an index-only scan for 30–40% more index size. It does not slow the import: importing 7.2 million readings took the same time with either key (within 2%: about 48 s for a first load, 21 s for an unchanged re-import, 24 s with 10% of the voltages changed), because parsing the JSON dominates and a freshly loaded table has no free page space for in-place (HOT) updates anyway. EF Core cannot express `INCLUDE` on a key, so the `CoverVoltageInPrimaryKey` migration sets it with SQL. It rebuilds the key in one statement, which locks the table while the index is built: seconds for the sample, but a production table would get the new index with `CREATE UNIQUE INDEX CONCURRENTLY` first.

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

## Import in batches

The import streams the file and saves it in batches of up to 1,000 transformers or 1,000,000 readings, whichever comes first, each in its own transaction. Holding a whole production file (100,000 transformers × years of readings, billions of readings) in memory, or upserting it in one statement and one transaction, would not work. A batch ends after the transformer that reaches a limit, so a transformer's readings are always de-duplicated and saved together with it.

**Trade-off:** the import is no longer all-or-nothing. If it stops halfway, the batches already committed stay. This is acceptable because the import is idempotent: running it again leaves the saved data alone and completes the rest. The same holds for a file that breaks off (e.g. an interrupted copy): the import saves the complete records before the break, reports where it stopped and exits with code 1.

Measured with the sample and with files made of the sample repeated under new asset ids (so with the same data problems), each into an empty database:

| File | Readings saved | First import | Same file again | Peak memory |
|---|---|---|---|---|
| Sample: 500 transformers | 716,295 | 7.5 s | 4.3 s | 164 MB |
| 10 × sample: 5,000 transformers | 7.2 million | 47–50 s | 21 s | 233 MB |
| 20 × sample: 10,000 transformers | 14.3 million | 96 s | 44 s | 256 MB |
| 200 × sample: 100,000 transformers | 143.3 million | 16 min 9 s | 7 min 6 s | 323 MB |

Time grows linearly with the readings (about 6,300 transformers per minute from start to end of the 100,000 run), while memory stays nearly flat; the small growth is the set of asset ids already seen, kept to report duplicates across batches. The report was exactly 20 and 200 times the sample's, reason by reason, so the counts add up correctly over the batches. The 100,000-transformer database took 12 GB (readings table 7.1 GB, primary key 5.5 GB); PostgreSQL itself stayed below 520 MB of memory.

With those 100,000 transformers and 143 million readings, every API request stayed under 50 ms (median of 3, warm cache): a table page 10 ms, search with a sort 39 ms, the last of 4,000 pages 47 ms (the offset skips 99,975 rows), and the largest hourly chart (10 transformers × 31 days) 25 ms.

## Data problems

The data comes from field devices and is not clean. Bad data never stops the import: a record or reading that cannot be used is skipped and counted with its reason, and one that can be repaired safely is fixed and counted as fixed. The report prints every count.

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

Skipping a transformer's readings with it, and skipping both readings when the voltages disagree, are deliberate: a
reading that cannot be trusted is worse for monitoring than a gap in the chart.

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
- **Offset paging and the total count:** simple and lets the user jump to any page. At 100,000 rows the count and deep offsets are still cheap (the last of 4,000 pages took 47 ms with the full 100,000-transformer import). With millions of rows, keyset (cursor) paging and an estimated count would replace them.
- **Shareable link:** the table state is kept in the URL with the same parameter names as the API, leaving out default values. Changes to filters, sort and page add a browser history entry, so Back works; typing in the search replaces the entry instead of adding one per keystroke. A hand-edited or outdated link is cleaned up: invalid values fall back to the defaults, and a page past the end shows the last page.
- **Tabs in sync, last view restored:** the URL stays the source of truth; each part of the view (the table, the chart with its selected transformers) also saves its query string in localStorage on every change. A page opened without any of that part's parameters restores it from there; a part given in the URL wins and becomes the saved view, so a link that only selects transformers still keeps the reader's own table filters. Other open tabs follow through the browser's `storage` event, which fires only in the tabs that did not write: they apply the change and replace their URL, so it adds no Back entry there and is not written back. The stored text goes through the same parsing as a link, so an outdated value is cleaned up the same way. Consequences: opening a shared link also changes the other open tabs, and a link to the default view (no parameters) shows the reader's saved view instead. If localStorage is unavailable, the page works from the URL alone. Readings are not stored there: a response can be ~700 KB against a ~5 MB limit, and would go stale after a re-import.
- **Requests:** the search is debounced (300 ms), and a new request cancels the previous one, so a slow, outdated response cannot overwrite a newer one.

## Use of AI tools

Claude Code is used for:

- Code generation
- Researching and comparing solutions
- Checking performance
- Checking for possible failures
