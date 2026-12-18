# Changelog

## 0.1.0 — 2026-12-18

- Added `Unfreeze.Eternity.Battle.Core` (pure C#): turn/round scheduling, time ruler, card piles, action definitions/effect instructions, damage and shield resolution, triggers, targeting/range/area through the map package, movement (Ghost, links, teleport), enemy intents with movement and speed order, external battle-end hook, structured event log.
- Added `Unfreeze.Eternity.Battle.Characters`: independent counter (逆构) module with prepared queue, capacity/overflow replacement, play takeover, damage-segment interception, round-end purge and mark management.
- Added `Unfreeze.Eternity.Battle.Unity`: battle host MonoBehaviour, config ScriptableObject, debug content and a debug intent planner.
- Added offline build projects and a 64-test console suite.
