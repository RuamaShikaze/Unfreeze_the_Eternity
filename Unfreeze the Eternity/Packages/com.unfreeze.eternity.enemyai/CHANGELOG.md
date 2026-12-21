# Changelog

## 0.2.0 — 2026-12-18

- Added default per-player-turn shield refresh: gained shields accumulate into a runtime refresh value; a TurnStarted/Battle trigger restores living enemies' shields to it unless a future special buff overrides the rule.
- Added optional `IEnemyTauntRangeProvider` so card-defined taunt radii can be supplied to `taunt_first_then_nearest`; absent a provider, taunt targeting keeps the legacy global fallback.
- Added `TauntStatusRangeProvider`, which reads the taunt radius stored in the `taunt` status stacks.
- Made `EnemyAiAttackStep` public and exposed read-only `Region`, `CenterCellId`, `DamageType` and `RotationSteps` for UI preview of locked enemy attack cells.
- Test suite grew to 18 cases (shield refresh, taunt-range filtering, status-stack taunt radius, multi-attack-step coverage).

## 0.1.0 — 2026-12-18

- Added `Unfreeze.Eternity.EnemyAI` pure-C# assembly:
  - `EnemyAiPlanner` implementing `IEnemyIntentPlanner` (aggro, target selection, rule pool, attack-range coverage, attack-center positioning, final attack placement).
  - Data definitions/catalog for enemies, intents, steps, AI rules and attack templates.
  - Runtime state per engine for cooldowns, use counts, last intent and attack damage bonus.
  - Custom intent steps: `EnemyAiAttackStep` (chosen attack center + 6-direction rotation), `EnemyAiGainShieldStep`, `EnemyAiSelfBuffStep`.
  - `EnemyAiSpawner` using `AddUnit` with zero initial shield and definition binding.
  - Generated test content from `敌人库/test.db`.
- Added offline build project `Tools/EnemyAi.Package` and 14-test console project `Tools/EnemyAi.Tests`.
