using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.Map;

namespace Unfreeze.Eternity.Map.Editor
{
    public sealed partial class MapEditorWindow
    {
        private const float Sqrt3 = 1.7320508f;
        private static readonly Color CanvasBackground = new Color(0.105f, 0.115f, 0.14f, 1f);
        private static readonly Color OutlineColor = new Color(0.03f, 0.035f, 0.045f, 0.8f);
        private static readonly Color SelectedColor = new Color(1f, 0.84f, 0.18f, 1f);
        private static readonly Color HoverColor = new Color(1f, 1f, 1f, 0.6f);
        private static readonly Color LinkLineColor = new Color(0.98f, 0.68f, 0.25f, 0.9f);
        private static readonly Color SelectedSlotColor = new Color(0.35f, 0.95f, 1f, 0.95f);
        private static readonly Color PlayerSlotColor = new Color(0.3f, 0.95f, 0.5f, 1f);
        private static readonly Color EnemySlotColor = new Color(1f, 0.4f, 0.4f, 1f);
        private static readonly Color ItemSlotColor = new Color(1f, 0.82f, 0.25f, 1f);
        private static readonly Color ZoneSlotColor = new Color(0.55f, 0.72f, 0.95f, 1f);
        private static readonly Color ObjectiveSlotColor = new Color(0.7f, 0.9f, 0.9f, 1f);
        private static readonly Color OtherSlotColor = new Color(0.75f, 0.75f, 0.78f, 1f);

        private void HandleCanvasInput(Rect canvasRect)
        {
            UpdateMouseInfo(canvasRect);
            Event current = Event.current;
            if (current.type == EventType.Layout || current.type == EventType.Repaint)
            {
                return;
            }

            if (current.type == EventType.ScrollWheel)
            {
                if (_map != null && canvasRect.Contains(current.mousePosition))
                {
                    ZoomAt(current.mousePosition, canvasRect, current.delta.y);
                    current.Use();
                    Repaint();
                }
                return;
            }

            if (current.type == EventType.MouseDown)
            {
                if (!canvasRect.Contains(current.mousePosition))
                {
                    return;
                }
                if (current.button == 2)
                {
                    _isPanning = true;
                    _panStart = _pan;
                    _panStartMouse = current.mousePosition;
                    current.Use();
                    return;
                }
                if (current.button == 0 && _map != null)
                {
                    _leftDragging = true;
                    _strokeUndoPushed = false;
                    _strokeVisited.Clear();
                    if (_activeTool == MapTool.Select)
                    {
                        SelectAt(_mouseCoord);
                    }
                    else
                    {
                        _strokeVisited.Add(_mouseCoord);
                        ApplyToolAt(_mouseCoord, false);
                    }
                    current.Use();
                    Repaint();
                    return;
                }
            }

            if (current.type == EventType.MouseDrag)
            {
                if (_isPanning)
                {
                    _pan = _panStart + (current.mousePosition - _panStartMouse);
                    current.Use();
                    Repaint();
                    return;
                }
                if (_leftDragging && _map != null &&
                    canvasRect.Contains(current.mousePosition) &&
                    _activeTool != MapTool.Select &&
                    _strokeVisited.Add(_mouseCoord))
                {
                    ApplyToolAt(_mouseCoord, true);
                    current.Use();
                    Repaint();
                    return;
                }
            }

            if (current.type == EventType.MouseUp)
            {
                if (current.button == 2 && _isPanning)
                {
                    _isPanning = false;
                    current.Use();
                    return;
                }
                if (current.button == 0 && _leftDragging)
                {
                    EndLeftStroke();
                    current.Use();
                    Repaint();
                }
            }
        }

        private void ZoomAt(Vector2 mouse, Rect canvasRect, float scrollDelta)
        {
            if (Mathf.Approximately(scrollDelta, 0f))
            {
                return;
            }
            Vector2 local = mouse - canvasRect.position;
            Vector2 canvasCenter = new Vector2(canvasRect.width * 0.5f, canvasRect.height * 0.5f);
            Vector2 relative = local - canvasCenter - _pan;
            float factor = scrollDelta > 0f ? 0.9f : 1.1f;
            float nextSize = Mathf.Clamp(_cellSize * factor, 8f, 90f);
            if (Mathf.Approximately(nextSize, _cellSize))
            {
                return;
            }
            _pan = local - canvasCenter - relative * (nextSize / _cellSize);
            _cellSize = nextSize;
        }

