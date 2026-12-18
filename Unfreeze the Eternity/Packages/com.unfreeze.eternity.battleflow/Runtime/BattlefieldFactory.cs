using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unfreeze.Eternity.Map;

namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// Shared prefab instantiation/alignment helpers for the runtime battlefield and the editor
    /// preview. Runtime callers instantiate prefabs with Object.Instantiate; the editor preview
    /// uses PrefabUtility and then applies the same alignment methods.
    /// </summary>
    public static class BattlefieldFactory
    {
        private static readonly Vector3 FallbackTileLocalCenter =
            new Vector3(-0.64090895f, 0.0615372f, 0.60818805f);

        private static Mesh _pickerMesh;

        public static GameObject CreateCellsRoot(Transform parent)
        {
            var root = new GameObject("Cells");
            root.transform.SetParent(parent, false);
            return root;
        }

        public static GameObject CreateCellWrapper(Transform cellsRoot, HexCell cell)
        {
            string kind = BattlefieldGeometry.GetCellKind(cell);
            var wrapper = new GameObject("Cell_" + cell.Id + "_" + kind);
            wrapper.layer = 0;
            wrapper.transform.SetParent(cellsRoot, false);
            wrapper.transform.localPosition = BattlefieldGeometry.CellToWorld(cell);
            return wrapper;
        }

        public static GameObject BuildCells(
            HexMap map,
            Transform parent,
            TestBattleConfigAsset config,
            bool addPickerColliders)
        {
            GameObject cellsRoot = CreateCellsRoot(parent);
            foreach (HexCell cell in map.Cells)
            {
                GameObject wrapper = CreateCellWrapper(cellsRoot.transform, cell);
                GameObject prefab = config.GetCellPrefab(cell);
                if (prefab != null)
                {
                    GameObject instance = Object.Instantiate(prefab, wrapper.transform);
                    instance.name = prefab.name;
                    AlignTileInstance(instance, wrapper.transform);
                }
                if (addPickerColliders)
                {
                    AddPickerCollider(wrapper);
                }
            }
            return cellsRoot;
        }

        public static void AlignTileInstance(GameObject instance, Transform wrapper)
        {
            SetLayerRecursively(instance, 0);
            Quaternion rotation = Quaternion.Euler(0f, BattlefieldGeometry.TileYaw, 0f);
            instance.transform.localRotation = rotation;
            instance.transform.localScale = Vector3.one * BattlefieldGeometry.TileScale;
            Vector3 localCenter = MeasureLocalCenter(instance, FallbackTileLocalCenter);
            instance.transform.localPosition =
                -(rotation * (localCenter * BattlefieldGeometry.TileScale));
        }

        public static GameObject CreateUnitWrapper(Transform parent, string name, Vector3 cellWorld)
        {
            var wrapper = new GameObject(name);
            wrapper.layer = 0;
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.localRotation = Quaternion.identity;
            wrapper.transform.localScale = Vector3.one;
            wrapper.transform.position = cellWorld + Vector3.up * BattlefieldGeometry.CellTopOffset;
            return wrapper;
        }

        public static void AlignUnitInstance(
            GameObject instance,
            Transform wrapper,
            float scale = BattlefieldGeometry.DefaultUnitScale)
        {
            SetLayerRecursively(instance, 0);
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one * scale;
            instance.transform.position = wrapper.position;
            Renderer renderer = instance.GetComponentInChildren<Renderer>();
            if (renderer == null)
            {
                return;
            }
            Bounds bounds = renderer.bounds;
            if (bounds.size.sqrMagnitude <= 0.000001f)
            {
                return;
            }
            instance.transform.position += new Vector3(
                wrapper.position.x - bounds.center.x,
                wrapper.position.y - bounds.min.y,
                wrapper.position.z - bounds.center.z);
        }

        public static void AddPickerCollider(GameObject cellWrapper)
        {
            var picker = new GameObject("Picker");
            picker.layer = 0;
            picker.transform.SetParent(cellWrapper.transform, false);
            picker.transform.localPosition = new Vector3(0f, BattlefieldGeometry.CellTopOffset, 0f);
            MeshCollider collider = picker.AddComponent<MeshCollider>();
            collider.sharedMesh = GetPickerMesh();
        }

        public static Mesh GetPickerMesh()
        {
            if (_pickerMesh != null)
            {
                return _pickerMesh;
            }
            float radius = BattlefieldGeometry.HexRadius * 0.97f;
            var vertices = new Vector3[7];
            vertices[0] = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                float angle = Mathf.Deg2Rad * (30f + i * 60f);
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }
            var triangles = new int[18];
            for (int i = 0; i < 6; i++)
            {
                // Clockwise when viewed from above, so a downward raycast hits the front face.
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % 6 + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            _pickerMesh = new Mesh { name = "Battlefield Picker Hex" };
            _pickerMesh.vertices = vertices;
            _pickerMesh.triangles = triangles;
            _pickerMesh.RecalculateBounds();
            _pickerMesh.RecalculateNormals();
            return _pickerMesh;
        }

        public static void SetLayerRecursively(GameObject root, int layer)
        {
            if (root == null)
            {
                return;
            }
            root.layer = layer;
            Transform transform = root.transform;
            for (int i = 0; i < transform.childCount; i++)
            {
                SetLayerRecursively(transform.GetChild(i).gameObject, layer);
            }
        }

        private static Vector3 MeasureLocalCenter(GameObject instance, Vector3 fallback)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds combined = default(Bounds);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || renderer is LineRenderer || renderer is TrailRenderer ||
                    renderer is ParticleSystemRenderer)
                {
                    continue;
                }
                Bounds bounds = renderer.bounds;
                if (bounds.size.sqrMagnitude <= 0.0000001f)
                {
                    continue;
                }
                if (!hasBounds)
                {
                    combined = bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(bounds);
                }
            }
            if (!hasBounds)
            {
                return fallback;
            }
            return instance.transform.InverseTransformPoint(combined.center);
        }
    }
}
