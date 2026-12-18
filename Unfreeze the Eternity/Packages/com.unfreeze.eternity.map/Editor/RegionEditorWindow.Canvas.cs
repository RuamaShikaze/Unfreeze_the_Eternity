using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Map.Editor
{
    public sealed partial class RegionEditorWindow
    {
        private const float Sqrt3 = 1.7320508f;
        private static readonly Color CanvasBackground = new Color(0.105f, 0.115f, 0.14f, 1f);
        private static readonly Color RegionCellColor = new Color(0.17f, 0.33f, 0.45f, 1f);
        private static readonly Color RegionValueCellColor = new Color(0.32f, 0.27f, 0.48f, 1f);
        private static readonly Color OutlineColor = new Color(0.03f, 0.035f, 0.045f, 0.8f);
        private static readonly Color SelectedColor = new Color(1f, 0.84f, 0.18f, 1f);
        private static readonly Color HoverColor = new Color(1f, 1f, 1f, 0.6f);
        private static readonly Color OriginColor = new Color(0.28f, 0.95f, 0.58f, 0.95f);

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
                if (_region != null && canvasRect.Contains(current.mousePosition))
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
                if (current.button == 0 && _region != null)
                {
                    _leftDragging = true;
                    _strokeUndoPushed = false;
                    _strokeVisited.Clear();
                    if (_activeTool == RegionTool.Select)
                    {
                        SelectAt(_mouseCoord);
                    }
                    else
                    {
                        _strokeVisited.Add(_mouseCoord);
                        ApplyToolAt(_mouseCoord);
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
                if (_leftDragging && _region != null &&
                    canvasRect.Contains(current.mousePosition) &&
                    _activeTool != RegionTool.Select &&
                    _strokeVisited.Add(_mouseCoord))
                {
                    ApplyToolAt(_mouseCoord);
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
            float nextSize = Mathf.Clamp(_cellSize * factor, 8f, 120f);
            if (Mathf.Approximately(nextSize, _cellSize))
            {
                return;
            }
            _pan = local - canvasCenter - relative * (nextSize / _cellSize);
            _cellSize = nextSize;
        }

        private void UpdateMouseInfo(Rect canvasRect)
        {
            if (_region == null || !canvasRect.Contains(Event.current.mousePosition))
            {
                _mouseInCanvas = false;
                return;
            }
            _mouseInCanvas = true;
            _mouseCoord = MouseToHex(Event.current.mousePosition, canvasRect);
        }

        private void ApplyToolAt(HexCoord coord)
        {
            if (_region == null)
            {
                return;
            }

            if (_activeTool == RegionTool.Paint)
            {
                if (_region.HasCell(coord))
                {
                    _hasSelectedCell = true;
                    _selectedCoord = coord;
                }
                else if (TryStrokeMutate(() =>
                {
                    _region.AddCell(coord);
                    _hasSelectedCell = true;
                    _selectedCoord = coord;
                }))
                {
                    _pendingFrame = false;
                }
            }
            else if (_activeTool == RegionTool.Erase)
            {
                if (_region.HasCell(coord))
                {
                    bool removed = false;
                    if (TryStrokeMutate(() => { removed = _region.RemoveCell(coord); }) && removed)
                    {
                        if (_hasSelectedCell && _selectedCoord == coord)
                        {
                            _hasSelectedCell = false;
                        }
                    }
                }
            }
            else
            {
                SelectAt(coord);
            }
        }

        private void SelectAt(HexCoord coord)
        {
            if (_region != null && _region.HasCell(coord))
            {
                _hasSelectedCell = true;
                _selectedCoord = coord;
            }
            else
            {
                _hasSelectedCell = false;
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
            EnsureRegionCanvasStyles();
            GUI.BeginGroup(canvasRect);
            EditorGUI.DrawRect(
                new Rect(0f, 0f, canvasRect.width, canvasRect.height),
                CanvasBackground);

            if (_region == null)
            {
                GUI.Label(
                    new Rect(24f, canvasRect.height * 0.5f - 50f, canvasRect.width - 48f, 100f),
                    "尚未打开区域模板。\n使用顶部『新建』创建 RegionAsset，或选择一个已有 RegionAsset。",
                    _canvasHintStyle);
                GUI.EndGroup();
                return;
            }

            DrawRegionCells(canvasRect);
            DrawOriginMarker(canvasRect);
            DrawCellValues(canvasRect);
            DrawCellOutlines(canvasRect);

            if (_region.CellCount == 0)
            {
                GUI.Label(
                    new Rect(24f, canvasRect.height * 0.5f - 50f, canvasRect.width - 48f, 100f),
                    "区域为空。\n在右侧『形状』页签添加正六边形/环/线段，或用『绘格』工具点击画布。",
                    _canvasHintStyle);
            }

            GUI.color = Color.white;
            GUI.EndGroup();
        }

        private void DrawRegionCells(Rect canvasRect)
        {
            float width = Sqrt3 * _cellSize;
            float height = _cellSize * 2f;
            foreach (KeyValuePair<HexCoord, RegionCellData> entry in _region.Cells)
            {
                Vector2 center = CellScreenLocal(entry.Key, canvasRect);
                Rect rect = new Rect(center.x - width * 0.5f, center.y - _cellSize, width, height);
                if (!IsRectVisible(rect, canvasRect))
                {
                    continue;
                }
                GUI.color = entry.Value.ValueCount > 0 ? RegionValueCellColor : RegionCellColor;
                GUI.DrawTexture(rect, MapEditorTextures.Fill, ScaleMode.StretchToFill, true);
                GUI.color = OutlineColor;
                GUI.DrawTexture(rect, MapEditorTextures.Outline, ScaleMode.StretchToFill, true);
            }
            GUI.color = Color.white;
        }

        private void DrawOriginMarker(Rect canvasRect)
        {
            Vector2 origin = CellScreenLocal(HexCoord.Origin, canvasRect);
            if (_region.HasCell(HexCoord.Origin))
            {
                float width = Sqrt3 * _cellSize;
                var rect = new Rect(origin.x - width * 0.5f, origin.y - _cellSize, width, _cellSize * 2f);
                GUI.color = OriginColor;
                GUI.DrawTexture(rect, MapEditorTextures.Outline, ScaleMode.StretchToFill, true);
                return;
            }

            float arm = Mathf.Clamp(_cellSize * 0.35f, 5f, 16f);
            DrawLine(
                new Vector2(origin.x - arm, origin.y),
                new Vector2(origin.x + arm, origin.y),
                OriginColor,
                1.5f);
            DrawLine(
                new Vector2(origin.x, origin.y - arm),
                new Vector2(origin.x, origin.y + arm),
                OriginColor,
                1.5f);
        }

        private void DrawCellValues(Rect canvasRect)
        {
            if (_cellSize < 16f)
            {
                return;
            }
            float width = Sqrt3 * _cellSize;
            foreach (KeyValuePair<HexCoord, RegionCellData> entry in _region.Cells)
            {
                if (entry.Value.ValueCount == 0)
                {
                    continue;
                }
                Vector2 center = CellScreenLocal(entry.Key, canvasRect);
                var rect = new Rect(center.x - width * 0.5f, center.y - 8f, width, 16f);
                if (!IsRectVisible(rect, canvasRect))
                {
                    continue;
                }
                GUI.Label(rect, FormatValues(entry.Value), _cellValueStyle);
            }
        }

        private void DrawCellOutlines(Rect canvasRect)
        {
            float width = Sqrt3 * _cellSize;
            float height = _cellSize * 2f;

            if (_mouseInCanvas && _region != null)
            {
                if (_region.HasCell(_mouseCoord) &&
                    (!_hasSelectedCell || _mouseCoord != _selectedCoord))
                {
                    DrawCellOutline(canvasRect, _mouseCoord, width, height, HoverColor);
                }
            }

            if (_hasSelectedCell && _region.HasCell(_selectedCoord))
            {
                DrawCellOutline(canvasRect, _selectedCoord, width, height, SelectedColor);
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
            if (_region == null)
            {
                _cellSize = 32f;
                _pan = Vector2.zero;
                return;
            }

            double minX;
            double maxX;
            double minY;
            double maxY;
            if (_region.CellCount == 0)
            {
                var origin = new HexCoord(0, 0);
                SetBounds(origin, out minX, out maxX, out minY, out maxY);
            }
            else
            {
                minX = double.MaxValue;
                maxX = double.MinValue;
                minY = double.MaxValue;
                maxY = double.MinValue;
                foreach (HexCoord coord in _region.Coordinates)
                {
                    AccumulateBounds(coord, ref minX, ref maxX, ref minY, ref maxY);
                }
                AccumulateBounds(HexCoord.Origin, ref minX, ref maxX, ref minY, ref maxY);
            }

            double boundsWidth = maxX - minX;
            double boundsHeight = maxY - minY;
            const float paddingUnits = 1.5f;
            float fitX = canvasRect.width / (float)(boundsWidth + paddingUnits);
            float fitY = canvasRect.height / (float)(boundsHeight + paddingUnits);
            _cellSize = Mathf.Clamp(Mathf.Min(fitX, fitY), 10f, 64f);
            double centerX = (minX + maxX) * 0.5;
            double centerY = (minY + maxY) * 0.5;
            _pan = new Vector2((float)(-centerX * _cellSize), (float)(-centerY * _cellSize));
        }

        private static void SetBounds(
            HexCoord coord,
            out double minX,
            out double maxX,
            out double minY,
            out double maxY)
        {
            minX = double.MaxValue;
            maxX = double.MinValue;
            minY = double.MaxValue;
            maxY = double.MinValue;
            AccumulateBounds(coord, ref minX, ref maxX, ref minY, ref maxY);
        }

        private static void AccumulateBounds(
            HexCoord coord,
            ref double minX,
            ref double maxX,
            ref double minY,
            ref double maxY)
        {
            double x = Math.Sqrt(3.0) * (coord.Q + coord.R * 0.5);
            double y = 1.5 * coord.R;
            minX = Math.Min(minX, x - Math.Sqrt(3.0) * 0.5);
            maxX = Math.Max(maxX, x + Math.Sqrt(3.0) * 0.5);
            minY = Math.Min(minY, y - 1.0);
            maxY = Math.Max(maxY, y + 1.0);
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

        private static string FormatValues(RegionCellData data)
        {
            var builder = new StringBuilder();
            for (int i = 0; i < data.Values.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }
                builder.Append(data.Values[i].ToString("0.###", CultureInfo.InvariantCulture));
            }
            return builder.ToString();
        }

        private void EnsureRegionCanvasStyles()
        {
            if (_cellValueStyle == null)
            {
                _cellValueStyle = new GUIStyle(EditorStyles.miniLabel);
                _cellValueStyle.alignment = TextAnchor.MiddleCenter;
                _cellValueStyle.clipping = TextClipping.Clip;
                _cellValueStyle.wordWrap = false;
                _cellValueStyle.fontSize = 10;
                _cellValueStyle.normal.textColor = new Color(0.95f, 0.96f, 1f, 0.98f);
            }
            if (_canvasHintStyle == null)
            {
                _canvasHintStyle = new GUIStyle(EditorStyles.label);
                _canvasHintStyle.alignment = TextAnchor.MiddleCenter;
                _canvasHintStyle.wordWrap = true;
                _canvasHintStyle.fontSize = 13;
                _canvasHintStyle.normal.textColor = new Color(0.68f, 0.73f, 0.8f, 1f);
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