        private void UpdateMouseInfo(Rect canvasRect)
        {
            if (_map == null || !canvasRect.Contains(Event.current.mousePosition))
            {
                _mouseInCanvas = false;
                return;
            }
            _mouseInCanvas = true;
            _mouseCoord = MouseToHex(Event.current.mousePosition, canvasRect);
        }

        private void ApplyToolAt(HexCoord coord, bool isDrag)
        {
            if (_map == null)
            {
                return;
            }

            HexCell existing;
            switch (_activeTool)
            {
                case MapTool.Select:
                    SelectAt(coord);
                    break;

                case MapTool.Paint:
                    if (_map.TryGetCellAt(coord, _plane, out existing))
                    {
                        _selectedCellId = existing.Id;
                    }
                    else
                    {
                        TryStrokeMutate(() =>
                        {
                            HexCell cell = _map.AddCell(coord, _plane);
                            _selectedCellId = cell.Id;
                        });
                    }
                    break;

                case MapTool.Erase:
                    if (_map.TryGetCellAt(coord, _plane, out existing))
                    {
                        int cellId = existing.Id;
                        if (TryStrokeMutate(() => _map.RemoveCell(cellId)) &&
                            _selectedCellId == cellId)
                        {
                            _selectedCellId = 0;
                        }
                    }
                    break;

                case MapTool.TogglePassable:
                    ToggleCellProperty(coord, CellPropertyKeys.Passable, true);
                    break;

                case MapTool.TogglePlayable:
                    ToggleCellProperty(coord, CellPropertyKeys.Playable, true);
                    break;

                case MapTool.ToggleBlocksAttack:
                    ToggleCellProperty(coord, CellPropertyKeys.BlocksAttackRange, false);
                    break;

                case MapTool.ToggleBlocksSight:
                    ToggleCellProperty(coord, CellPropertyKeys.BlocksLineOfSight, false);
                    break;
            }
        }

        private void ToggleCellProperty(HexCoord coord, PropertyKey key, bool fallback)
        {
            HexCell cell;
            if (_map == null || !_map.TryGetCellAt(coord, _plane, out cell))
            {
                _selectedCellId = 0;
                return;
            }
            bool current = ReadBoolean(cell, key, fallback);
            bool next = !current;
            if (TryStrokeMutate(() => cell.Properties.SetBoolean(key, next)))
            {
                _selectedCellId = cell.Id;
            }
        }

        private void SelectAt(HexCoord coord)
        {
            HexCell cell;
            if (_map != null && _map.TryGetCellAt(coord, _plane, out cell))
            {
                _selectedCellId = cell.Id;
            }
            else
            {
                _selectedCellId = 0;
            }
        }

        private void DrawCanvas(Rect canvasRect)
        {
            if (Event.current.type == EventType.Repaint && _pendingFrame)
            {
                FitToView(canvasRect);
                _pendingFrame = false;
                UpdateMouseInfo(canvasRect);
            }
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            MapEditorTextures.EnsureCreated();
            EnsureCanvasStyles();
            GUI.BeginGroup(canvasRect);
            EditorGUI.DrawRect(
                new Rect(0f, 0f, canvasRect.width, canvasRect.height),
                CanvasBackground);

            if (_map == null)
            {
                GUI.Label(
                    new Rect(24f, canvasRect.height * 0.5f - 50f, canvasRect.width - 48f, 100f),
                    "尚未打开地图。\n使用顶部『新建』创建 MapAsset，或选择一个已有 MapAsset。",
                    _canvasHintStyle);
                GUI.EndGroup();
                return;
            }

            IReadOnlyList<HexCell> planeCells = _map.GetCellsOnPlane(_plane);
            DrawCells(canvasRect, planeCells);
            DrawLinks(canvasRect);
            DrawSlotMarkers(canvasRect);
            DrawCellLabels(canvasRect, planeCells);
            DrawCellOutlines(canvasRect, planeCells);

            if (planeCells.Count == 0)
            {
                GUI.Label(
                    new Rect(24f, canvasRect.height * 0.5f - 50f, canvasRect.width - 48f, 100f),
                    "当前平面没有单元。\n在右侧『地图』页签使用『填充半径』，或用『绘格』工具点击放置单元。",
                    _canvasHintStyle);
            }

            GUI.color = Color.white;
            GUI.EndGroup();
        }

