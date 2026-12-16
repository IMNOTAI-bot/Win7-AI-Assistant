# Development token usage

Each row covers **new work on one update**, not a running total. Input includes cached tokens. Total = input + output. These are DeepSeek Harness development counts, not end-user activity or an estimate of API charges. The app does not read this ledger.

| Update | Local cutoff | Input | Cached input | Uncached input | Output | Total |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| v0.1.0 | 2026-12-16 | 7,889,326 | 7,721,386 | 167,940 | 41,965 | 7,931,291 |
| v0.2.0 | 2026-12-16T15:51:19+08:00 | 3,862,860 | 3,763,248 | 99,612 | 11,873 | 3,874,733 |
<!-- next-update -->

The initial release includes research (1,036,832) and WPF implementation, testing and packaging (6,894,459). It excludes an earlier Python prototype, support, publishing and profile design. The v0.2.0 snapshot covers the English edition through the tested build. A snapshot includes only usage reported by the cutoff. Subsequent documentation, bookkeeping, uploading and release verification are excluded.

## Recording an update

1. Use a fresh development turn for each update. Select **only** the turns for this update in the current Harness session. Never reuse a previous range. For a documentation-only update use a separate ID such as `v0.2.0-docs.1`.
2. After testing and preparing assets, run the maintainer-only helper with Python 3.9+ (example numbers only): `python record_usage.py v0.3.0 41 43`. It reads aggregate counters locally and prints a preview. Use `--snapshot` to explicitly include the latest active turn.
3. Repeat with `--append` to add one row. Check the totals, commit the log with the update, and link it in release notes. Never commit raw usage data, prompts, identifiers or keys. If counts are unavailable, document that rather than inventing a number.

The helper is optional for users and is never run by the app or the build. The `-release` build checks that the release version has an entry.
