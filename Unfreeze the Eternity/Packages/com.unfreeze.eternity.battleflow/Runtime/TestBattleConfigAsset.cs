using System;
using System.Collections.Generic;
using UnityEngine;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// Breakpoint-style definition of the test battle: TestMap1 + EnemyAI test enemies + the
    /// fixed test deck. Prefab references are part of the definition so the same asset can drive
    /// both the editor preview and the runtime auto-build.
    /// </summary>
    [CreateAssetMenu(menuName = "Unfreeze the Eternity/Test Battle Config", fileName = "TestBattle1")]
    public sealed class TestBattleConfigAsset : ScriptableObject
    {
        [Serializable]
        public sealed class EnemySpawn
        {
            public string enemyId;
            public int cellId;
        }

        [Serializable]
        public sealed class EnemyPrefabBinding
        {
            public string enemyId;
            public GameObject prefab;
        }

        [Serializable]
        public sealed class DeckEntry
        {
            public string actionId;
            public int count = 1;
        }

        [Header("Rules and map")]
        public MapAsset mapAsset;
        public BattleConfigAsset rulesConfig;
        public int randomSeed = 20261218;

        [Header("Hero")]
        public string heroName = "test_hero";
        public int heroMaxHp = 50;
        public int heroStartCellId = 136;
        public GameObject heroPrefab;

        [Header("Enemies (spawned through EnemyAiSpawner)")]
        public List<EnemySpawn> enemySpawns = new List<EnemySpawn>();
        public List<EnemyPrefabBinding> enemyPrefabs = new List<EnemyPrefabBinding>();

        [Header("Deck (ordered draw pile; IDs from card test DB)")]
        public List<DeckEntry> deck = new List<DeckEntry>();

        [Header("Cell prefabs")]
        public GameObject cellMoveablePrefab;
        public GameObject cellInmoveablePrefab;
        public GameObject cellPreventPrefab;
        public GameObject cellShowPrefab;

        public HexMap CreateMap()
        {
            if (mapAsset == null)
            {
                throw new InvalidOperationException("TestBattleConfigAsset has no mapAsset.");
            }
            return mapAsset.ToHexMap();
        }

        public BattleRules CreateRules()
        {
            return rulesConfig != null ? rulesConfig.ToRules() : new BattleRules();
        }

        public GameObject GetEnemyPrefab(string enemyId)
        {
            if (enemyPrefabs == null || string.IsNullOrEmpty(enemyId))
            {
                return null;
            }
            for (int i = 0; i < enemyPrefabs.Count; i++)
            {
                EnemyPrefabBinding binding = enemyPrefabs[i];
                if (binding != null && string.Equals(binding.enemyId, enemyId, StringComparison.Ordinal))
                {
                    return binding.prefab;
                }
            }
            return null;
        }

        public GameObject GetCellPrefab(HexCell cell)
        {
            string kind = BattlefieldGeometry.GetCellKind(cell);
            switch (kind)
            {
                case BattlefieldGeometry.KindShow:
                    return cellShowPrefab;
                case BattlefieldGeometry.KindInmoveable:
                    return cellInmoveablePrefab;
                case BattlefieldGeometry.KindPrevent:
                    return cellPreventPrefab;
                default:
                    return cellMoveablePrefab;
            }
        }
    }
}