        private void DrawCells(Rect canvasRect, IReadOnlyList<HexCell> planeCells)
        {
            float width = Sqrt3 * _cellSize;
            float height = _cellSize * 2f;
            for (int i = 0; i < planeCells.Count; i++)
            {
                HexCell cell = planeCells[i];
                Vector2 center = CellScreenLocal(cell.Coord, canvasRect);
                Rect rect = new Rect(center.x - width * 0.5f, center.y - _cellSize, width, height);
                if (!IsRectVisible(rect, canvasRect))
                {
                    continue;
                }
                GUI.color = CellFillColor(cell);
                GUI.DrawTexture(rect, MapEditorTextures.Fill, ScaleMode.StretchToFill, true);
                GUI.color = OutlineColor;
                GUI.DrawTexture(rect, MapEditorTextures.Outline, ScaleMode.StretchToFill, true);
            }
            GUI.color = Color.white;
        }

        private void DrawLinks(Rect canvasRect)
        {
            if (_map.LinkCount == 0)
            {
                return;
            }
            foreach (MapLink link in _map.Links)
            {
                HexCell from;
                HexCell to;
                if (!_map.TryGetCell(link.FromCellId, out from) ||
                    !_map.TryGetCell(link.ToCellId, out to))
                {
                    continue;
                }
                if (from.Plane != _plane || to.Plane != _plane)
                {
                    continue;
                }
                Vector2 a = CellScreenLocal(from.Coord, canvasRect);
                Vector2 b = CellScreenLocal(to.Coord, canvasRect);
                DrawLine(a, b, LinkLineColor, 2f);
            }
            GUI.color = Color.white;
        }

        private void DrawSlotMarkers(Rect canvasRect)
        {
            if (_map == null || _map.SlotCount == 0)
            {
                return;
            }

            float width = Sqrt3 * _cellSize;
            float height = _cellSize * 2f;
            MapSlot selectedSlot;
            if (!string.IsNullOrEmpty(_selectedSlotName) &&
                _map.TryGetSlot(_selectedSlotName, out selectedSlot))
            {
                for (int i = 0; i < selectedSlot.CellIds.Count; i++)
                {
                    HexCell cell;
                    if (_map.TryGetCell(selectedSlot.CellIds[i], out cell) && cell.Plane == _plane)
                    {
                        DrawCellOutline(canvasRect, cell.Coord, width, height, SelectedSlotColor);
                    }
                }
            }

            if (_cellSize < 20f)
            {
                return;
            }

            var markersByCell = new Dictionary<int, List<MapSlot>>();
            foreach (MapSlot slot in _map.Slots)
            {
                if (!slot.IsPoint)
                {
                    continue;
                }
                HexCell cell;
                if (!_map.TryGetCell(slot.CellIds[0], out cell) || cell.Plane != _plane)
                {
                    continue;
                }
                List<MapSlot> markers;
                if (!markersByCell.TryGetValue(cell.Id, out markers))
                {
                    markers = new List<MapSlot>();
                    markersByCell.Add(cell.Id, markers);
                }
                markers.Add(slot);
            }

            const float badgeWidth = 15f;
            const float badgeHeight = 14f;
            foreach (KeyValuePair<int, List<MapSlot>> entry in markersByCell)
            {
                HexCell cell;
                if (!_map.TryGetCell(entry.Key, out cell))
                {
                    continue;
                }
                List<MapSlot> markers = entry.Value;
                Vector2 center = CellScreenLocal(cell.Coord, canvasRect);
                float totalWidth = markers.Count * badgeWidth + (markers.Count - 1);
                float startX = center.x - totalWidth * 0.5f;
                float top = center.y - (_cellSize + 8f) * 0.5f - badgeHeight * 0.5f;
                for (int i = 0; i < markers.Count; i++)
                {
                    Rect badge = new Rect(
                        startX + i * (badgeWidth + 1f),
                        top,
                        badgeWidth,
                        badgeHeight);
                    if (!IsRectVisible(badge, canvasRect))
                    {
                        continue;
                    }
                    EditorGUI.DrawRect(badge, SlotMarkerColor(markers[i].Kind));
                    GUI.color = Color.white;
                    GUI.Label(badge, SlotMarkerLabel(markers[i].Kind), _slotMarkerStyle);
                }
            }
            GUI.color = Color.white;
        }

