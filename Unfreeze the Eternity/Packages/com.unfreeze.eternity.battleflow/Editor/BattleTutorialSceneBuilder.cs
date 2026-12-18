using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.BattleFlow.Editor
{
    /// <summary>
    /// Idempotent builders used by the tutorial window. They only touch BattleTutorial.unity
    /// (or a freshly created scene during batch generation) and never edit SampleScene or the
    /// existing battle/UI packages.
    /// </summary>
    public static class BattleTutorialSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/BattleTutorial.unity";
        public const string ConfigPath = "Assets/GameData/Tutorial/BattleConfig_Tutorial.asset";
        public const string MapPath = "Assets/GameData/Maps/DebugArena.asset";
        public const string BattleRootName = "BattleRoot";
        public const string GuideName = "Battle Flow Guide";
        public const string PreviewName = "Editor Preview (Prefab Diorama)";
        public const string PrefabFolder = "Assets/Prefab";

        // Same projection constants the UI package uses for its runtime map, so the edit-time
        // diorama lines up with what the player sees in Play mode.
        private const float HexRadius = 0.55f;
        private const float PlaneHeight = 0.85f;
        private const float TileScale = 1.1f;
        private const float TileYaw = 30f;
        private const float UnitScale = 0.55f;

        private static readonly Vector3 FallbackTileLocalCenter =
            new Vector3(-0.64090895f, 0.0615372f, 0.60818805f);

        private const string CellsRootName = "Cells (HexFloor prefabs)";
        private const string UnitsRootName = "Units (Player and Enemy prefabs)";

        public static bool IsTutorialSceneActive()
        {
            return SceneManager.GetActiveScene().path == ScenePath;
        }

        public static MapAsset LoadMapAsset()
        {
            return AssetDatabase.LoadAssetAtPath<MapAsset>(MapPath);
        }

        public static BattleConfigAsset EnsureConfigAsset()
        {
            BattleConfigAsset config = AssetDatabase.LoadAssetAtPath<BattleConfigAsset>(ConfigPath);
            if (config != null)
            {
                return config;
            }
            EnsureFolder("Assets/GameData", "Tutorial");
            config = ScriptableObject.CreateInstance<BattleConfigAsset>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        public static BattleConfigAsset LoadConfigAsset()
        {
            return AssetDatabase.LoadAssetAtPath<BattleConfigAsset>(ConfigPath);
        }

        public static BattleHost FindBattleHost()
        {
            return UnityEngine.Object.FindObjectOfType<BattleHost>();
        }

        public static BattleHost EnsureBattleHost()
        {
            BattleHost host = FindBattleHost();
            if (host != null)
            {
                return host;
            }
            var go = new GameObject(BattleRootName);
            return go.AddComponent<BattleHost>();
        }

        /// <summary>Assigns the debug map and tutorial config, leaving flow flags untouched.</summary>
        public static BattleHost ApplyHostAssets()
        {
            BattleHost host = EnsureBattleHost();
            MapAsset map = LoadMapAsset();
            BattleConfigAsset config = EnsureConfigAsset();
            SerializedObject serialized = new SerializedObject(host);
            SetObject(serialized, "mapAsset", map);
            SetObject(serialized, "config", config);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            MarkSceneDirty();
            return host;
        }

        /// <summary>Disables both automatic starters so the guide can start the battle explicitly.</summary>
        public static BattleHost DisableAutomaticStart()
        {
            BattleHost host = EnsureBattleHost();
            SerializedObject serialized = new SerializedObject(host);
            SetBool(serialized, "startOnStart", false);
            SetBool(serialized, "runScriptedDemo", false);
            SetBool(serialized, "logEvents", true);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(host);
            MarkSceneDirty();
            return host;
        }

        /// <summary>Assigns the debug map/config and disables both automatic starters.</summary>
        public static BattleHost ApplyHostSetup()
        {
            ApplyHostAssets();
            return DisableAutomaticStart();
        }

        public static BattleFlowGuide EnsureGuide()
        {
            BattleFlowGuide guide = UnityEngine.Object.FindObjectOfType<BattleFlowGuide>();
            if (guide == null)
            {
                var go = new GameObject(GuideName);
                guide = go.AddComponent<BattleFlowGuide>();
            }
            SerializedObject serialized = new SerializedObject(guide);
            SetBool(serialized, "showOverlay", true);
            SetBool(serialized, "autoStartBattle", false);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(guide);
            MarkSceneDirty();
            return guide;
        }

        public static void RebuildPreview()
        {
            GameObject existing = FindActiveSceneRoot(PreviewName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }
            EnsurePreview(FindBattleHost());
            SaveScene();
        }

        public static bool HostHasMap(BattleHost host)
        {
            return GetHostMapAsset(host) != null;
        }

        public static bool HostHasConfig(BattleHost host)
        {
            return GetHostConfigAsset(host) != null;
        }

        public static bool HostAutoStartOff(BattleHost host)
        {
            if (host == null)
            {
                return false;
            }
            SerializedObject serialized = new SerializedObject(host);
            SerializedProperty start = serialized.FindProperty("startOnStart");
            SerializedProperty demo = serialized.FindProperty("runScriptedDemo");
            return start != null && demo != null && !start.boolValue && !demo.boolValue;
        }

        public static MapAsset GetHostMapAsset(BattleHost host)
        {
            if (host == null)
            {
                return null;
            }
            SerializedProperty property = new SerializedObject(host).FindProperty("mapAsset");
            return property != null ? property.objectReferenceValue as MapAsset : null;
        }

        public static BattleConfigAsset GetHostConfigAsset(BattleHost host)
        {
            if (host == null)
            {
                return null;
            }
            SerializedProperty property = new SerializedObject(host).FindProperty("config");
            return property != null ? property.objectReferenceValue as BattleConfigAsset : null;
        }

        public static int CountPreviewCells()
        {
            GameObject preview = FindActiveSceneRoot(PreviewName);
            if (preview == null)
            {
                return 0;
            }
            Transform cells = FindDirectChild(preview.transform, CellsRootName);
            return cells != null ? cells.childCount : 0;
        }

        public static int CountPreviewUnits()
        {
            GameObject preview = FindActiveSceneRoot(PreviewName);
            if (preview == null)
            {
                return 0;
            }
            Transform units = FindDirectChild(preview.transform, UnitsRootName);
            return units != null ? units.childCount : 0;
        }

        /// <summary>Creates an empty tutorial scene with a camera and a light.</summary>
        public static bool CreateEmptyTutorialScene(bool askToSave)
        {
            if (askToSave && !Application.isBatchMode &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EnsureSceneInfrastructure();
            EnsureFolder("Assets", "Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = null;
            return true;
        }

        /// <summary>One-click version of all tutorial steps.</summary>
        public static void BuildAllInCurrentScene()
        {
            EnsureSceneInfrastructure();
            BattleHost host = ApplyHostSetup();
            EnsureGuide();
            EnsurePreview(host);
            SaveScene();
        }

        public static void BuildTutorialSceneFully()
        {
            CreateEmptyTutorialScene(false);
            BuildAllInCurrentScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void EnsureSceneInfrastructure()
        {
            if (Camera.main == null && FindActiveSceneRoot("Main Camera") == null)
            {
                var cameraGo = new GameObject("Main Camera");
                cameraGo.tag = "MainCamera";
                Camera camera = cameraGo.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.06f, 0.08f, 0.11f, 1f);
                cameraGo.AddComponent<AudioListener>();
                cameraGo.transform.position = new Vector3(0f, 12f, -16f);
                cameraGo.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
            }
            if (FindActiveSceneRoot("Directional Light") == null)
            {
                var lightGo = new GameObject("Directional Light");
                Light light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1f;
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
            MarkSceneDirty();
        }

        public static void SaveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && !string.IsNullOrEmpty(scene.path))
            {
                EditorSceneManager.SaveScene(scene);
            }
        }

        public static GameObject EnsurePreview(BattleHost host)
        {
            GameObject existing = FindActiveSceneRoot(PreviewName);
            if (existing != null)
            {
                return existing;
            }
            if (host == null)
            {
                host = FindBattleHost();
            }
            MapAsset mapAsset = GetHostMapAsset(host);
            if (mapAsset == null)
            {
                mapAsset = LoadMapAsset();
            }
            if (mapAsset == null)
            {
                Debug.LogError("[BattleFlowTutorial] Cannot build the preview: no MapAsset is available.");
                return null;
            }

            var preview = new GameObject(PreviewName);
            BattlePreviewVisibility visibility = preview.AddComponent<BattlePreviewVisibility>();
            SerializedObject visibilitySerialized = new SerializedObject(visibility);
            SetBool(visibilitySerialized, "hideWhenPlaying", true);
            visibilitySerialized.ApplyModifiedPropertiesWithoutUndo();

            HexMap map = mapAsset.ToHexMap();
            var cellsRoot = new GameObject(CellsRootName);
            cellsRoot.transform.SetParent(preview.transform, false);
            var unitsRoot = new GameObject(UnitsRootName);
            unitsRoot.transform.SetParent(preview.transform, false);

            BuildCellDiorama(map, cellsRoot.transform);
            BuildUnitDiorama(host, map, unitsRoot.transform);
            MarkSceneDirty();
            return preview;
        }

        private static void BuildCellDiorama(HexMap map, Transform cellsRoot)
        {
            GameObject moveable = LoadPrefab("HexFloor_Moveable");
            GameObject immoveable = LoadPrefab("HexFloor_Inmoveable");
            GameObject prevent = LoadPrefab("HexFloor_Prevent");
            GameObject show = LoadPrefab("HexFloor_Show");
            if (moveable == null || immoveable == null || prevent == null || show == null)
            {
                Debug.LogWarning("[BattleFlowTutorial] One or more HexFloor prefabs are missing; cells preview is incomplete.");
                return;
            }

            Vector3 moveableCenter = MeasureTileLocalCenter(moveable);
            Vector3 immoveableCenter = MeasureTileLocalCenter(immoveable);
            Vector3 preventCenter = MeasureTileLocalCenter(prevent);
            Vector3 showCenter = MeasureTileLocalCenter(show);

            foreach (HexCell cell in map.Cells)
            {
                GameObject prefab;
                Vector3 center;
                string kindName;
                if (!cell.IsPlayable)
                {
                    prefab = show;
                    center = showCenter;
                    kindName = "Show";
                }
                else if (!cell.IsPassable)
                {
                    prefab = immoveable;
                    center = immoveableCenter;
                    kindName = "Inmoveable";
                }
                else if (cell.BlocksLineOfSight || cell.BlocksAttackRange)
                {
                    prefab = prevent;
                    center = preventCenter;
                    kindName = "Prevent";
                }
                else
                {
                    prefab = moveable;
                    center = moveableCenter;
                    kindName = "Moveable";
                }

                var wrapper = new GameObject("Cell_" + cell.Id + "_" + kindName);
                wrapper.transform.SetParent(cellsRoot, false);
                wrapper.transform.localPosition = CellToPreviewWorld(cell);

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.name = prefab.name;
                instance.transform.SetParent(wrapper.transform, false);
                instance.transform.localRotation = Quaternion.Euler(0f, TileYaw, 0f);
                instance.transform.localScale = Vector3.one * TileScale;
                // The ProBuilder tile pivots are not at the hex centre. Re-centre the measured
                // geometry on the cell wrapper so the grid reads as one regular hex board.
                instance.transform.localPosition =
                    -(Quaternion.Euler(0f, TileYaw, 0f) * (center * TileScale));
            }
        }

        private static void BuildUnitDiorama(BattleHost host, HexMap map, Transform unitsRoot)
        {
            GameObject playerPrefab = LoadPrefab("Player_01");
            if (playerPrefab != null)
            {
                string playerSlot = GetStringProperty(host, "playerSpawnSlot");
                int playerCellId;
                if (!string.IsNullOrEmpty(playerSlot) && TryGetFirstSlotCell(map, playerSlot, out playerCellId))
                {
                    HexCell cell = map.GetCell(playerCellId);
                    PlaceUnitPrefab(playerPrefab, unitsRoot,
                        "Player_start_" + playerSlot + "_cell" + playerCellId, CellToPreviewWorld(cell));
                }
                else
                {
                    Debug.LogWarning("[BattleFlowTutorial] Player spawn slot '" + playerSlot +
                                     "' is missing or empty; player prefab marker skipped.");
                }
            }

            string[] enemySlots = GetStringArrayProperty(host, "enemySpawnSlots");
            for (int i = 0; i < enemySlots.Length; i++)
            {
                GameObject enemyPrefab = LoadPrefab("Enemy_00" + (i + 1));
                if (enemyPrefab == null)
                {
                    enemyPrefab = LoadPrefab("Enemy_001");
                }
                if (enemyPrefab == null)
                {
                    continue;
                }
                int enemyCellId;
                if (!TryGetFirstSlotCell(map, enemySlots[i], out enemyCellId))
                {
                    Debug.LogWarning("[BattleFlowTutorial] Enemy spawn slot '" + enemySlots[i] +
                                     "' is missing or empty; enemy prefab marker skipped.");
                    continue;
                }
                HexCell cell = map.GetCell(enemyCellId);
                PlaceUnitPrefab(enemyPrefab, unitsRoot,
                    "Enemy_" + (i + 1) + "_" + enemySlots[i] + "_cell" + enemyCellId,
                    CellToPreviewWorld(cell));
            }
        }

        private static void PlaceUnitPrefab(
            GameObject prefab,
            Transform parent,
            string label,
            Vector3 cellWorld)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = label;
            instance.transform.SetParent(parent, false);
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one * UnitScale;
            instance.transform.position = cellWorld;
            Renderer renderer = instance.GetComponentInChildren<Renderer>();
            if (renderer != null)
            {
                Bounds bounds = renderer.bounds;
                if (bounds.size.sqrMagnitude > 0.000001f)
                {
                    instance.transform.position += new Vector3(
                        cellWorld.x - bounds.center.x,
                        cellWorld.y + 0.07f - bounds.min.y,
                        cellWorld.z - bounds.center.z);
                }
            }
        }

        private static Vector3 CellToPreviewWorld(HexCell cell)
        {
            float x = Mathf.Sqrt(3f) * HexRadius * (cell.Coord.Q + cell.Coord.R * 0.5f);
            float z = 1.5f * HexRadius * cell.Coord.R;
            float y = cell.Plane * PlaneHeight;
            return new Vector3(x, y, z);
        }

        private static Vector3 MeasureTileLocalCenter(GameObject prefab)
        {
            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                temp.transform.SetParent(null);
                temp.transform.position = Vector3.zero;
                temp.transform.rotation = Quaternion.identity;
                temp.transform.localScale = Vector3.one;
                Renderer renderer = temp.GetComponentInChildren<Renderer>();
                if (renderer != null)
                {
                    Bounds bounds = renderer.bounds;
                    if (bounds.size.sqrMagnitude > 0.000001f)
                    {
                        return temp.transform.InverseTransformPoint(bounds.center);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
            return FallbackTileLocalCenter;
        }

        private static bool TryGetFirstSlotCell(HexMap map, string slotName, out int cellId)
        {
            cellId = 0;
            MapSlot slot;
            if (map.TryGetSlot(slotName, out slot) && slot.CellIds.Count > 0)
            {
                cellId = slot.CellIds[0];
                return true;
            }
            return false;
        }

        private static GameObject LoadPrefab(string prefabName)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabFolder + "/" + prefabName + ".prefab");
            if (prefab == null)
            {
                Debug.LogWarning("[BattleFlowTutorial] Prefab not found: " +
                                 PrefabFolder + "/" + prefabName + ".prefab");
            }
            return prefab;
        }

        private static GameObject FindActiveSceneRoot(string name)
        {
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == name)
                {
                    return roots[i];
                }
            }
            return null;
        }

        private static Transform FindDirectChild(Transform parent, string name)
        {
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

        private static string GetStringProperty(UnityEngine.Object target, string propertyName)
        {
            if (target == null)
            {
                return string.Empty;
            }
            SerializedProperty property = new SerializedObject(target).FindProperty(propertyName);
            return property != null ? property.stringValue : string.Empty;
        }

        private static string[] GetStringArrayProperty(UnityEngine.Object target, string propertyName)
        {
            if (target == null)
            {
                return Array.Empty<string>();
            }
            SerializedProperty property = new SerializedObject(target).FindProperty(propertyName);
            if (property == null || !property.isArray)
            {
                return Array.Empty<string>();
            }
            var values = new List<string>();
            for (int i = 0; i < property.arraySize; i++)
            {
                values.Add(property.GetArrayElementAtIndex(i).stringValue);
            }
            return values.ToArray();
        }

        private static void SetObject(SerializedObject serialized, string propertyName, UnityEngine.Object value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
            {
                property.objectReferenceValue = value;
            }
        }

        private static void SetBool(SerializedObject serialized, string propertyName, bool value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
            {
                property.boolValue = value;
            }
        }

        private static void MarkSceneDirty()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}
