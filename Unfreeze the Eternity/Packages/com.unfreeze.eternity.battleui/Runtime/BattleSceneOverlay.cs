using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Map;

namespace Unfreeze.Eternity.BattleUI
{
    internal struct WorldLine
    {
        public int FromCellId;
        public int ToCellId;
        public Color Color;
    }

    /// <summary>
    /// UI hints drawn over a 3D battlefield owned by another system. This component never builds
    /// map tiles, unit tokens, a camera or a scene flow. It only discovers the active cell
    /// GameObjects (name convention "Cell_{cellId}_{kind}", already used by the battle lifecycle
    /// tutorial scene), draws temporary overlay markers/lines/icons, and exposes pointer picking.
    /// </summary>
    public sealed class BattleSceneOverlay : MonoBehaviour
    {
        private sealed class CellAnchor
        {
            public int CellId;
            public Transform Wrapper;
            public Vector3 TopCenter;
        }

        private sealed class OverlayLayer
        {
            public Transform Root;
            public readonly Dictionary<int, GameObject> Tiles = new Dictionary<int, GameObject>();
            public Color Color;
            public float YOffset;
        }

        private readonly Dictionary<int, CellAnchor> _anchors = new Dictionary<int, CellAnchor>();
        private readonly HashSet<int> _expectedCellIds = new HashSet<int>();
        private readonly Dictionary<string, OverlayLayer> _layers = new Dictionary<string, OverlayLayer>();
        private readonly Dictionary<int, TextMesh> _intentIcons = new Dictionary<int, TextMesh>();

        private BattleEngine _engine;
        private Camera _camera;
        private Transform _markerRoot;
        private Transform _intentLineRoot;
        private Transform _hoverLineRoot;
        private Transform _iconRoot;
        private Mesh _markerMesh;
        private float _markerRadius = 0.55f;
        private float _nearestCellDistance = 0.95f;
        private float _nextScanTime;

        public int AnchorRevision { get; private set; }

        internal void Initialize(BattleEngine engine, Camera viewCamera)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _camera = viewCamera;
            foreach (HexCell cell in engine.Map.Cells)
            {
                _expectedCellIds.Add(cell.Id);
            }

            _markerRoot = CreateRoot("CellHintMarkers");
            _intentLineRoot = CreateRoot("IntentLines");
            _hoverLineRoot = CreateRoot("HoverLines");
            _iconRoot = CreateRoot("IntentIcons");

            RefreshAnchors(true);
        }

        private void Update()
        {
            if (_anchors.Count >= _expectedCellIds.Count || Time.unscaledTime < _nextScanTime)
            {
                return;
            }
            _nextScanTime = Time.unscaledTime + 0.75f;
            RefreshAnchors(false);
        }

        private Transform CreateRoot(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        private static int ParseCellId(string objectName)
        {
            if (string.IsNullOrEmpty(objectName) ||
                !objectName.StartsWith("Cell_", StringComparison.Ordinal))
            {
                return 0;
            }
            int start = 5;
            int end = objectName.IndexOf('_', start);
            string token = end > start
                ? objectName.Substring(start, end - start)
                : objectName.Substring(start);
            int cellId;
            return int.TryParse(token, out cellId) ? cellId : 0;
        }

        private void RefreshAnchors(bool force)
        {
            Transform[] transforms = UnityEngine.Object.FindObjectsOfType<Transform>();
            var discovered = new Dictionary<int, CellAnchor>();
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform candidate = transforms[i];
                if (candidate == null)
                {
                    continue;
                }
                int cellId = ParseCellId(candidate.name);
                if (cellId <= 0 || !_expectedCellIds.Contains(cellId) || discovered.ContainsKey(cellId))
                {
                    continue;
                }

                Vector3 center = candidate.position;
                float top = candidate.position.y;
                bool hasBounds = false;
                Bounds bounds = default(Bounds);
                Renderer[] renderers = candidate.GetComponentsInChildren<Renderer>(true);
                for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                {
                    Renderer renderer = renderers[rendererIndex];
                    if (renderer == null || !renderer.enabled)
                    {
                        continue;
                    }
                    Bounds rendererBounds = renderer.bounds;
                    if (rendererBounds.size.sqrMagnitude <= 0.000001f)
                    {
                        continue;
                    }
                    if (!hasBounds)
                    {
                        bounds = rendererBounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(rendererBounds);
                    }
                }
                if (hasBounds)
                {
                    center = bounds.center;
                    top = bounds.max.y;
                }
                else
                {
                    top = candidate.position.y + 0.03f;
                }
                discovered[cellId] = new CellAnchor
                {
                    CellId = cellId,
                    Wrapper = candidate,
                    TopCenter = new Vector3(center.x, top, center.z)
                };
            }

            if (!force && discovered.Count == _anchors.Count)
            {
                return;
            }

            _anchors.Clear();
            foreach (KeyValuePair<int, CellAnchor> pair in discovered)
            {
                _anchors.Add(pair.Key, pair.Value);
            }
            RecalculateGeometry();
            ClearAllHints();
            AnchorRevision++;
        }