        private static string SlotMarkerLabel(string kind)
        {
            if (string.Equals(kind, MapSlotKinds.PlayerSpawn, StringComparison.Ordinal))
            {
                return "P";
            }
            if (string.Equals(kind, MapSlotKinds.EnemySpawn, StringComparison.Ordinal))
            {
                return "E";
            }
            if (string.Equals(kind, MapSlotKinds.ItemSpawn, StringComparison.Ordinal))
            {
                return "I";
            }
            if (string.Equals(kind, MapSlotKinds.Zone, StringComparison.Ordinal))
            {
                return "Z";
            }
            if (string.Equals(kind, MapSlotKinds.Objective, StringComparison.Ordinal))
            {
                return "O";
            }
            return "S";
        }

        private static Color SlotMarkerColor(string kind)
        {
            if (string.Equals(kind, MapSlotKinds.PlayerSpawn, StringComparison.Ordinal))
            {
                return PlayerSlotColor;
            }
            if (string.Equals(kind, MapSlotKinds.EnemySpawn, StringComparison.Ordinal))
            {
                return EnemySlotColor;
            }
            if (string.Equals(kind, MapSlotKinds.ItemSpawn, StringComparison.Ordinal))
            {
                return ItemSlotColor;
            }
            if (string.Equals(kind, MapSlotKinds.Zone, StringComparison.Ordinal))
            {
                return ZoneSlotColor;
            }
            if (string.Equals(kind, MapSlotKinds.Objective, StringComparison.Ordinal))
            {
                return ObjectiveSlotColor;
            }
            return OtherSlotColor;
        }

        private void DrawCellLabels(Rect canvasRect, IReadOnlyList<HexCell> planeCells)
        {
            if (_cellSize < 15f)
            {
                return;
            }
            float width = Sqrt3 * _cellSize;
            for (int i = 0; i < planeCells.Count; i++)
            {
                HexCell cell = planeCells[i];
                Vector2 center = CellScreenLocal(cell.Coord, canvasRect);
                var rect = new Rect(center.x - width * 0.5f, center.y - 8f, width, 16f);
                if (!IsRectVisible(rect, canvasRect))
                {
                    continue;
                }
                GUI.Label(rect, cell.Id.ToString(), _cellLabelStyle);
            }
        }

        private void DrawCellOutlines(Rect canvasRect, IReadOnlyList<HexCell> planeCells)
        {
            float width = Sqrt3 * _cellSize;
            float height = _cellSize * 2f;

            if (_mouseInCanvas && _map != null)
            {
                HexCell hover;
                if (_map.TryGetCellAt(_mouseCoord, _plane, out hover) &&
                    hover.Id != _selectedCellId)
                {
                    DrawCellOutline(canvasRect, hover.Coord, width, height, HoverColor);
                }
            }

            if (_selectedCellId != 0)
            {
                HexCell selected;
                if (_map.TryGetCell(_selectedCellId, out selected) && selected.Plane == _plane)
                {
                    DrawCellOutline(canvasRect, selected.Coord, width, height, SelectedColor);
                }
            }
            GUI.color = Color.white;
        }

        private void DrawCellOutline(
            Rect canvasRect,
            HexCoord coord,
            float width,
            float height,
            Color color)
        {
            Vector2 center = CellScreenLocal(coord, canvasRect);
            var rect = new Rect(center.x - width * 0.5f, center.y - _cellSize, width, height);
            GUI.color = color;
            GUI.DrawTexture(rect, MapEditorTextures.Outline, ScaleMode.StretchToFill, true);
        }

        private void FitToView(Rect canvasRect)
        {
            if (_map == null)
            {
                _cellSize = 28f;
                _pan = Vector2.zero;
                return;
            }
            IReadOnlyList<HexCell> planeCells = _map.GetCellsOnPlane(_plane);
            if (planeCells.Count == 0)
            {
                _cellSize = 28f;
                _pan = Vector2.zero;
                return;
            }

            double minX = double.MaxValue;
            double maxX = double.MinValue;
            double minY = double.MaxValue;
            double maxY = double.MinValue;
            for (int i = 0; i < planeCells.Count; i++)
            {
                HexCoord coord = planeCells[i].Coord;
                double x = Math.Sqrt(3.0) * (coord.Q + coord.R * 0.5);
                double y = 1.5 * coord.R;
                minX = Math.Min(minX, x - Math.Sqrt(3.0) * 0.5);
                maxX = Math.Max(maxX, x + Math.Sqrt(3.0) * 0.5);
                minY = Math.Min(minY, y - 1.0);
                maxY = Math.Max(maxY, y + 1.0);
            }

            double boundsWidth = maxX - minX;
            double boundsHeight = maxY - minY;
            const float paddingUnits = 1.5f;
            float fitX = canvasRect.width / (float)(boundsWidth + paddingUnits);
            float fitY = canvasRect.height / (float)(boundsHeight + paddingUnits);
            _cellSize = Mathf.Clamp(Mathf.Min(fitX, fitY), 8f, 48f);
            double centerX = (minX + maxX) * 0.5;
            double centerY = (minY + maxY) * 0.5;
            _pan = new Vector2((float)(-centerX * _cellSize), (float)(-centerY * _cellSize));
        }

