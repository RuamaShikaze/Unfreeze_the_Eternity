using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.BattleFlow.Editor
{
    /// <summary>
    /// Reload-side verification for the saved tutorial scene. Kept separate from the builder
    /// batch entry so it can be run as:
    /// Unity.exe -batchmode -projectPath ... -executeMethod
    /// Unfreeze.Eternity.BattleFlow.Editor.BattleFlowTutorialVerifyBatch.OpenSceneAndVerify -quit
    /// </summary>
    public static class BattleFlowTutorialVerifyBatch
    {
        public static void OpenSceneAndVerify()
        {
            var result = new StringBuilder();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(
                    BattleTutorialSceneBuilder.ScenePath,
                    OpenSceneMode.Single);
                Require(scene.IsValid() && scene.isLoaded, "BattleTutorial scene did not load.");
                BattleHost host = BattleTutorialSceneBuilder.FindBattleHost();
                Require(host != null, "BattleHost is missing after reload.");
                Require(BattleTutorialSceneBuilder.HostHasMap(host), "MapAsset is missing after reload.");
                Require(BattleTutorialSceneBuilder.HostHasConfig(host), "BattleConfigAsset is missing after reload.");
                Require(BattleTutorialSceneBuilder.HostAutoStartOff(host), "Automatic starters are enabled after reload.");
                Require(UnityEngine.Object.FindObjectOfType<BattleFlowGuide>() != null,
                    "BattleFlowGuide is missing after reload.");
                Require(UnityEngine.Object.FindObjectOfType<BattlePreviewVisibility>() != null,
                    "BattlePreviewVisibility is missing after reload.");
                Require(Camera.main != null, "Main Camera is missing after reload.");
                Require(BattleTutorialSceneBuilder.CountPreviewCells() == 290,
                    "Expected 290 cell prefabs after reload, got " + BattleTutorialSceneBuilder.CountPreviewCells());
                Require(BattleTutorialSceneBuilder.CountPreviewUnits() == 3,
                    "Expected 3 unit prefab markers after reload, got " + BattleTutorialSceneBuilder.CountPreviewUnits());

                MapAsset map = BattleTutorialSceneBuilder.GetHostMapAsset(host);
                BattleConfigAsset config = BattleTutorialSceneBuilder.GetHostConfigAsset(host);
                BattleRules rules = config.ToRules();
                Require(rules.BaseTimeRuler == 50, "Default base time ruler is not 50.");
                Require(rules.HandLimit == 10, "Default hand limit is not 10.");
                Require(rules.OpeningDraw == 5, "Default opening draw is not 5.");

                // Exercise the real BattleHost.BuildEngine path (not just the lab simulation)
                // so map spawn slots and the debug content are verified end to end.
                host.BuildEngine();
                Require(host.Engine != null, "BattleHost.BuildEngine did not create an engine.");
                Require(host.Engine.Units.Count == 3,
                    "BattleHost.BuildEngine should spawn 3 units from DebugArena slots, got " +
                    host.Engine.Units.Count + ". Check player_start/enemy_1/enemy_2 slots.");
                Require(host.Engine.Cards.DrawPile.Count == 10,
                    "BattleHost.BuildEngine should place 10 debug cards in the draw pile, got " +
                    host.Engine.Cards.DrawPile.Count + ".");
                host.StartBattle();
                Require(host.Engine.Phase == BattlePhase.PlayerTurn && host.Engine.TurnNumber == 1,
                    "BattleHost.StartBattle did not enter turn 1 PlayerTurn.");
                result.AppendLine("Scene re-opened and verified.");
                result.AppendLine("Map: " + map.MapId + " (" + map.DisplayName + ")");
                result.AppendLine("Cells: " + BattleTutorialSceneBuilder.CountPreviewCells());
                result.AppendLine("Units: " + BattleTutorialSceneBuilder.CountPreviewUnits());
                result.AppendLine("Time ruler: " + rules.BaseTimeRuler + ", hand limit: " + rules.HandLimit +
                                  ", opening draw: " + rules.OpeningDraw);
                result.AppendLine("BattleHost.BuildEngine units: " + host.Engine.Units.Count +
                                  ", draw pile: " + host.Engine.Cards.DrawPile.Count +
                                  ", phase: " + host.Engine.Phase + ", turn: " + host.Engine.TurnNumber);
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/battleflow_verify.log", result.ToString(), Encoding.UTF8);
                Debug.Log("[BattleFlowTutorial] VERIFY_OK " + result.ToString().Replace("\r", " ").Replace("\n", " "));
            }
            catch (Exception exception)
            {
                result.AppendLine("VERIFY_FAILED: " + exception);
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/battleflow_verify.log", result.ToString(), Encoding.UTF8);
                Debug.LogError("[BattleFlowTutorial] VERIFY_FAILED: " + exception);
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
