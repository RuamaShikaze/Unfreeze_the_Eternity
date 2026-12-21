# Changelog

## 0.1.0

- Added the Enemy Database editor window (`Tools > Unfreeze the Eternity > Enemy Database`).
- Explicit CRUD for every normal column of every table, with primary-key identity, search across all fields and 100-row pages.
- Read-only handling for views, read-only connections and tables without a primary key.
- Added `SqliteDatabase` wrapper (P/Invoke over bundled SQLite 3.53.1 x64): schema introspection, parameterized queries, Insert/Update/Delete.
- Added Chinese field labels for all enemy database tables and views.
- Added lookup dropdowns and foreign-key pickers for enemy tables; open_items priority/status/target_type use table-qualified lookups.
- Added related-data tabs for enemies, enemy intents and enemy attack templates.
