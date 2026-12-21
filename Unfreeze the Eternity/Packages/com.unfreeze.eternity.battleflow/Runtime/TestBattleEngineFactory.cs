using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.EnemyAI;
using Unfreeze.Eternity.Map;

namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// Builds the test battle: TestMap1, TestBattleConfigAsset's hero and enemies, EnemyAiPlanner
    /// and either the configured deck or an explicit ordered deck of action ids. No Unity
    /// GameObjects are created here.
    /// </summary>
    public static class TestBattleEngineFactory
    {
        public static BattleEngine Create(
            TestBattleConfigAsset config,
            out EnemyAiPlanner planner,
            out CounterModule counter,
            out Dictionary<int, string> enemyIdByUnitId)
        {
            return Create(config, out planner, out counter, out enemyIdByUnitId, null);
        }

        /// <summary>
        /// Builds the test battle. When <paramref name="deckActionIds"/> is non-null it replaces
        /// <see cref="TestBattleConfigAsset.deck"/> as the ordered draw pile; each id is resolved
        /// through <see cref="ActionCatalog"/>. Pass null to use the configured deck.
        /// </summary>
        public static BattleEngine Create(
            TestBattleConfigAsset config,
            out EnemyAiPlanner planner,
            out CounterModule counter,
            out Dictionary<int, string> enemyIdByUnitId,
            IReadOnlyList<string> deckActionIds)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }
            HexMap map = config.CreateMap();
            BattleRules rules = config.CreateRules();
            var engine = new BattleEngine(map, rules, new SeededRandom(config.randomSeed));
            engine.SetActionDefinitionResolver(ActionCatalogDefinitionResolver.Instance);
            counter = new CounterModule(engine, 1);
            enemyIdByUnitId = new Dictionary<int, string>();

            RequireStandableCell(map, config.heroStartCellId, "heroStartCellId");
            engine.AddPlayer(config.heroName, config.heroMaxHp, 0, config.heroStartCellId);

            EnemyAiCatalog catalog = EnemyAiTestContent.CreateCatalog();
            planner = new EnemyAiPlanner(catalog, new TauntStatusRangeProvider());
            engine.SetIntentPlanner(planner);
            if (config.enemySpawns != null)
            {
                for (int i = 0; i < config.enemySpawns.Count; i++)
                {
                    TestBattleConfigAsset.EnemySpawn spawn = config.enemySpawns[i];
                    if (spawn == null || string.IsNullOrEmpty(spawn.enemyId))
                    {
                        throw new InvalidOperationException("Enemy spawn #" + i + " has no enemyId.");
                    }
                    EnemyDefinition enemy;
                    if (!catalog.TryGetEnemy(spawn.enemyId, out enemy))
                    {
                        throw new InvalidOperationException(
                            "EnemyAI test catalog has no enemy '" + spawn.enemyId + "'.");
                    }
                    RequireStandableCell(map, spawn.cellId, "enemySpawns[" + i + "].cellId");
                    BattleUnit unit = EnemyAiSpawner.Spawn(engine, planner, spawn.enemyId, spawn.cellId);
                    enemyIdByUnitId[unit.Id] = spawn.enemyId;
                }
            }

            Dictionary<string, ActionDefinition> actions = ActionCatalog.CreateSupportedDefinitionMap();
            if (deckActionIds != null)
            {
                for (int i = 0; i < deckActionIds.Count; i++)
                {
                    string actionId = deckActionIds[i];
                    ActionDefinition definition;
                    if (string.IsNullOrEmpty(actionId) || !actions.TryGetValue(actionId, out definition))
                    {
                        throw new InvalidOperationException(
                            "The runtime action catalog has no battle definition for action '" +
                            (actionId ?? string.Empty) + "'.");
                    }
                    engine.Cards.CreateCardInDrawPile(definition);
                }
            }
            else if (config.deck != null)
            {
                for (int i = 0; i < config.deck.Count; i++)
                {
                    TestBattleConfigAsset.DeckEntry entry = config.deck[i];
                    if (entry == null || string.IsNullOrEmpty(entry.actionId))
                    {
                        throw new InvalidOperationException("Deck entry #" + i + " has no actionId.");
                    }
                    ActionDefinition definition;
                    if (!actions.TryGetValue(entry.actionId, out definition))
                    {
                        throw new InvalidOperationException(
                            "The runtime action catalog has no battle definition for action '" + entry.actionId + "'.");
                    }
                    if (entry.count < 0)
                    {
                        throw new InvalidOperationException(
                            "Deck entry '" + entry.actionId + "' has a negative count.");
                    }
                    for (int copy = 0; copy < entry.count; copy++)
                    {
                        engine.Cards.CreateCardInDrawPile(definition);
                    }
                }
            }
            return engine;
        }

        private static void RequireStandableCell(HexMap map, int cellId, string fieldName)
        {
            HexCell cell;
            if (!map.TryGetCell(cellId, out cell))
            {
                throw new InvalidOperationException(fieldName + " references missing cell " + cellId + ".");
            }
            if (!cell.IsPlayable || !cell.IsPassable)
            {
                throw new InvalidOperationException(
                    fieldName + " references cell " + cellId + " which is not playable/passable.");
            }
        }
    }
}