        private void RecalculateGeometry()
        {
            float nearest = float.MaxValue;
            var list = new List<CellAnchor>(_anchors.Values);
            for (int i = 0; i < list.Count; i++)
            {
                for (int j = i + 1; j < list.Count; j++)
                {
                    if (Mathf.Abs(list[i].Wrapper.position.y - list[j].Wrapper.position.y) > 0.35f)
                    {
                        continue;
                    }
                    float dx = list[i].Wrapper.position.x - list[j].Wrapper.position.x;
                    float dz = list[i].Wrapper.position.z - list[j].Wrapper.position.z;
                    float distance = Mathf.Sqrt(dx * dx + dz * dz);
                    if (distance > 0.2f && distance < nearest)
                    {
                        nearest = distance;
                    }
                }
            }
            if (nearest == float.MaxValue)
            {
                nearest = 0.95f;
            }
            _nearestCellDistance = nearest;
            _markerRadius = nearest / Mathf.Sqrt(3f) * 0.965f;
            _markerMesh = BuildHexMesh(_markerRadius);
        }

        internal bool TryPickCell(Ray ray, out int cellId)
        {
            cellId = 0;
            if (_anchors.Count == 0)
            {
                RefreshAnchors(true);
            }
            if (_anchors.Count == 0)
            {
                return false;
            }

            RaycastHit[] hits = Physics.RaycastAll(ray, 500f);
            float bestHitDistance = float.MaxValue;
            int bestHitCell = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].distance >= bestHitDistance)
                {
                    continue;
                }
                Transform current = hits[i].collider != null ? hits[i].collider.transform : null;
                int candidateId = 0;
                while (current != null)
                {
                    candidateId = ParseCellId(current.name);
                    if (candidateId > 0)
                    {
                        break;
                    }
                    current = current.parent;
                }
                if (candidateId > 0 && _anchors.ContainsKey(candidateId))
                {
                    bestHitDistance = hits[i].distance;
                    bestHitCell = candidateId;
                }
            }
            if (bestHitCell > 0)
            {
                cellId = bestHitCell;
                return true;
            }

            if (Mathf.Abs(ray.direction.y) < 0.00001f)
            {
                return false;
            }
            float bestDistance = float.MaxValue;
            float radiusSquared = _markerRadius * _markerRadius * 1.02f;
            foreach (CellAnchor anchor in _anchors.Values)
            {
                float distance = (anchor.TopCenter.y - ray.origin.y) / ray.direction.y;
                if (distance <= 0f || distance >= bestDistance)
                {
                    continue;
                }
                Vector3 point = ray.origin + ray.direction * distance;
                float dx = point.x - anchor.TopCenter.x;
                float dz = point.z - anchor.TopCenter.z;
                if (dx * dx + dz * dz <= radiusSquared)
                {
                    bestDistance = distance;
                    cellId = anchor.CellId;
                }
            }
            return cellId > 0;
        }

        internal bool TryGetCellTop(int cellId, out Vector3 topCenter)
        {
            CellAnchor anchor;
            if (_anchors.TryGetValue(cellId, out anchor))
            {
                topCenter = anchor.TopCenter;
                return true;
            }
            topCenter = Vector3.zero;
            return false;
        }

        internal bool TryGetCellHeadPosition(int cellId, out Vector3 headPosition)
        {
            CellAnchor anchor;
            if (_anchors.TryGetValue(cellId, out anchor))
            {
                float height = Mathf.Max(1.05f, _nearestCellDistance * 1.45f);
                headPosition = anchor.TopCenter + Vector3.up * height;
                return true;
            }
            headPosition = Vector3.zero;
            return false;
        }

        internal void SetOverlayCells(string layerName, IEnumerable<int> cellIds, Color color, float yOffset, float scale = 1f)
        {
            OverlayLayer layer;
            if (!_layers.TryGetValue(layerName, out layer))
            {
                Transform root = CreateRoot("Overlay_" + layerName);
                layer = new OverlayLayer { Root = root, Color = color, YOffset = yOffset };
                _layers.Add(layerName, layer);
            }

            if (layer.Color != color)
            {
                ClearLayer(layer);
                layer.Color = color;
                layer.YOffset = yOffset;
            }

            var wanted = new HashSet<int>();
            if (cellIds != null)
            {
                foreach (int cellId in cellIds)
                {
                    if (_anchors.ContainsKey(cellId))
                    {
                        wanted.Add(cellId);
                    }
                }
            }

            var remove = new List<int>();
            foreach (KeyValuePair<int, GameObject> pair in layer.Tiles)
            {
                if (!wanted.Contains(pair.Key))
                {
                    remove.Add(pair.Key);
                }
            }
            for (int i = 0; i < remove.Count; i++)
            {
                GameObject tile = layer.Tiles[remove[i]];
                layer.Tiles.Remove(remove[i]);
                if (tile != null)
                {
                    Destroy(tile);
                }
            }

            foreach (int cellId in wanted)
            {
                if (layer.Tiles.ContainsKey(cellId))
                {
                    continue;
                }
                Vector3 top = _anchors[cellId].TopCenter;
                var tile = new GameObject("Hint_" + layerName + "_" + cellId);
                tile.transform.SetParent(layer.Root, false);
                tile.transform.position = new Vector3(top.x, top.y + yOffset, top.z);
                MeshFilter filter = tile.AddComponent<MeshFilter>();
                filter.sharedMesh = _markerMesh;
                MeshRenderer renderer = tile.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = BattleUiVisuals.Transparent(color);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                layer.Tiles.Add(cellId, tile);
            }
        }

        internal void ClearOverlay(string layerName)
        {
            OverlayLayer layer;
            if (_layers.TryGetValue(layerName, out layer))
            {
                ClearLayer(layer);
            }
        }

        private static void ClearLayer(OverlayLayer layer)
        {
            foreach (KeyValuePair<int, GameObject> pair in layer.Tiles)
            {
                if (pair.Value != null)
                {
                    Destroy(pair.Value);
                }
            }
            layer.Tiles.Clear();
        }

        internal void SetIntentIndicators(IReadOnlyList<EnemyIntentPreview> previews)
        {
            ClearChildren(_iconRoot);
            _intentIcons.Clear();
            for (int i = 0; i < previews.Count; i++)
            {
                EnemyIntentPreview preview = previews[i];
                CellAnchor anchor;
                if (!_anchors.TryGetValue(preview.Enemy.CellId, out anchor))
                {
                    continue;
                }
                Color color = preview.HasAttack
                    ? UiPalette.Red
                    : preview.HasShield
                        ? UiPalette.Cyan
                        : preview.HasBuff
                            ? UiPalette.Amber
                            : preview.MoveSegments.Count > 0
                                ? UiPalette.Green
                                : UiPalette.Muted;
                var iconGo = new GameObject("IntentIcon_" + preview.Enemy.Id);
                iconGo.transform.SetParent(_iconRoot, false);
                float height = Mathf.Max(1.05f, _nearestCellDistance * 1.45f);
                iconGo.transform.position = anchor.TopCenter + Vector3.up * height;
                iconGo.AddComponent<MeshRenderer>();
                TextMesh text = iconGo.AddComponent<TextMesh>();
                text.font = BattleUiVisuals.UiFont;
                text.fontSize = 52;
                text.characterSize = 0.09f;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.text = preview.IconText;
                text.color = color;
                MeshRenderer renderer = iconGo.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = BattleUiVisuals.UiFont.material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                BillboardView billboard = iconGo.AddComponent<BillboardView>();
                billboard.ViewCamera = _camera;
                _intentIcons[preview.Enemy.Id] = text;
            }
        }

        internal void SetIntentMoves(IReadOnlyList<EnemyIntentPreview> previews)
        {
            ClearChildren(_intentLineRoot);
            for (int i = 0; i < previews.Count; i++)
            {
                EnemyIntentPreview preview = previews[i];
                for (int segmentIndex = 0; segmentIndex < preview.MoveSegments.Count; segmentIndex++)
                {
                    IntentMoveSegment segment = preview.MoveSegments[segmentIndex];
                    Vector3 from;
                    Vector3 to;
                    if (!TryGetCellTop(segment.FromCellId, out from) ||
                        !TryGetCellTop(segment.ToCellId, out to))
                    {
                        continue;
                    }
                    from += Vector3.up * 0.08f;
                    to += Vector3.up * 0.08f;
                    CreateLine(_intentLineRoot, "Move_" + preview.Enemy.Id + "_" + segmentIndex,
                        new[] { from, to }, new Color(0.3f, 0.85f, 0.9f, 0.95f), 0.055f);
                }
                if (preview.MoveSegments.Count > 0)
                {
                    int destination = preview.MoveSegments[preview.MoveSegments.Count - 1].ToCellId;
                    Vector3 center;
                    if (TryGetCellTop(destination, out center))
                    {
                        center += Vector3.up * 0.05f;
                        float radius = _markerRadius * 0.72f;
                        var ring = new Vector3[7];
                        for (int r = 0; r < 7; r++)
                        {
                            float angle = Mathf.Deg2Rad * (r * 60f);
                            ring[r] = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                        }
                        CreateLine(_intentLineRoot, "MoveDestination_" + preview.Enemy.Id, ring,
                            new Color(0.3f, 0.85f, 0.9f, 0.95f), 0.07f);
                    }
                }
            }
        }

        internal void SetHoverLines(IReadOnlyList<WorldLine> lines)
        {
            ClearChildren(_hoverLineRoot);
            if (lines == null)
            {
                return;
            }
            for (int i = 0; i < lines.Count; i++)
            {
                WorldLine line = lines[i];
                Vector3 from;
                Vector3 to;
                if (!TryGetCellTop(line.FromCellId, out from) ||
                    !TryGetCellTop(line.ToCellId, out to))
                {
                    continue;
                }
                from += Vector3.up * 0.12f;
                to += Vector3.up * 0.12f;
                CreateLine(_hoverLineRoot, "HoverLine_" + i, new[] { from, to }, line.Color, 0.05f);
            }
        }

        private void ClearAllHints()
        {
            foreach (KeyValuePair<string, OverlayLayer> pair in _layers)
            {
                ClearLayer(pair.Value);
            }
            ClearChildren(_intentLineRoot);
            ClearChildren(_hoverLineRoot);
            ClearChildren(_iconRoot);
            _intentIcons.Clear();
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null)
            {
                return;
            }
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
        }

        private LineRenderer CreateLine(Transform parent, string name, Vector3[] points, Color color, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.material = BattleUiVisuals.Transparent(color);
            line.startColor = color;
            line.endColor = color;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private static Mesh BuildHexMesh(float radius)
        {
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
                // Clockwise when viewed from above.
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % 6 + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "BattleSceneOverlay Hex" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
