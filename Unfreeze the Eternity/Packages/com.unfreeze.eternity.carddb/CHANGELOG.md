# Changelog

## 0.1.0

- Added the Card Database editor window (`Tools > Unfreeze the Eternity > Card Database`).
- Explicit CRUD for every normal column of every table, with primary-key identity, search across all fields and 100-row pages.
- Added read-only handling for views, read-only connections and tables without a primary key.
- Added `SqliteDatabase` wrapper (P/Invoke over bundled SQLite 3.53.1 x64): schema introspection, parameterized queries, Insert/Update/Delete.
- Added Chinese/UTF-16-safe SQLite access and NULL/empty-string distinction in the editor.
