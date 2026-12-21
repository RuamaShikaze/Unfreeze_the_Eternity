# Changelog

## 0.2.0 — 2026-12-20

- Added shared, stateless effect primitives (`IEffectDefinition` / `EffectDefinition<T>`), parameter objects, `EffectUse`, `EffectRegistry`, `BasicEffects` and `ActionEffectQueries`.
- `ActionDefinition.Effects` is now an ordered list of `EffectUse`; legacy `IEffectInstruction` callbacks remain available through the compatibility entry point.
- Added `generate.cards` resolution by action id through `IActionDefinitionResolver`, with pre-payment runtime validation.
- Added `CounterEffects.MarkCounter` (`counter.mark`) as the reusable 见切 conversion primitive; the card catalog no longer uses a per-card delegate.
- Added id-based composition (`AddEffect(registry, id, parameters)`) with early failure for unknown ids and wrong parameter types/values.
- Migrated the 7 battle-ready test actions to primitive composition; battle core tests are now 102.
- Added `ValueExpression` for composable numeric parameters: constants, `X` (`cost_x`), `played_cards_before`, arithmetic and per-resolution step variables on `EffectContext`; final value conversion floors to `int`.
- Numeric effect parameters (damage, card counts, time-ruler delta, cost-modifier value) now accept expressions via `ValueExpression`-typed overloads while keeping `int` convenience constructors.
- Counter prepared cards retain their `ActionPlayRequest` (movement path and selected hand cards) and reuse it when the enemy attack triggers resolution; a marked movement card now performs its recorded movement at trigger time.
- Implemented the remaining 8 effect primitives: `draw.to_hand_size`, `exhaust.hand_by_tag`, `exhaust.selected_hand`, `counter.increase_capacity`, `move.with_damage`, `time.refund`, `cost.set_instance`, and `summon.unit`; all 21 v0.2 `effect_type` mappings now resolve to implemented definitions.
- Extended existing primitives: `discard.all_hand` can bind discarded count to a step variable; `teleport` can target the action's chosen center cell; `ActionEffectQueries` understands move-with-damage for total steps and Ghost pass-through pathfinding.
- Added supporting mechanics: per-instance cost override (`ActionInstance.InstanceCostOverride`), temporary summoned-unit lifetime with round-end expiry, and taunt radius stored in taunt status stacks.
- Added declarative `EffectUse.Metadata` (`EffectMetadata.Resolve` / `.Trigger`) with trigger events (including new `TriggerType.CardTargeted`), conditions, and trigger durations (`Turn` / `Rounds` / `Battle` / `Permanent`); round-scoped triggers decrement at round end.
- Added `EffectConditions` (`TargetHasStatus`, `TargetDiedFromThisAttack`, `TargetSurvivedThisAttack`) and attack-result flags on `EffectContext`.
- Added higher-order control-flow primitives `sequence.effect`, `conditional.effect`, and `repeat.effect`; nested effects execute in a shared `EffectContext` and `ActionEffectQueries` traverses them recursively.
- `CardTargeted` fires after payment and target resolution, before `CardPlayed` triggers/own effects; triggers installed by the same card do not observe its own event, and matching trigger effects are deferred until the card finishes resolving (see below).
- Synced X-cost and cost-modifier rules: modifiers apply to a fractional pre-modification X, normal X-cost actions spend the remaining ruler, set-to-zero yields cost 0 and X 0, and all modified costs floor only at the end. Added `CalculateXValue` and changed X values (`EffectContext.X`, `ActionPlayContext.XValue`, `ActionInstance.LockedX`) to `double`.
- Added `ActionDefinition.PlayRestriction` (`PlayRestrictionKind.DrawPileEmpty`) with pre-payment checks via `BattleEngine.GetPlayRestrictionFailure`.
- Added `ActionDefinition.RangeFormula` / `ActionRangeFormula.SelectedCardCount` for pre-target dynamic range, evaluated from `ActionPlayRequest.SelectedCardIds` with card-instance context.
- Added open landing-cell prevalidation for summon and target-cell teleport actions (`ActionEffectQueries.RequiresOpenTargetCell`); `ActionTargeting` rejects occupied or impassable landing cells before payment.
- Equipment triggers are removed when their source card leaves the attached zone (`TriggerRegistry.RemoveBySource`, invoked by `CardPileService`).
- `CardTargeted` triggers are now target-bound, are evaluated when the target is selected, and execute their effects after the targeting card finishes resolving; repeated installations for the same source definition/effect/target extend the existing trigger's rounds.
- Reapplying a status through `ApplyStatusEffect` extends the remaining rounds additively without creating a second status instance or adding stacks.
- Added `ActionEffectQueries.GetHandSelectionRequirement` and `ActionHandSelectionRequirement` as the single UI entrance for cards that consume selected hand cards.
- Added `SummonUnitTemplate`, `Decoy` (1 HP, taunt radius 2, 2 rounds), a template-based `SummonUnitParameters` constructor, and the `OnSummoned` hook for future summon variants.

## 0.1.0 — 2026-12-18

- Added `Unfreeze.Eternity.Battle.Core` (pure C#): turn/round scheduling, time ruler, card piles, action definitions/effect instructions, damage and shield resolution, triggers, targeting/range/area through the map package, movement (Ghost, links, teleport), enemy intents with movement and speed order, external battle-end hook, structured event log.
- Added `Unfreeze.Eternity.Battle.Characters`: independent counter (逆构) module with prepared queue, capacity/overflow replacement, play takeover, damage-segment interception, round-end purge and mark management.
- Added `Unfreeze.Eternity.Battle.Unity`: battle host MonoBehaviour, config ScriptableObject, debug content and a debug intent planner.
- Added offline build projects and a 64-test console suite.
