using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.BattleFlow;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.EnemyAI;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Run;

namespace Unfreeze.Eternity.BattleFlow.Editor
{
    /// <summary>
    /// Batch entry points used to validate BattleTest1 without touching the open editor:
    /// BuildScene, then BuildAndVerifyScene.
    /// </summary>
    public static class TestBattleBatch
    {
        private const string LogPath = "Logs/testbattle_selftest.log";

        public static void BuildScene()
        {
            try
            {
                TestBattleSceneBuilder.BuildAndSaveScene(false);
                Debug.Log("[TestBattleBatch] Scene built: " + TestBattleSceneBuilder.ScenePath);
            }
            catch (Exception exception)
            {
                Debug.LogError("[TestBattleBatch] Build failed: " + exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        public static void BuildAndVerifyScene()
        {
            var result = new StringBuilder();
            try
            {
                TestBattleSceneBuilder.BuildAndSaveScene(false);
                EditorSceneManager.OpenScene(TestBattleSceneBuilder.ScenePath, OpenSceneMode.Single);

                TestBattleConfigAsset config = AssetDatabase.LoadAssetAtPath<TestBattleConfigAsset>(
                    TestBattleSceneBuilder.ConfigPath);
                Require(config != null, "TestBattle1.asset was not created.");
                Require(config.mapAsset != null && config.mapAsset.MapId == "TestMap1",
                    "Test battle is not using TestMap1.");
                Require(config.enemySpawns != null && config.enemySpawns.Count == 2,
                    "The default enemy lineup should have two EnemyAI test enemies.");
                Require(config.heroStartCellId == TestBattleSceneBuilder.DefaultHeroStartCellId,
                    "Unexpected hero start cell.");

                BattleHost host = UnityEngine.Object.FindObjectOfType<BattleHost>();
                Require(host != null, "BattleHost is missing in BattleTest1.");
                SerializedObject hostSerialized = new SerializedObject(host);
                Require(hostSerialized.FindProperty("useExternalEngine").boolValue,
                    "BattleHost.useExternalEngine should be true.");
                Require(!hostSerialized.FindProperty("startOnStart").boolValue,
                    "BattleHost.startOnStart should be false.");
                Require(!hostSerialized.FindProperty("runScriptedDemo").boolValue,
                    "BattleHost.runScriptedDemo should be false.");

                TestBattleRuntime runtime = UnityEngine.Object.FindObjectOfType<TestBattleRuntime>();
                Require(runtime != null, "TestBattleRuntime is missing in BattleTest1.");
                Require(runtime.Config == config, "TestBattleRuntime config reference is not wired.");
                Require(host.Engine == null, "External host should not build a debug engine.");
                Require(Camera.main != null, "Main Camera is missing.");
                BattleCameraRig cameraRig = Camera.main.GetComponent<BattleCameraRig>();
                Require(cameraRig != null, "Main Camera has no BattleCameraRig.");
                GameObject preview = GameObject.Find(TestBattleSceneBuilder.PreviewName);
                Require(preview != null, "Editor preview root is missing.");

                BattleEngine engine = runtime.BuildBattle();
                Require(engine != null, "TestBattleRuntime.BuildBattle returned null.");
                Require(ReferenceEquals(host.Engine, engine),
                    "BattleHost.Engine was not installed with the externally built engine.");
                Require(host.Counter != null, "BattleHost.Counter was not installed.");
                Require(engine.Map.Id == "TestMap1", "Engine map is not TestMap1.");
                Require(engine.Player != null && engine.Player.Name == "test_hero" &&
                        engine.Player.MaxHp == 50 && engine.Player.Hp == 50,
                    "Hero should be test_hero with 50 HP.");
                Require(engine.Player.CellId == config.heroStartCellId,
                    "Hero was not placed on the configured start cell.");
                Require(engine.Units.Count == 3, "Expected hero + two enemies, got " + engine.Units.Count + ".");
                Require(engine.Cards.DrawPile.Count == 10,
                    "Expected the 10-card test deck, got " + engine.Cards.DrawPile.Count + ".");
                Require(engine.Cards.DrawPile.Count > 0, "Draw pile is empty.");
                Require(CountCards(engine.Cards.DrawPile, "01002") == 3, "Test deck 01002 count should be 3.");
                Require(CountCards(engine.Cards.DrawPile, "01001") == 1, "Test deck 01001 count should be 1.");
                Require(CountCards(engine.Cards.DrawPile, "01009") == 4, "Test deck 01009 count should be 4.");
                Require(CountCards(engine.Cards.DrawPile, "01028") == 1, "Test deck 01028 count should be 1.");
                Require(CountCards(engine.Cards.DrawPile, "01014") == 1, "Test deck 01014 count should be 1.");
                for (int i = 0; i < engine.Cards.DrawPile.Count; i++)
                {
                    ActionDefinition cardDefinition = engine.Cards.DrawPile[i].Definition;
                    ActionDefinition catalogDefinition;
                    Require(ActionCatalog.TryGetDefinition(cardDefinition.Id, out catalogDefinition) &&
                            ReferenceEquals(cardDefinition, catalogDefinition),
                        "Deck card '" + cardDefinition.Id + "' is not the shared ActionCatalog definition.");
                }

                TestBattleConfigAsset.EnemySpawn firstSpawn = config.enemySpawns[0];
                TestBattleConfigAsset.EnemySpawn secondSpawn = config.enemySpawns[1];
                Require(engine.Map.TryGetCell(firstSpawn.cellId, out HexCell firstEnemyCell) &&
                        engine.Map.TryGetCell(secondSpawn.cellId, out HexCell secondEnemyCell),
                    "Configured enemy spawn cells are missing on TestMap1.");

                Transform runtimeBattle = FindDirectChild(runtime.transform, "Runtime Battle");
                Require(runtimeBattle != null, "Runtime Battle root was not created.");
                Transform cellsRoot = FindDirectChild(runtimeBattle, "Cells");
                Require(cellsRoot != null, "Runtime cells root was not created.");
                int expectedCells = CountMapCells(engine.Map);
                Require(cellsRoot.childCount == expectedCells,
                    "Runtime cell count " + cellsRoot.childCount + " != map cell count " + expectedCells + ".");
                for (int i = 0; i < cellsRoot.childCount; i++)
                {
                    Transform cellTransform = cellsRoot.GetChild(i);
                    Require(cellTransform.name.StartsWith("Cell_"), "Runtime cell name violates Cell_<id>_<kind>: " +
                                                                     cellTransform.name);
                    Require(cellTransform.GetComponentInChildren<Collider>(true) != null,
                        "Runtime cell " + cellTransform.name + " has no collider.");
                }
                Transform runtimeUnits = FindDirectChild(runtimeBattle, "Units");
                Require(runtimeUnits != null, "Runtime units root was not created.");
                Require(runtimeUnits.childCount == 3,
                    "Expected 3 unit prefab views, got " + runtimeUnits.childCount + ".");
                Require(cameraRig.FollowTarget != null, "Camera is not following the player unit.");
                Require(cameraRig.FollowTarget.name.EndsWith("_" + engine.Player.Name),
                    "Camera follow target is not the player view.");
                Require((cameraRig.OrbitFocus - cameraRig.FollowTarget.position).sqrMagnitude < 0.0001f,
                    "Camera orbit focus is not on the player.");
                Require(cameraRig.FollowTarget.GetComponentInChildren<Renderer>(true) != null,
                    "Camera follow target has no unit prefab visual.");

                // Verify that the generated pick collider is hit by a downward ray. Hide the editor
                // preview first so the hit can only come from the runtime cells.
                preview.SetActive(false);
                Physics.SyncTransforms();
                Require(TryHitCell(engine, config.heroStartCellId), "Downward ray did not hit the hero's runtime cell.");

                runtime.StartBattle();
                Require(engine.Phase == BattlePhase.PlayerTurn, "StartBattle did not enter PlayerTurn.");
                Require(engine.TurnNumber == 1, "StartBattle did not enter turn 1.");
                Require(engine.TimeRuler.Current == 50, "Time ruler should be 50 at turn start.");
                Require(engine.Cards.Hand.Count == 5, "Opening hand should contain 5 cards.");
                Require(engine.Cards.Hand[0].Definition.Id == "01028" &&
                        engine.Cards.Hand[1].Definition.Id == "01014" &&
                        engine.Cards.Hand[2].Definition.Id == "01002" &&
                        engine.Cards.Hand[3].Definition.Id == "01009" &&
                        engine.Cards.Hand[4].Definition.Id == "01001",
                    "Opening hand order does not match the configured test deck.");

                List<BattleUnit> enemies = engine.GetAliveEnemies();
                Require(enemies.Count == 2, "Expected two living enemies after StartBattle.");
                for (int i = 0; i < enemies.Count; i++)
                {
                    Require(enemies[i].CurrentIntent != null,
                        "Enemy '" + enemies[i].Name + "' has no locked intent. Check spawn cells/aggro.");
                    result.AppendLine("Enemy #" + enemies[i].Id + " " + enemies[i].Name + " at cell " +
                                      enemies[i].CellId + " intent=" + enemies[i].CurrentIntent.Name);
                }

                ActionInstance kanpo = FindInHand(engine, "01028");
                Require(kanpo != null, "看破 is not in the opening hand.");
                engine.PlayCard(kanpo.InstanceId);
                ActionInstance nakato = FindInHand(engine, "01014");
                Require(nakato != null, "纳刀架势 is not in the opening hand.");
                engine.PlayCard(nakato.InstanceId);
                Require(engine.TimeRuler.Current == 0, "看破 + 纳刀架势 should spend all 50 time.");
                Require(CountHand(engine, "01005") == 2, "看破 should generate 2 见切.");
                Require(CountHand(engine, "01015") == 3, "纳刀架势 should generate 3 居合.");
                Require(ReferenceEquals(FindInHand(engine, "01005").Definition, ActionCatalog.GetDefinition("01005")),
                    "Generated 01005 is not the shared ActionCatalog definition.");
                Require(ReferenceEquals(FindInHand(engine, "01015").Definition, ActionCatalog.GetDefinition("01015")),
                    "Generated 01015 is not the shared ActionCatalog definition.");

                ActionInstance mikiri = FindInHand(engine, "01005");
                ActionInstance iai = FindInHand(engine, "01015");
                Require(mikiri != null && iai != null, "Generated 见切/居合 cannot be found.");
                engine.PlayCard(mikiri.InstanceId, new ActionPlayRequest
                {
                    SelectedCardIds = new List<int> { iai.InstanceId }
                });
                CounterModule counter = engine.GetModule<CounterModule>();
                Require(counter != null, "CounterModule is not registered.");
                Require(counter.IsMarked(iai), "见切 did not mark the selected 居合.");
                engine.PlayCard(iai.InstanceId);
                Require(counter.PreparedCards.Count == 1,
                    "A marked 居合 should enter the prepared queue.");

                int eventsBeforeEndTurn = engine.Events.Events.Count;
                engine.EndPlayerTurn();
                Require(engine.Phase != BattlePhase.EnemyPhase,
                    "Enemy phase should be resolved synchronously before EndPlayerTurn returns.");
                Require(engine.IsBattleEnded || (engine.Phase == BattlePhase.PlayerTurn && engine.TurnNumber == 2),
                    "A complete round should reach turn 2 (or end the battle), got phase=" +
                    engine.Phase + ", turn=" + engine.TurnNumber + ".");
                result.AppendLine("EndPlayerTurn events added: " + (engine.Events.Events.Count - eventsBeforeEndTurn));
                result.AppendLine("After round: turn=" + engine.TurnNumber + ", phase=" + engine.Phase +
                                  ", outcome=" + engine.Outcome +
                                  ", prepared=" + counter.PreparedCards.Count +
                                  ", playerHP=" + engine.Player.Hp + "/" + engine.Player.MaxHp);

                result.AppendLine("Scene: " + TestBattleSceneBuilder.ScenePath);
                result.AppendLine("Map: " + engine.Map.Id + " (" + expectedCells + " cells)");
                result.AppendLine("Hero: " + engine.Player.Name + " HP " + engine.Player.MaxHp +
                                  " at cell " + engine.Player.CellId);
                result.AppendLine("Enemies: " + string.Join(", ", DescribeEnemies(engine)));
                result.AppendLine("Deck IDs: " + DescribeDrawPile(engine));
                result.AppendLine("Event count: " + engine.Events.Events.Count);
                result.AppendLine();
                result.AppendLine("Event stream:");
                for (int i = 0; i < engine.Events.Events.Count; i++)
                {
                    result.AppendLine(FormatEvent(engine.Events.Events[i]));
                }

                Directory.CreateDirectory("Logs");
                File.WriteAllText(LogPath, result.ToString(), Encoding.UTF8);
                Debug.Log("[TestBattleBatch] VERIFY_OK cells=" + expectedCells +
                          ", units=" + engine.Units.Count +
                          ", deck=" + engine.Cards.DrawPile.Count +
                          ", events=" + engine.Events.Events.Count);
            }
            catch (Exception exception)
            {
                result.AppendLine("VERIFY_FAILED: " + exception);
                Directory.CreateDirectory("Logs");
                File.WriteAllText(LogPath, result.ToString(), Encoding.UTF8);
                Debug.LogError("[TestBattleBatch] VERIFY_FAILED: " + exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        /// <summary>
        /// Verifies the run-deck injection path: an active RunSession replaces config.deck, the
        /// extra card enters the draw pile in order, unknown action ids fail clearly, and
        /// clearing the run falls back to the configured test deck.
        /// </summary>
        public static void VerifyRunDeckInjection()
        {
            var result = new StringBuilder();
            RunSession.EndRun();
            try
            {
                EditorSceneManager.OpenScene(TestBattleSceneBuilder.ScenePath, OpenSceneMode.Single);
                TestBattleConfigAsset config = AssetDatabase.LoadAssetAtPath<TestBattleConfigAsset>(
                    TestBattleSceneBuilder.ConfigPath);
                Require(config != null, "TestBattle1.asset was not created.");
                TestBattleRuntime runtime = UnityEngine.Object.FindObjectOfType<TestBattleRuntime>();
                Require(runtime != null, "TestBattleRuntime is missing in BattleTest1.");

                RunState run = RunSession.StartTestRun();
                run.Deck.Add("01015", 1);
                BattleEngine engine = runtime.BuildBattle();
                Require(engine != null, "TestBattleRuntime.BuildBattle returned null with an active run.");
                Require(runtime.UsedRunDeck, "TestBattleRuntime did not use the active run deck.");
                Require(engine.Cards.DrawPile.Count == 11,
                    "Expected 11 cards from the run deck, got " + engine.Cards.DrawPile.Count + ".");
                Require(CountCards(engine.Cards.DrawPile, "01015") == 1,
                    "The added run-deck card 01015 was not copied into the draw pile.");
                Require(engine.Cards.DrawPile[10].Definition.Id == "01015",
                    "Run-deck additions should be appended after the configured initial order.");

                var unknownIds = new List<string>(run.Deck.ActionIds);
                unknownIds.Add("99999");
                bool rejectedUnknown = false;
                try
                {
                    EnemyAiPlanner rejectedPlanner;
                    CounterModule rejectedCounter;
                    Dictionary<int, string> rejectedEnemies;
                    TestBattleEngineFactory.Create(
                        config,
                        out rejectedPlanner,
                        out rejectedCounter,
                        out rejectedEnemies,
                        unknownIds);
                }
                catch (InvalidOperationException exception)
                {
                    rejectedUnknown = exception.Message.Contains("99999");
                }
                Require(rejectedUnknown,
                    "An unknown action id should fail with a message naming its id.");

                RunSession.EndRun();
                EnemyAiPlanner fallbackPlanner;
                CounterModule fallbackCounter;
                Dictionary<int, string> fallbackEnemies;
                BattleEngine fallback = TestBattleEngineFactory.Create(
                    config,
                    out fallbackPlanner,
                    out fallbackCounter,
                    out fallbackEnemies);
                Require(fallback.Cards.DrawPile.Count == 10,
                    "Without an active run the configured 10-card deck should be used, got " +
                    fallback.Cards.DrawPile.Count + ".");
                Require(fallback.Cards.DrawPile[0].Definition.Id == "01028",
                    "Fallback deck order changed unexpectedly.");

                result.AppendLine("Run deck injection verified: 11 cards, appended 01015; unknown 99999 rejected.");
                result.AppendLine("Fallback config deck verified: 10 cards.");
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/testbattle_rundeck.log", result.ToString(), Encoding.UTF8);
                Debug.Log("[TestBattleBatch] RUN_DECK_VERIFY_OK");
            }
            catch (Exception exception)
            {
                result.AppendLine("RUN_DECK_VERIFY_FAILED: " + exception);
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/testbattle_rundeck.log", result.ToString(), Encoding.UTF8);
                Debug.LogError("[TestBattleBatch] RUN_DECK_VERIFY_FAILED: " + exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
            finally
            {
                RunSession.EndRun();
            }
        }

        private static bool TryHitCell(BattleEngine engine, int cellId)
        {
            HexCell cell;
            if (!engine.Map.TryGetCell(cellId, out cell))
            {
                return false;
            }
            Vector3 cellWorld = BattlefieldGeometry.CellToWorld(cell);
            Ray ray = new Ray(cellWorld + Vector3.up * 8f, Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(ray, 30f);
            string expectedPrefix = "Cell_" + cellId + "_";
            for (int i = 0; i < hits.Length; i++)
            {
                Transform current = hits[i].collider != null ? hits[i].collider.transform : null;
                while (current != null)
                {
                    if (current.name.StartsWith(expectedPrefix, StringComparison.Ordinal))
                    {
                        return true;
                    }
                    current = current.parent;
                }
            }
            return false;
        }

        private static int CountMapCells(HexMap map)
        {
            int count = 0;
            foreach (HexCell ignored in map.Cells)
            {
                count++;
            }
            return count;
        }

        private static string DescribeDrawPile(BattleEngine engine)
        {
            var builder = new StringBuilder();
            for (int i = 0; i < engine.Cards.DrawPile.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }
                ActionInstance card = engine.Cards.DrawPile[i];
                builder.Append(card.Definition.Id).Append("(").Append(card.Definition.Name).Append(")");
            }
            return builder.ToString();
        }

        private static string DescribeEnemies(BattleEngine engine)
        {
            var builder = new StringBuilder();
            List<BattleUnit> enemies = engine.GetAliveEnemies();
            for (int i = 0; i < enemies.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }
                BattleUnit enemy = enemies[i];
                builder.Append(enemy.Name).Append(" HP ").Append(enemy.MaxHp)
                    .Append(" speed ").Append(enemy.Speed).Append(" cell ").Append(enemy.CellId);
            }
            return builder.ToString();
        }

        private static string FormatEvent(BattleEvent battleEvent)
        {
            return "#" + battleEvent.Sequence + " T" + battleEvent.Turn +
                   " [" + battleEvent.Phase + "] " + battleEvent.Type + " — " + battleEvent.Message;
        }

        private static int CountCards(IReadOnlyList<ActionInstance> pile, string definitionId)
        {
            int count = 0;
            for (int i = 0; i < pile.Count; i++)
            {
                if (pile[i].Definition.Id == definitionId)
                {
                    count++;
                }
            }
            return count;
        }

        private static int CountHand(BattleEngine engine, string definitionId)
        {
            return CountCards(engine.Cards.Hand, definitionId);
        }

        private static ActionInstance FindInHand(BattleEngine engine, string definitionId)
        {
            IReadOnlyList<ActionInstance> hand = engine.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Definition.Id == definitionId)
                {
                    return hand[i];
                }
            }
            return null;
        }

        private static Transform FindDirectChild(Transform parent, string name)
        {
            if (parent == null)
            {
                return null;
            }
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == name)
                {
                    return child;
                }
            }
            return null;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
