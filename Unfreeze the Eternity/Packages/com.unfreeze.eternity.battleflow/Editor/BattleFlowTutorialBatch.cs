using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.BattleFlow.Editor
{
    /// <summary>
    /// Command-line helpers used to validate the tutorial without clicking the Editor UI:
    /// Unity.exe -batchmode -projectPath ... -executeMethod
    /// Unfreeze.Eternity.BattleFlow.Editor.BattleFlowTutorialBatch.BuildSceneAndSelfTest -quit
    /// </summary>
    public static class BattleFlowTutorialBatch
    {
        private const string ResultPath = "Logs/battleflow_selftest.log";

        public static void BuildScene()
        {
            BattleTutorialSceneBuilder.BuildTutorialSceneFully();
            Debug.Log("[BattleFlowTutorial] Batch build done. Cells=" +
                      BattleTutorialSceneBuilder.CountPreviewCells() +
                      ", Units=" + BattleTutorialSceneBuilder.CountPreviewUnits());
        }

        public static void BuildSceneAndSelfTest()
        {
            var result = new StringBuilder();
            try
            {
                BattleTutorialSceneBuilder.BuildTutorialSceneFully();
                BattleHost host = BattleTutorialSceneBuilder.FindBattleHost();
                Require(host != null, "BattleHost was not created.");
                Require(BattleTutorialSceneBuilder.HostHasMap(host), "MapAsset was not assigned.");
                Require(BattleTutorialSceneBuilder.HostHasConfig(host), "BattleConfigAsset was not assigned.");
                Require(BattleTutorialSceneBuilder.HostAutoStartOff(host), "Automatic starters are still enabled.");
                Require(UnityEngine.Object.FindObjectOfType<BattleFlowGuide>() != null, "BattleFlowGuide was not created.");
                Require(BattleTutorialSceneBuilder.CountPreviewCells() > 0, "Prefab cell diorama is empty.");
                Require(BattleTutorialSceneBuilder.CountPreviewUnits() >= 3, "Spawn prefab markers are missing.");

                result.AppendLine("Scene: " + BattleTutorialSceneBuilder.ScenePath);
                result.AppendLine("Cells: " + BattleTutorialSceneBuilder.CountPreviewCells());
                result.AppendLine("Units: " + BattleTutorialSceneBuilder.CountPreviewUnits());

                MapAsset map = BattleTutorialSceneBuilder.GetHostMapAsset(host);
                BattleConfigAsset config = BattleTutorialSceneBuilder.GetHostConfigAsset(host);
                BattleSimulation session = BattleSimulation.CreateDebugSession(map, config.ToRules(), 12345);

                session.StartBattle();
                Require(session.Engine.Phase == BattlePhase.PlayerTurn, "StartBattle did not enter PlayerTurn.");
                Require(session.Engine.TurnNumber == 1, "StartBattle did not increment to turn 1.");
                Require(session.Engine.TimeRuler.Current == config.ToRules().BaseTimeRuler,
                    "Time ruler was not reset to the configured base value.");
                Require(session.Engine.Cards.Hand.Count == config.ToRules().OpeningDraw,
                    "Opening draw count is wrong.");
                result.AppendLine("After StartBattle: turn=" + session.Engine.TurnNumber +
                                  ", phase=" + session.Engine.Phase +
                                  ", time=" + session.Engine.TimeRuler.Current +
                                  ", hand=" + session.Engine.Cards.Hand.Count);

                session.PlayCounterDemo();
                result.AppendLine("After demo cards: prepared=" + session.Counter.PreparedCards.Count +
                                  ", discard=" + session.Engine.Cards.DiscardPile.Count +
                                  ", exhaust=" + session.Engine.Cards.ExhaustPile.Count);
                Require(session.Counter.PreparedCards.Count > 0, "The counter demo did not prepare a card.");

                session.EndPlayerTurn();
                Require(session.Engine.Phase != BattlePhase.EnemyPhase,
                    "EnemyPhase should be settled synchronously before EndPlayerTurn returns.");
                result.AppendLine("After EndPlayerTurn: turn=" + session.Engine.TurnNumber +
                                  ", phase=" + session.Engine.Phase +
                                  ", outcome=" + session.Engine.Outcome +
                                  ", prepared=" + session.Counter.PreparedCards.Count);

                result.AppendLine();
                result.AppendLine("Event stream:");
                for (int i = 0; i < session.Engine.Events.Events.Count; i++)
                {
                    BattleEvent battleEvent = session.Engine.Events.Events[i];
                    result.AppendLine("#" + battleEvent.Sequence + " T" + battleEvent.Turn +
                                      " [" + battleEvent.Phase + "] " + battleEvent.Type +
                                      " — " + battleEvent.Message);
                }

                Directory.CreateDirectory("Logs");
                File.WriteAllText(ResultPath, result.ToString(), Encoding.UTF8);
                Debug.Log("[BattleFlowTutorial] SELFTEST_OK events=" + session.Engine.Events.Events.Count +
                          ", phase=" + session.Engine.Phase + ", turn=" + session.Engine.TurnNumber);
            }
            catch (Exception exception)
            {
                result.AppendLine("SELFTEST_FAILED: " + exception);
                Directory.CreateDirectory("Logs");
                File.WriteAllText(ResultPath, result.ToString(), Encoding.UTF8);
                Debug.LogError("[BattleFlowTutorial] SELFTEST_FAILED: " + exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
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
