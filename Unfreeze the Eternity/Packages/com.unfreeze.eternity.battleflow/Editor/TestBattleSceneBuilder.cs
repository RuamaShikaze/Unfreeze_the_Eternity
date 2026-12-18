using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.BattleFlow.Editor
{
    /// <summary>
    /// Builds the directly authored test battle scene (BattleTest1). The saved scene contains an
    /// edit-time prefab preview only; the runtime TestBattleRuntime component rebuilds active
    /// cells, units, engine and camera when Play is pressed.
    /// </summary>
    public static class TestBattleSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/BattleTest1.unity";
        public const string DataFolder = "Assets/GameData/TestBattle";
        public const string ConfigPath = DataFolder + "/TestBattle1.asset";
        public const string RulesPath = DataFolder + "/BattleConfig_TestBattle.asset";
        public const string MapPath = "Assets/GameData/Maps/TestMap1.asset";
        public const string PreviewName = "Editor Preview (Test Battle 1)";
        public const string RootName = "BattleRoot";

        public const int DefaultHeroStartCellId = 136;
        public const string DefaultEnemyA = "shi_xu_xun_wei";
        public const int DefaultEnemyACellId = 175;
        public const string DefaultEnemyB = "jie_sui_nu_shou";
        public const int DefaultEnemyBCellId = 153;

        public static TestBattleConfigAsset GetOrCreateConfigAsset(bool resetToDefaults)
        {
            EnsureFolder("Assets/GameData", "TestBattle");
            TestBattleConfigAsset config = AssetDatabase.LoadAssetAtPath<TestBattleConfigAsset>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<TestBattleConfigAsset>();
                AssetDatabase.CreateAsset(config, ConfigPath);
                resetToDefaults = true;
            }
            if (resetToDefaults)
            {
                PopulateDefaults(config);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            return config;
        }

        public static void PopulateDefaults(TestBattleConfigAsset config)
        {
            MapAsset map = AssetDatabase.LoadAssetAtPath<MapAsset>(MapPath);
            if (map == null)
            {
                throw new InvalidOperationException("MapAsset not found: " + MapPath);
            }
            BattleConfigAsset rules = GetOrCreateRulesAsset();
            config.mapAsset = map;
            config.rulesConfig = rules;
            config.randomSeed = 20261218;
            config.heroName = "test_hero";
            config.heroMaxHp = 50;
            config.heroStartCellId = DefaultHeroStartCellId;
            config.heroPrefab = LoadPrefab("Player_01");

            config.enemySpawns = new List<TestBattleConfigAsset.EnemySpawn>
            {
                new TestBattleConfigAsset.EnemySpawn { enemyId = DefaultEnemyA, cellId = DefaultEnemyACellId },
                new TestBattleConfigAsset.EnemySpawn { enemyId = DefaultEnemyB, cellId = DefaultEnemyBCellId }
            };
            config.enemyPrefabs = new List<TestBattleConfigAsset.EnemyPrefabBinding>
            {
                new TestBattleConfigAsset.EnemyPrefabBinding
                {
                    enemyId = "chong_shi_jian_gong", prefab = LoadPrefab("Enemy_001")
                },
                new TestBattleConfigAsset.EnemyPrefabBinding
                {
                    enemyId = "jie_sui_nu_shou", prefab = LoadPrefab("Enemy_002")
                },
                new TestBattleConfigAsset.EnemyPrefabBinding
                {
                    enemyId = "kong_guan_shou_wang", prefab = LoadPrefab("Enemy_003")
                },
                new TestBattleConfigAsset.EnemyPrefabBinding
                {
                    enemyId = "shi_xu_xun_wei", prefab = LoadPrefab("Enemy_004")
                },
                new TestBattleConfigAsset.EnemyPrefabBinding
                {
                    enemyId = "xu_shi_si_ji", prefab = LoadPrefab("Enemy_005")
                }
            };

            config.deck = BuildDeckEntries(TestBattleContent.TestDeckOrder);

            config.cellMoveablePrefab = LoadPrefab("HexFloor_Moveable");
            config.cellInmoveablePrefab = LoadPrefab("HexFloor_Inmoveable");
            config.cellPreventPrefab = LoadPrefab("HexFloor_Prevent");
            config.cellShowPrefab = LoadPrefab("HexFloor_Show");
        }

        private static List<TestBattleConfigAsset.DeckEntry> BuildDeckEntries(string[] order)
        {
            var entries = new List<TestBattleConfigAsset.DeckEntry>();
            if (order == null)
            {
                return entries;
            }
            for (int i = 0; i < order.Length; i++)
            {
                string id = order[i];
                if (entries.Count > 0 && entries[entries.Count - 1].actionId == id)
                {
                    entries[entries.Count - 1].count++;
                }
                else
                {
                    entries.Add(new TestBattleConfigAsset.DeckEntry { actionId = id, count = 1 });
                }
            }
            return entries;
        }

        private static BattleConfigAsset GetOrCreateRulesAsset()
        {
            BattleConfigAsset rules = AssetDatabase.LoadAssetAtPath<BattleConfigAsset>(RulesPath);
            if (rules == null)
            {
                rules = ScriptableObject.CreateInstance<BattleConfigAsset>();
                AssetDatabase.CreateAsset(rules, RulesPath);
            }
            return rules;
        }

        /// <summary>Creates/recreates the test battle scene and resets its default config.</summary>
        public static bool BuildAndSaveScene(bool askToSave)
        {
            if (!Application.isBatchMode && askToSave &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }
            TestBattleConfigAsset config = GetOrCreateConfigAsset(true);
            MapAsset map = config.mapAsset;
            HexMap hexMap = config.CreateMap();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera(hexMap);
            CreateLighting();

            var root = new GameObject(RootName);
            BattleHost host = root.AddComponent<BattleHost>();
            SerializedObject hostSerialized = new SerializedObject(host);
            SetObject(hostSerialized, "mapAsset", map);
            SetObject(hostSerialized, "config", config.rulesConfig);
            SetBool(hostSerialized, "useExternalEngine", true);
            SetBool(hostSerialized, "startOnStart", false);
            SetBool(hostSerialized, "runScriptedDemo", false);
            SetBool(hostSerialized, "logEvents", true);
            hostSerialized.ApplyModifiedPropertiesWithoutUndo();

            BattleCameraRig rig = UnityEngine.Object.FindObjectOfType<BattleCameraRig>();
            TestBattleRuntime runtime = root.AddComponent<TestBattleRuntime>();
            SerializedObject runtimeSerialized = new SerializedObject(runtime);
            SetObject(runtimeSerialized, "host", host);
            SetObject(runtimeSerialized, "config", config);
            SetObject(runtimeSerialized, "cameraRig", rig);
            SetBool(runtimeSerialized, "buildOnPlay", true);
            SetBool(runtimeSerialized, "autoStartBattle", true);
            SetBool(runtimeSerialized, "showUnitLabels", true);
            SetFloat(runtimeSerialized, "unitScale", BattlefieldGeometry.DefaultUnitScale);
            runtimeSerialized.ApplyModifiedPropertiesWithoutUndo();

            BuildEditorPreview(config, hexMap);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root;
            return true;
        }

        private static void CreateCamera(HexMap hexMap)
        {
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.055f, 0.078f, 0.11f, 1f);
            cameraGo.AddComponent<AudioListener>();
            BattleCameraRig rig = cameraGo.AddComponent<BattleCameraRig>();
            rig.FrameMap(hexMap);
        }

        private static void CreateLighting()
        {
            var lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.96f, 0.88f, 1f);
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void BuildEditorPreview(TestBattleConfigAsset config, HexMap map)
        {
            var preview = new GameObject(PreviewName);
            preview.AddComponent<BattlePreviewVisibility>();

            GameObject cellsRoot = BattlefieldFactory.CreateCellsRoot(preview.transform);
            foreach (HexCell cell in map.Cells)
            {
                GameObject wrapper = BattlefieldFactory.CreateCellWrapper(cellsRoot.transform, cell);
                GameObject prefab = config.GetCellPrefab(cell);
                if (prefab == null)
                {
                    continue;
                }
                GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                if (instance == null)
                {
                    continue;
                }
                instance.name = prefab.name;
                instance.transform.SetParent(wrapper.transform, false);
                BattlefieldFactory.AlignTileInstance(instance, wrapper.transform);
            }

            var unitsRoot = new GameObject("Units");
            unitsRoot.transform.SetParent(preview.transform, false);
            bool hasHero = false;
            HexCell heroCell;
            if (config.heroPrefab != null && map.TryGetCell(config.heroStartCellId, out heroCell))
            {
                PlacePreviewUnit(config.heroPrefab, unitsRoot.transform, "Preview_Hero",
                    BattlefieldGeometry.CellToWorld(heroCell));
                hasHero = true;
            }
            for (int i = 0; i < config.enemySpawns.Count; i++)
            {
                TestBattleConfigAsset.EnemySpawn spawn = config.enemySpawns[i];
                GameObject prefab = config.GetEnemyPrefab(spawn.enemyId);
                HexCell cell;
                if (prefab == null || !map.TryGetCell(spawn.cellId, out cell))
                {
                    continue;
                }
                PlacePreviewUnit(prefab, unitsRoot.transform, "Preview_" + spawn.enemyId,
                    BattlefieldGeometry.CellToWorld(cell));
            }
            if (!hasHero)
            {
                Debug.LogWarning("[TestBattle] Hero preview could not be placed; check heroStartCellId/heroPrefab.");
            }
        }

        private static void PlacePreviewUnit(
            GameObject prefab,
            Transform unitsRoot,
            string name,
            Vector3 cellWorld)
        {
            GameObject wrapper = BattlefieldFactory.CreateUnitWrapper(unitsRoot, name, cellWorld);
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null)
            {
                return;
            }
            instance.name = prefab.name;
            instance.transform.SetParent(wrapper.transform, false);
            BattlefieldFactory.AlignUnitInstance(instance, wrapper.transform);
        }

        private static GameObject LoadPrefab(string name)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefab/" + name + ".prefab");
            if (prefab == null)
            {
                throw new InvalidOperationException("Prefab not found: Assets/Prefab/" + name + ".prefab");
            }
            return prefab;
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void SetObject(SerializedObject serialized, string property, UnityEngine.Object value)
        {
            SerializedProperty found = serialized.FindProperty(property);
            if (found != null)
            {
                found.objectReferenceValue = value;
            }
        }

        private static void SetBool(SerializedObject serialized, string property, bool value)
        {
            SerializedProperty found = serialized.FindProperty(property);
            if (found != null)
            {
                found.boolValue = value;
            }
        }

        private static void SetFloat(SerializedObject serialized, string property, float value)
        {
            SerializedProperty found = serialized.FindProperty(property);
            if (found != null)
            {
                found.floatValue = value;
            }
        }
    }
}
