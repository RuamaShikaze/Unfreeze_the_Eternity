using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;
using Unfreeze.Eternity.Map.Serialization;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.Map.Editor
{
    public sealed partial class RegionEditorWindow
    {
        private PropertyValueKind _newPropertyKind = PropertyValueKind.Text;
        private string _newPropertyKey = string.Empty;
        private bool _newPropertyBool;
        private int _newPropertyInt;
        private double _newPropertyNumber;
        private string _newPropertyText = string.Empty;

        private void DrawSidePanel(Rect sideRect)
        {
            GUILayout.BeginArea(sideRect);
            EditorGUILayout.BeginVertical(
                EditorStyles.helpBox,
                GUILayout.ExpandWidth(true),
                GUILayout.ExpandHeight(true));

            if (_hasMessage)
            {
                EditorGUILayout.HelpBox(
                    _message,
                    _messageIsError ? MessageType.Error : MessageType.Info);
            }

            if (_region == null)
            {
                EditorGUILayout.HelpBox(
                    "尚未打开区域模板。\n\n使用顶部『新建』创建 RegionAsset，或从工程中把一个 RegionAsset 拖到顶部资产栏。也可以直接『导入 JSON』。",
                    MessageType.Info);
            }
            else
            {
                int tab = GUILayout.Toolbar(_sideTab, TabLabels, EditorStyles.toolbarButton);
                if (tab != _sideTab)
                {
                    _sideTab = tab;
                }

                _sideScroll = EditorGUILayout.BeginScrollView(
                    _sideScroll,
                    GUILayout.ExpandHeight(true));
                switch (_sideTab)
                {
                    case TabRegion:
                        DrawRegionTab();
                        break;
                    case TabShapes:
                        DrawShapesTab();
                        break;
                    case TabCell:
                        DrawCellTab();
                        break;
                    case TabPreview:
                        DrawPreviewTab();
                        break;
                }
                EditorGUILayout.EndScrollView();
            }

            EditorGUILayout.EndVertical();
            GUILayout.EndArea();
        }

        // ---------------------------------------------------------------------
        // Region tab
        // ---------------------------------------------------------------------

        private void DrawRegionTab()
        {
            EditorGUILayout.LabelField("区域信息", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("ID", _region.Id);

            string displayName = EditorGUILayout.DelayedTextField("显示名", _region.DisplayName);
            if (!string.Equals(displayName, _region.DisplayName, StringComparison.Ordinal))
            {
                string captured = displayName ?? string.Empty;
                TryMutate(() => _region.DisplayName = captured);
            }

            int version = EditorGUILayout.DelayedIntField("内容版本", _region.Version);
            if (version != _region.Version)
            {
                int captured = version;
                TryMutate(() => _region.Version = captured);
            }

            string kind = EditorGUILayout.DelayedTextField("用途 Kind", _region.Kind);
            if (!string.Equals(kind, _region.Kind, StringComparison.Ordinal))
            {
                string captured = kind ?? string.Empty;
                TryMutate(() => _region.Kind = captured);
            }

            string anchor = EditorGUILayout.DelayedTextField("锚点 Anchor", _region.Anchor);
            if (!string.Equals(anchor, _region.Anchor, StringComparison.Ordinal))
            {
                string captured = anchor ?? string.Empty;
                TryMutate(() => _region.Anchor = captured);
            }

            RegionObstacleFilter filter = (RegionObstacleFilter)EditorGUILayout.EnumPopup(
                "遮挡过滤",
                _region.ObstacleFilter);
            if (filter != _region.ObstacleFilter)
            {
                RegionObstacleFilter captured = filter;
                TryMutate(() => _region.ObstacleFilter = captured);
            }

            EditorGUILayout.LabelField("单元数", _region.CellCount.ToString(CultureInfo.InvariantCulture));
            EditorGUILayout.LabelField(
                "资产文件",
                _asset != null ? AssetDatabase.GetAssetPath(_asset) : "（仅内存，尚未保存为资产）");
            EditorGUILayout.Space();

            EditorGUILayout.LabelField("说明", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "区域是相对原点 (0,0) 的有限地格集合；使用时整体平移到锚点格。\n" +
                "用途 Kind 约定：enemy_attack / action_range / movement_range / teleport_range / zone / generic（也可自定义）。\n" +
                "锚点 Anchor 约定：actor / target / trigger / fixed；它只声明放置语义，实际锚点由调用方传入。\n" +
                "遮挡过滤：无 / AttackRange（读取 cell.blocks_attack_range）/ LineOfSight（读取 cell.blocks_line_of_sight）。",
                MessageType.None);
        }

        // ---------------------------------------------------------------------
        // Shapes tab
        // ---------------------------------------------------------------------

        private void DrawShapesTab()
        {
            EditorGUILayout.LabelField("添加规则形状", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "添加操作只新增不存在的格，已有格的逐格数值与属性会保留；需要重做时可用清空或撤销。",
                MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("正六边形 / 圆盘", EditorStyles.boldLabel);
            _diskCenterQ = EditorGUILayout.IntField("中心 Q", _diskCenterQ);
            _diskCenterR = EditorGUILayout.IntField("中心 R", _diskCenterR);
            _diskRadius = EditorGUILayout.IntField("半径", _diskRadius);
            if (GUILayout.Button("添加圆盘"))
            {
                AddDisk();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("环", EditorStyles.boldLabel);
            _ringCenterQ = EditorGUILayout.IntField("中心 Q", _ringCenterQ);
            _ringCenterR = EditorGUILayout.IntField("中心 R", _ringCenterR);
            _ringRadius = EditorGUILayout.IntField("半径", _ringRadius);
            if (GUILayout.Button("添加环"))
            {
                AddRing();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("线段", EditorStyles.boldLabel);
            _lineFromQ = EditorGUILayout.IntField("起点 Q", _lineFromQ);
            _lineFromR = EditorGUILayout.IntField("起点 R", _lineFromR);
            _lineToQ = EditorGUILayout.IntField("终点 Q", _lineToQ);
            _lineToR = EditorGUILayout.IntField("终点 R", _lineToR);
            if (GUILayout.Button("添加线段"))
            {
                AddLine();
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("清空全部单元"))
            {
                ClearAllCells();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("批量数值", EditorStyles.boldLabel);
            _batchValuesText = EditorGUILayout.TextField("逐格时序数值", _batchValuesText);
            if (GUILayout.Button("应用数值到全部单元"))
            {
                ApplyBatchValues();
            }
            if (GUILayout.Button("清空全部单元的数值"))
            {
                ClearAllValues();
            }
            EditorGUILayout.HelpBox(
                "数值按时序保存，例如敌方同格多段伤害可写为 2, 3；行动范围通常不需要逐格数值。\n" +
                "用逗号、分号或空格分隔；保留小数。",
                MessageType.None);
        }

        private void AddDisk()
        {
            if (!ValidateRadius(_diskRadius))
            {
                return;
            }
            TryAddShape(
                HexMath.GetDisk(new HexCoord(_diskCenterQ, _diskCenterR), _diskRadius),
                "已添加圆盘。");
        }

        private void AddRing()
        {
            if (!ValidateRadius(_ringRadius))
            {
                return;
            }
            TryAddShape(
                HexMath.GetRing(new HexCoord(_ringCenterQ, _ringCenterR), _ringRadius),
                "已添加环。");
        }

        private void AddLine()
        {
            HexCoord from = new HexCoord(_lineFromQ, _lineFromR);
            HexCoord to = new HexCoord(_lineToQ, _lineToR);
            if (HexCoord.Distance(from, to) > 500)
            {
                SetMessage("线段过长；请控制在 500 格以内。", true);
                return;
            }
            TryAddShape(HexMath.GetLine(from, to), "已添加线段。");
        }

        private bool ValidateRadius(int radius)
        {
            if (radius < 0)
            {
                SetMessage("半径不能为负数。", true);
                return false;
            }
            if (radius > 60)
            {
                SetMessage("半径过大；请先用不超过 60 的半径。", true);
                return false;
            }
            return true;
        }

        private void TryAddShape(IEnumerable<HexCoord> coords, string successMessage)
        {
            if (_region == null)
            {
                return;
            }
            var toAdd = new List<HexCoord>();
            var seen = new HashSet<HexCoord>();
            foreach (HexCoord coord in coords)
            {
                if (_region.HasCell(coord) || !seen.Add(coord))
                {
                    continue;
                }
                toAdd.Add(coord);
            }
            if (toAdd.Count == 0)
            {
                SetMessage("形状中的格已全部存在于当前区域。", false);
                return;
            }
            int added = toAdd.Count;
            if (TryMutate(
                () =>
                {
                    for (int i = 0; i < toAdd.Count; i++)
                    {
                        _region.AddCell(toAdd[i]);
                    }
                },
                successMessage))
            {
                _pendingFrame = true;
                SetMessage("新增了 " + added + " 个单元。", false);
                Repaint();
            }
        }

        private void ClearAllCells()
        {
            if (_region == null)
            {
                return;
            }
            if (_region.CellCount == 0)
            {
                SetMessage("区域已经为空。", false);
                return;
            }
            if (TryMutate(_region.ClearCells, "已清空全部单元。"))
            {
                _hasSelectedCell = false;
                _pendingFrame = true;
                Repaint();
            }
        }

        private void ApplyBatchValues()
        {
            if (_region == null)
            {
                return;
            }
            if (_region.CellCount == 0)
            {
                SetMessage("区域为空，没有可以赋值的单元。", true);
                return;
            }
            List<double> values;
            if (!TryParseValueList(_batchValuesText, out values))
            {
                SetMessage("逐格数值格式错误；请用逗号/分号/空格分隔的数。", true);
                return;
            }
            if (TryMutate(
                () =>
                {
                    foreach (KeyValuePair<HexCoord, RegionCellData> entry in _region.Cells)
                    {
                        entry.Value.SetValues(values);
                    }
                },
                "已把 " + values.Count + " 个时序数值应用到全部单元。"))
            {
                _previewResult = null;
            }
        }

        private void ClearAllValues()
        {
            if (_region == null)
            {
                return;
            }
            bool any = false;
            foreach (KeyValuePair<HexCoord, RegionCellData> entry in _region.Cells)
            {
                if (entry.Value.ValueCount > 0)
                {
                    any = true;
                    break;
                }
            }
            if (!any)
            {
                SetMessage("当前区域没有逐格数值。", false);
                return;
            }
            TryMutate(
                () =>
                {
                    foreach (KeyValuePair<HexCoord, RegionCellData> entry in _region.Cells)
                    {
                        entry.Value.ClearValues();
                    }
                },
                "已清空全部逐格数值。");
        }

        // ---------------------------------------------------------------------
        // Cell tab
        // ---------------------------------------------------------------------

        private void DrawCellTab()
        {
            if (!_hasSelectedCell || _region == null || !_region.HasCell(_selectedCoord))
            {
                EditorGUILayout.HelpBox(
                    "尚未选中区域单元。\n在画布上用『选择』或『绘格』点击一个单元后，可在此编辑它的逐格数值与属性。",
                    MessageType.Info);
                return;
            }

            RegionCellData cell = _region.GetCell(_selectedCoord);
            EditorGUILayout.LabelField("单元 (" + _selectedCoord.Q + ", " + _selectedCoord.R + ")", EditorStyles.boldLabel);

            EditorGUILayout.LabelField("逐格时序数值", EditorStyles.boldLabel);
            int valueCount = cell.ValueCount;
            for (int i = 0; i < valueCount; i++)
            {
                EditorGUILayout.BeginHorizontal();
                double current = cell.Values[i];
                double next = EditorGUILayout.DelayedDoubleField("值 " + (i + 1), current);
                if (!next.Equals(current))
                {
                    int index = i;
                    double captured = next;
                    TryMutate(() => cell.SetValue(index, captured));
                }
                bool remove = GUILayout.Button("×", GUILayout.Width(22f));
                EditorGUILayout.EndHorizontal();
                if (remove)
                {
                    int index = i;
                    TryMutate(() => cell.RemoveValueAt(index), "已删除一个数值。");
                    break;
                }
            }
            if (valueCount == 0)
            {
                EditorGUILayout.LabelField("（无数值）");
            }
            if (GUILayout.Button("添加数值"))
            {
                TryMutate(() => cell.AddValue(0d), "已添加数值。");
            }
            if (cell.ValueCount > 0 && GUILayout.Button("清空该单元数值"))
            {
                TryMutate(cell.ClearValues, "已清空该单元数值。");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("自定义属性", EditorStyles.boldLabel);
            var entries = new List<KeyValuePair<PropertyKey, PropertyValue>>(cell.Properties.Entries);
            for (int i = 0; i < entries.Count; i++)
            {
                PropertyKey key = entries[i].Key;
                PropertyValue value = entries[i].Value;
                bool changed = false;
                bool remove = false;
                PropertyValue nextValue = value;

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(key.Value, GUILayout.Width(132f));
                switch (value.Kind)
                {
                    case PropertyValueKind.Boolean:
                    {
                        bool current = value.AsBoolean();
                        bool next = EditorGUILayout.Toggle(current);
                        if (next != current)
                        {
                            changed = true;
                            nextValue = PropertyValue.FromBoolean(next);
                        }
                        break;
                    }
                    case PropertyValueKind.Integer:
                    {
                        int current = value.AsInteger();
                        int next = EditorGUILayout.DelayedIntField(current);
                        if (next != current)
                        {
                            changed = true;
                            nextValue = PropertyValue.FromInteger(next);
                        }
                        break;
                    }
                    case PropertyValueKind.Number:
                    {
                        double current = value.AsNumber();
                        double next = EditorGUILayout.DelayedDoubleField(current);
                        if (!next.Equals(current))
                        {
                            changed = true;
                            nextValue = PropertyValue.FromNumber(next);
                        }
                        break;
                    }
                    case PropertyValueKind.Text:
                    {
                        string current = value.AsText();
                        string next = EditorGUILayout.DelayedTextField(current);
                        if (!string.Equals(current, next, StringComparison.Ordinal))
                        {
                            changed = true;
                            nextValue = PropertyValue.FromText(next ?? string.Empty);
                        }
                        break;
                    }
                }
                if (GUILayout.Button("×", GUILayout.Width(22f)))
                {
                    remove = true;
                }
                EditorGUILayout.EndHorizontal();

                if (remove)
                {
                    TryMutate(() => cell.Properties.Remove(key));
                    continue;
                }
                if (changed)
                {
                    PropertyKey capturedKey = key;
                    PropertyValue capturedValue = nextValue;
                    TryMutate(() => cell.Properties.Set(capturedKey, capturedValue));
                }
            }
            if (entries.Count == 0)
            {
                EditorGUILayout.LabelField("（无属性）");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("添加自定义属性", EditorStyles.boldLabel);
            _newPropertyKey = EditorGUILayout.TextField("属性键", _newPropertyKey);
            _newPropertyKind = (PropertyValueKind)EditorGUILayout.EnumPopup("值类型", _newPropertyKind);
            DrawNewPropertyValueControls();
            if (GUILayout.Button("添加自定义属性"))
            {
                AddCustomProperty(cell);
            }
            EditorGUILayout.HelpBox(
                "自定义属性使用任意非空键；值类型为布尔/整数/浮点/文本。",
                MessageType.None);

            EditorGUILayout.Space();
            if (GUILayout.Button("删除选中单元"))
            {
                HexCoord coord = _selectedCoord;
                if (TryMutate(() => _region.RemoveCell(coord), "已删除单元 (" + coord.Q + ", " + coord.R + ")。"))
                {
                    _hasSelectedCell = false;
                }
            }
        }

        private void DrawNewPropertyValueControls()
        {
            switch (_newPropertyKind)
            {
                case PropertyValueKind.Boolean:
                    _newPropertyBool = EditorGUILayout.Toggle("值", _newPropertyBool);
                    break;
                case PropertyValueKind.Integer:
                    _newPropertyInt = EditorGUILayout.IntField("值", _newPropertyInt);
                    break;
                case PropertyValueKind.Number:
                    _newPropertyNumber = EditorGUILayout.DoubleField("值", _newPropertyNumber);
                    break;
                case PropertyValueKind.Text:
                    _newPropertyText = EditorGUILayout.TextField("值", _newPropertyText);
                    break;
            }
        }

        private void AddCustomProperty(RegionCellData cell)
        {
            if (string.IsNullOrWhiteSpace(_newPropertyKey))
            {
                SetMessage("属性键不能为空。", true);
                return;
            }
            PropertyKey key;
            try
            {
                key = new PropertyKey(_newPropertyKey);
            }
            catch (Exception exception)
            {
                SetMessage(exception.Message, true);
                return;
            }
            if (cell.Properties.ContainsKey(key))
            {
                SetMessage("该单元已有同名属性。", true);
                return;
            }

            PropertyValue value;
            switch (_newPropertyKind)
            {
                case PropertyValueKind.Boolean:
                    value = PropertyValue.FromBoolean(_newPropertyBool);
                    break;
                case PropertyValueKind.Integer:
                    value = PropertyValue.FromInteger(_newPropertyInt);
                    break;
                case PropertyValueKind.Number:
                    value = PropertyValue.FromNumber(_newPropertyNumber);
                    break;
                default:
                    value = PropertyValue.FromText(_newPropertyText ?? string.Empty);
                    break;
            }

            if (TryMutate(() => cell.Properties.Set(key, value), "已添加自定义属性 " + key))
            {
                _newPropertyKey = string.Empty;
                _newPropertyBool = false;
                _newPropertyInt = 0;
                _newPropertyNumber = 0d;
                _newPropertyText = string.Empty;
            }
        }

        // ---------------------------------------------------------------------
        // Preview tab
        // ---------------------------------------------------------------------

        private void DrawPreviewTab()
        {
            EditorGUILayout.LabelField("区域摘要", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("用途", _region.Kind);
            EditorGUILayout.LabelField("锚点", _region.Anchor);
            EditorGUILayout.LabelField("遮挡过滤", _region.ObstacleFilter.ToString());
            EditorGUILayout.LabelField("单元数", _region.CellCount.ToString(CultureInfo.InvariantCulture));
            if (_region.CellCount == 0)
            {
                EditorGUILayout.HelpBox(
                    "区域为空：仍可保存，但解析到地图时不会产生任何有效格。",
                    MessageType.Warning);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("解析到地图预览", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "把区域坐标平移到锚点单元所在平面；只保留地图中存在的格，并按区域的遮挡过滤设置裁剪。",
                MessageType.None);

            EditorGUI.BeginChangeCheck();
            _previewMapAsset = (MapAsset)EditorGUILayout.ObjectField(
                "地图资产",
                _previewMapAsset,
                typeof(MapAsset),
                false);
            _previewAnchorCellId = EditorGUILayout.IntField("锚点单元 ID", _previewAnchorCellId);
            _previewUseFilterOrigin = EditorGUILayout.ToggleLeft(
                "使用独立过滤起点",
                _previewUseFilterOrigin);
            using (new EditorGUI.DisabledScope(!_previewUseFilterOrigin))
            {
                _previewFilterOriginCellId = EditorGUILayout.IntField(
                    "过滤起点单元 ID",
                    _previewFilterOriginCellId);
            }
            if (EditorGUI.EndChangeCheck())
            {
                _previewResult = null;
            }

            if (GUILayout.Button("解析预览"))
            {
                ResolvePreview();
            }

            if (_previewResult == null)
            {
                EditorGUILayout.LabelField("尚未解析。");
                return;
            }

            RegionPlacementResult result = _previewResult;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(
                "原始 " + result.RawCells.Count +
                " / 有效 " + result.EffectiveCells.Count +
                " / 被遮挡 " + result.BlockedCount,
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField("使用遮挡过滤", result.Filter.ToString());
            EditorGUILayout.LabelField("过滤起点单元 ID", result.FilterOriginCellId.ToString(CultureInfo.InvariantCulture));
            if (result.Filter == RegionObstacleFilter.None)
            {
                EditorGUILayout.HelpBox("当前区域没有启用遮挡过滤。", MessageType.Info);
            }
            if (result.RawCells.Count > 0)
            {
                EditorGUILayout.LabelField("有效单元", FormatPlacements(result.EffectiveCells, 16));
            }
            if (result.HasBlockedCells)
            {
                EditorGUILayout.LabelField("被遮挡单元", FormatBlockedPlacements(result, 16));
            }
            EditorGUILayout.HelpBox(
                "预览不会修改地图或区域资产；“过滤起点”为空时默认使用锚点单元。",
                MessageType.None);
        }

        private void ResolvePreview()
        {
            if (_region == null)
            {
                return;
            }
            if (_previewMapAsset == null)
            {
                SetMessage("请先选择一个 MapAsset 作为预览地图。", true);
                return;
            }

            HexMap map;
            try
            {
                map = _previewMapAsset.ToHexMap();
            }
            catch (Exception exception)
            {
                SetMessage("加载预览地图失败：" + exception.Message, true);
                return;
            }

            try
            {
                _previewResult = RegionPlacementQuery.Resolve(
                    map,
                    _region,
                    _previewAnchorCellId,
                    filterOverride: null,
                    filterOriginCellId: _previewUseFilterOrigin
                        ? (int?)_previewFilterOriginCellId
                        : null,
                    includeNonPlayable: false);
                SetMessage(
                    "预览完成：原始 " + _previewResult.RawCells.Count +
                    " 格，有效 " + _previewResult.EffectiveCells.Count + " 格。",
                    false);
            }
            catch (Exception exception)
            {
                _previewResult = null;
                SetMessage("解析预览失败：" + exception.Message, true);
            }
        }

        private static string FormatPlacements(IReadOnlyList<RegionPlacement> placements, int maxCount)
        {
            if (placements == null || placements.Count == 0)
            {
                return "（无）";
            }
            var builder = new StringBuilder();
            int count = Math.Min(placements.Count, maxCount);
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }
                builder.Append(placements[i].MapCoord);
                builder.Append(" (#");
                builder.Append(placements[i].MapCellId);
                builder.Append(')');
            }
            if (placements.Count > count)
            {
                builder.Append(" … (+");
                builder.Append(placements.Count - count);
                builder.Append(')');
            }
            return builder.ToString();
        }

        private static string FormatBlockedPlacements(RegionPlacementResult result, int maxCount)
        {
            var effectiveIds = new HashSet<int>();
            for (int i = 0; i < result.EffectiveCells.Count; i++)
            {
                effectiveIds.Add(result.EffectiveCells[i].MapCellId);
            }
            var blocked = new List<RegionPlacement>();
            for (int i = 0; i < result.RawCells.Count; i++)
            {
                if (!effectiveIds.Contains(result.RawCells[i].MapCellId))
                {
                    blocked.Add(result.RawCells[i]);
                }
            }
            return FormatPlacements(blocked, maxCount);
        }

        // ---------------------------------------------------------------------
        // Shared helpers
        // ---------------------------------------------------------------------

        private static bool TryParseValueList(string text, out List<double> values)
        {
            values = new List<double>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            string[] tokens = text.Split(
                new[] { ',', ';', '，', ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                double value;
                if (!double.TryParse(
                    tokens[i],
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out value) ||
                    double.IsNaN(value) ||
                    double.IsInfinity(value))
                {
                    return false;
                }
                values.Add(value);
            }
            return values.Count > 0;
        }
    }
}