        private Vector2 CellScreenLocal(HexCoord coord, Rect canvasRect)
        {
            return new Vector2(
                canvasRect.width * 0.5f + _pan.x + Sqrt3 * _cellSize * (coord.Q + coord.R * 0.5f),
                canvasRect.height * 0.5f + _pan.y + 1.5f * _cellSize * coord.R);
        }

        private HexCoord MouseToHex(Vector2 mouse, Rect canvasRect)
        {
            Vector2 local = mouse - canvasRect.position;
            Vector2 canvasCenter = new Vector2(canvasRect.width * 0.5f, canvasRect.height * 0.5f);
            Vector2 relative = local - canvasCenter - _pan;
            double y = relative.y / _cellSize;
            double r = y / 1.5;
            double q = relative.x / (Math.Sqrt(3.0) * _cellSize) - r * 0.5;
            return HexMath.RoundCube(q, r, -q - r);
        }

        private static bool IsRectVisible(Rect rect, Rect canvasRect)
        {
            return rect.xMax >= 0f && rect.x <= canvasRect.width &&
                   rect.yMax >= 0f && rect.y <= canvasRect.height;
        }

        private static Color CellFillColor(HexCell cell)
        {
            if (!ReadBoolean(cell, CellPropertyKeys.Playable, true))
            {
                return new Color(0.24f, 0.24f, 0.27f, 1f);
            }
            if (!ReadBoolean(cell, CellPropertyKeys.Passable, true))
            {
                return new Color(0.40f, 0.28f, 0.22f, 1f);
            }
            if (ReadBoolean(cell, CellPropertyKeys.BlocksLineOfSight, false) ||
                ReadBoolean(cell, CellPropertyKeys.BlocksAttackRange, false))
            {
                return new Color(0.34f, 0.25f, 0.46f, 1f);
            }
            return new Color(0.17f, 0.33f, 0.45f, 1f);
        }

        private void EnsureCanvasStyles()
        {
            if (_cellLabelStyle == null)
            {
                _cellLabelStyle = new GUIStyle(EditorStyles.miniLabel);
                _cellLabelStyle.alignment = TextAnchor.MiddleCenter;
                _cellLabelStyle.clipping = TextClipping.Clip;
                _cellLabelStyle.wordWrap = false;
                _cellLabelStyle.fontSize = 10;
                _cellLabelStyle.normal.textColor = new Color(0.95f, 0.96f, 1f, 0.95f);
            }
            if (_canvasHintStyle == null)
            {
                _canvasHintStyle = new GUIStyle(EditorStyles.label);
                _canvasHintStyle.alignment = TextAnchor.MiddleCenter;
                _canvasHintStyle.wordWrap = true;
                _canvasHintStyle.fontSize = 13;
                _canvasHintStyle.normal.textColor = new Color(0.68f, 0.73f, 0.8f, 1f);
            }
            if (_slotMarkerStyle == null)
            {
                _slotMarkerStyle = new GUIStyle(EditorStyles.miniLabel);
                _slotMarkerStyle.alignment = TextAnchor.MiddleCenter;
                _slotMarkerStyle.clipping = TextClipping.Clip;
                _slotMarkerStyle.wordWrap = false;
                _slotMarkerStyle.fontSize = 9;
                _slotMarkerStyle.fontStyle = FontStyle.Bold;
                _slotMarkerStyle.normal.textColor = new Color(0.04f, 0.05f, 0.07f, 1f);
            }
        }

        private static void DrawLine(Vector2 from, Vector2 to, Color color, float thickness)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            if (length < 0.01f)
            {
                return;
            }
            Color previousColor = GUI.color;
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(
                Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg,
                from);
            GUI.DrawTexture(
                new Rect(from.x, from.y - thickness * 0.5f, length, thickness),
                MapEditorTextures.White,
                ScaleMode.StretchToFill,
                true);
            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }
    }
}
