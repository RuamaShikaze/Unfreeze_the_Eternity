using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Serialization;

namespace Unfreeze.Eternity.Map.Editor
{
    public sealed partial class MapEditorWindow
    {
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

            if (_map == null)
            {
                EditorGUILayout.HelpBox(
                    "尚未打开地图。\n\n使用顶部『新建』创建 MapAsset，或从工程中把一个 MapAsset 拖到顶部资产栏。也可以直接『导入 JSON』。",
                    MessageType.Info);
            }
            else
            {
                int tab = GUILayout.Toolbar(
                    _sideTab,
                    SideTabLabels,
                    EditorStyles.toolbarButton);
                if (tab != _sideTab)
                {
                    _sideTab = tab;
                }

                _sideScroll = EditorGUILayout.BeginScrollView(
                    _sideScroll,
                    GUILayout.ExpandHeight(true));
                switch (_sideTab)
                {
                    case TabMap:
                        DrawMapTab();
                        break;
                    case TabCell:
                        DrawCellTab();
                        break;
                    case TabLinks:
                        DrawLinksTab();
                        break;
                    case TabSlots:
                        DrawSlotsTab();
                        break;
                    case TabValidate:
                        DrawValidateTab();
                        break;
                }
                EditorGUILayout.EndScrollView();
            }

            EditorGUILayout.EndVertical();
            GUILayout.EndArea();
        }

        // ---------------------------------------------------------------------
        // Map tab
        // ---------------------------------------------------------------------

        private void DrawMapTab()
        {
            EditorGUILayout.LabelField("地图信息", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("ID", _map.Id);
            string displayName = EditorGUILayout.DelayedTextField("显示名", _map.DisplayName);
            if (!string.Equals(displayName, _map.DisplayName, StringComparison.Ordinal))
            {
                string captured = displayName ?? string.Empty;
                TryMutate(() => _map.DisplayName = captured);
            }
            int contentVersion = EditorGUILayout.DelayedIntField("内容版本", _map.Version);
            if (contentVersion != _map.Version)
            {
                int captured = contentVersion;
                TryMutate(() => _map.Version = captured);
            }
            EditorGUILayout.LabelField(
                "单元 / 连接 / 槽位",
                _map.CellCount + " / " + _map.LinkCount + " / " + _map.SlotCount);
            EditorGUILayout.LabelField(
                "当前平面",
                _plane + "（单元 " + _map.GetCellsOnPlane(_plane).Count + "）");
            EditorGUILayout.LabelField(
                "资产文件",
                _asset != null ? AssetDatabase.GetAssetPath(_asset) : "（仅内存，尚未保存为资产）");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("批量填充", EditorStyles.boldLabel);
            _fillCenterQ = EditorGUILayout.IntField("中心 Q", _fillCenterQ);
            _fillCenterR = EditorGUILayout.IntField("中心 R", _fillCenterR);
            _fillRadius = EditorGUILayout.IntField("半径", _fillRadius);
            if (GUILayout.Button("填充半径（仅新增）"))
            {
                FillDisk();
            }
            EditorGUILayout.HelpBox(
                "只添加尚不存在的单元，不覆盖已有属性。首张调试地图可用半径 9（271 格）。",
                MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("画布说明", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "颜色：蓝=可通行；棕=阻挡移动；紫=阻挡攻击或视线；灰=展示格。\n" +
                "P/E/I 标记 = 角色/怪物/道具出生点；Z/O/S = 区域/目标/其他槽位。\n" +
                "左键=当前工具；中键拖动=平移；滚轮=缩放；『适应视图』重新框选当前平面。",
                MessageType.None);
            if (_selectedCellId != 0)
            {
                EditorGUILayout.HelpBox(
                    "已选中单元 #" + _selectedCellId + "，切到『单元』页签可编辑属性。",
                    MessageType.Info);
            }
        }

        private void FillDisk()
        {
            if (_map == null)
            {
                return;
            }
            if (_fillRadius < 0)
            {
                SetMessage("半径不能为负数。", true);
                return;
            }
            if (_fillRadius > 60)
            {
                SetMessage("半径过大；请先用不超过 60 的半径。", true);
                return;
            }

            int plane = _plane;
            bool planeWasEmpty = _map.GetCellsOnPlane(plane).Count == 0;
            MapDocumentDto before;
            try
            {
                before = MapDocumentMapper.FromMap(_map);
            }
            catch (Exception exception)
            {
                SetMessage(exception.Message, true);
                return;
            }

            int added = 0;
            try
            {
                foreach (HexCoord coord in HexMath.GetDisk(
                    new HexCoord(_fillCenterQ, _fillCenterR),
                    _fillRadius))
                {
                    if (!_map.HasCellAt(coord, plane))
                    {
                        _map.AddCell(coord, plane);
                        added++;
                    }
                }
            }
            catch (Exception exception)
            {
                SetMessage("填充失败：" + exception.Message, true);
                return;
            }

            if (added == 0)
            {
                SetMessage("没有新增单元（目标区域已存在）。", false);
                return;
            }

            AddUndoSnapshot(before);
            MarkDirty();
            HexCell center;
            if (_map.TryGetCellAt(new HexCoord(_fillCenterQ, _fillCenterR), plane, out center))
            {
                _selectedCellId = center.Id;
            }
            if (planeWasEmpty)
            {
                _pendingFrame = true;
            }
            SetMessage("新增了 " + added + " 个单元。", false);
            Repaint();
        }

        // ---------------------------------------------------------------------
        // Cell tab
        // ---------------------------------------------------------------------

        private void DrawCellTab()
        {
            HexCell cell = null;
            if (_selectedCellId != 0)
            {
                _map.TryGetCell(_selectedCellId, out cell);
            }
            if (cell == null)
            {
                EditorGUILayout.HelpBox(
                    "尚未选中单元。\n在画布上用『选择』或『绘格』等工具点击一个单元，或在连接/槽位页签使用选中格按钮前也需要先在画布上选格。",
                    MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("单元 #" + cell.Id, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("位置", "平面 " + cell.Plane + "  " + cell.Coord);
            EditorGUILayout.LabelField("世界单位 (单位格大小 1)", FormatUnitCenter(cell.Coord));
            EditorGUILayout.Space();

            bool playable = ReadBoolean(cell, CellPropertyKeys.Playable, true);
            bool nextPlayable = EditorGUILayout.ToggleLeft(
                new GUIContent("可战斗 (cell.playable)", "关闭后该格成为展示格，不参与默认寻路与半径查询。"),
                playable);
            if (nextPlayable != playable)
            {
                bool captured = nextPlayable;
                TryMutate(() => cell.Properties.SetBoolean(CellPropertyKeys.Playable, captured));
            }

            bool passable = ReadBoolean(cell, CellPropertyKeys.Passable, true);
            bool nextPassable = EditorGUILayout.ToggleLeft(
                new GUIContent("可通行 (cell.passable)", "关闭后默认移动规则不能进入该格，但仍可被攻击范围覆盖。"),
                passable);
            if (nextPassable != passable)
            {
                bool captured = nextPassable;
                TryMutate(() => cell.Properties.SetBoolean(CellPropertyKeys.Passable, captured));
            }

            int moveCost = ReadInteger(cell, CellPropertyKeys.MoveCost, 1);
            int nextMoveCost = EditorGUILayout.DelayedIntField(
                new GUIContent("移动费用 (cell.move_cost)", "进入该格的默认费用；不能为负。"),
                moveCost);
            if (nextMoveCost != moveCost)
            {
                int captured = nextMoveCost;
                TryMutate(() => cell.Properties.SetInteger(CellPropertyKeys.MoveCost, captured));
            }

            bool blocksAttack = ReadBoolean(cell, CellPropertyKeys.BlocksAttackRange, false);
            bool nextBlocksAttack = EditorGUILayout.ToggleLeft(
                new GUIContent("阻挡攻击范围 (cell.blocks_attack_range)", "攻击范围直线查询会在此格被遮挡。"),
                blocksAttack);
            if (nextBlocksAttack != blocksAttack)
            {
                bool captured = nextBlocksAttack;
                TryMutate(() => cell.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, captured));
            }

            bool blocksSight = ReadBoolean(cell, CellPropertyKeys.BlocksLineOfSight, false);
            bool nextBlocksSight = EditorGUILayout.ToggleLeft(
                new GUIContent("阻挡视线 (cell.blocks_line_of_sight)", "视线查询会在此格被遮挡。"),
                blocksSight);
            if (nextBlocksSight != blocksSight)
            {
                bool captured = nextBlocksSight;
                TryMutate(() => cell.Properties.SetBoolean(CellPropertyKeys.BlocksLineOfSight, captured));
            }

            string terrain = ReadText(cell, CellPropertyKeys.Terrain, string.Empty);
            string nextTerrain = EditorGUILayout.DelayedTextField(
                new GUIContent("地形标识 (cell.terrain)", "语义地形字符串；规则如何解释由使用方决定。"),
                terrain);
            if (!string.Equals(terrain, nextTerrain, StringComparison.Ordinal))
            {
                string captured = nextTerrain ?? string.Empty;
                TryMutate(() => cell.Properties.SetText(CellPropertyKeys.Terrain, captured));
            }

            int elevation = ReadInteger(cell, CellPropertyKeys.Elevation, 0);
            int nextElevation = EditorGUILayout.DelayedIntField(
                new GUIContent("高程 (cell.elevation)", "仅存储；移动规则通过连接表达，不自动由此推导。"),
                elevation);
            if (nextElevation != elevation)
            {
                int captured = nextElevation;
                TryMutate(() => cell.Properties.SetInteger(CellPropertyKeys.Elevation, captured));
            }

            int cover = ReadInteger(cell, CellPropertyKeys.Cover, 0);
            int nextCover = EditorGUILayout.DelayedIntField(
                new GUIContent("掩体 (cell.cover)", "仅存储；当前查询不解释。"),
                cover);
            if (nextCover != cover)
            {
                int captured = nextCover;
                TryMutate(() => cell.Properties.SetInteger(CellPropertyKeys.Cover, captured));
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("自定义属性", EditorStyles.boldLabel);
            var entries = new List<KeyValuePair<PropertyKey, PropertyValue>>(cell.Properties.Entries);
            bool anyCustom = false;
            for (int i = 0; i < entries.Count; i++)
            {
                PropertyKey key = entries[i].Key;
                if (CellPropertyKeys.IsStandard(key))
                {
                    continue;
                }
                anyCustom = true;
                PropertyValue value = entries[i].Value;
                bool remove = false;
                bool changed = false;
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
            if (!anyCustom)
            {
                EditorGUILayout.LabelField("（无）");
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
                "自定义属性使用任意非标准键保存；类型为布尔/整数/浮点/文本。标准属性请用上方专用控件编辑。",
                MessageType.None);

            EditorGUILayout.Space();
            if (GUILayout.Button("删除选中单元"))
            {
                int cellId = cell.Id;
                if (TryMutate(() => _map.RemoveCell(cellId), "已删除单元 #" + cellId))
                {
                    _selectedCellId = 0;
                }
            }
            EditorGUILayout.HelpBox(
                "若该单元被连接或槽位引用，需先删除引用后再删除单元。",
                MessageType.None);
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

        private void AddCustomProperty(HexCell cell)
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
            if (CellPropertyKeys.IsStandard(key))
            {
                SetMessage("这是标准属性键，请使用上方专用控件编辑。", true);
                return;
            }
            if (cell.Properties.ContainsKey(key))
            {
                SetMessage("该单元已有同名自定义属性。", true);
                return;
            }
            PropertyValue value = BuildNewPropertyValue();
            if (TryMutate(
                () => cell.Properties.Set(key, value),
                "已添加自定义属性 " + key))
            {
                _newPropertyKey = string.Empty;
                _newPropertyBool = false;
                _newPropertyInt = 0;
                _newPropertyNumber = 0d;
                _newPropertyText = string.Empty;
            }
        }

        private PropertyValue BuildNewPropertyValue()
        {
            switch (_newPropertyKind)
            {
                case PropertyValueKind.Boolean:
                    return PropertyValue.FromBoolean(_newPropertyBool);
                case PropertyValueKind.Integer:
                    return PropertyValue.FromInteger(_newPropertyInt);
                case PropertyValueKind.Number:
                    return PropertyValue.FromNumber(_newPropertyNumber);
                default:
                    return PropertyValue.FromText(_newPropertyText ?? string.Empty);
            }
        }

        // ---------------------------------------------------------------------
        // Links tab
        // ---------------------------------------------------------------------

        private void DrawLinksTab()
        {
            EditorGUILayout.LabelField("现有连接", EditorStyles.boldLabel);
            bool any = false;
            foreach (MapLink link in new List<MapLink>(_map.Links))
            {
                any = true;
                EditorGUILayout.BeginHorizontal();
                string direction = link.IsBidirectional ? "↔" : "→";
                EditorGUILayout.LabelField(
                    "#" + link.Id + "  " + link.FromCellId + " " + direction + " " + link.ToCellId +
                    "  [" + link.Kind + "]  费用 " + link.Cost,
                    GUILayout.ExpandWidth(true));
                if (GUILayout.Button("删除", GUILayout.Width(50f)))
                {
                    int linkId = link.Id;
                    TryMutate(() => _map.RemoveLink(linkId), "已删除连接 #" + linkId);
                }
                EditorGUILayout.EndHorizontal();
            }
            if (!any)
            {
                EditorGUILayout.LabelField("（无）");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("新增连接", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            _newLinkFrom = EditorGUILayout.IntField("起点 ID", _newLinkFrom);
            if (GUILayout.Button("用选中", GUILayout.Width(64f)))
            {
                if (_selectedCellId != 0)
                {
                    _newLinkFrom = _selectedCellId;
                }
                else
                {
                    SetMessage("请先在画布上选择单元。", true);
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            _newLinkTo = EditorGUILayout.IntField("终点 ID", _newLinkTo);
            if (GUILayout.Button("用选中", GUILayout.Width(64f)))
            {
                if (_selectedCellId != 0)
                {
                    _newLinkTo = _selectedCellId;
                }
                else
                {
                    SetMessage("请先在画布上选择单元。", true);
                }
            }
            EditorGUILayout.EndHorizontal();

            _newLinkKind = EditorGUILayout.TextField("类型", _newLinkKind);
            _newLinkCost = EditorGUILayout.IntField("费用", _newLinkCost);
            _newLinkBidirectional = EditorGUILayout.ToggleLeft("双向", _newLinkBidirectional);
            if (GUILayout.Button("添加连接"))
            {
                int from = _newLinkFrom;
                int to = _newLinkTo;
                string kind = _newLinkKind;
                int cost = _newLinkCost;
                bool bidirectional = _newLinkBidirectional;
                TryMutate(
                    () => _map.AddLink(from, to, kind, bidirectional, cost),
                    "已添加连接 " + from + " → " + to + "。");
            }
            EditorGUILayout.HelpBox(
                "连接是显式图边，用于楼梯、梯子、传送、单向跌落等；普通同平面邻接无需创建连接。",
                MessageType.None);
        }

        // ---------------------------------------------------------------------
        // Slots tab
        // ---------------------------------------------------------------------

        private void DrawSlotsTab()
        {
            EditorGUILayout.LabelField("出生点 / 槽位", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "角色出生点、怪物出生点和道具点都使用槽位保存：类型分别为 spawn.player / spawn.enemy / spawn.item，位置由单元 ID 指定。\n" +
                "当前战斗流程按槽位名称读取位置，默认名称是 player_start、enemy_1、enemy_2；改名后需同步场景/战斗配置。",
                MessageType.None);

            string selectedCellText = "（无）";
            HexCell selectedCell;
            if (_selectedCellId != 0 && _map.TryGetCell(_selectedCellId, out selectedCell))
            {
                selectedCellText = "#" + selectedCell.Id + "  " + selectedCell.Coord + "  平面 " + selectedCell.Plane;
            }
            EditorGUILayout.LabelField("当前选中单元", selectedCellText);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("添加角色出生点"))
            {
                AddSpawnSlot(MapSlotKinds.PlayerSpawn, "player_start", false);
            }
            if (GUILayout.Button("添加怪物出生点"))
            {
                AddSpawnSlot(MapSlotKinds.EnemySpawn, "enemy", true);
            }
            if (GUILayout.Button("添加道具点"))
            {
                AddSpawnSlot(MapSlotKinds.ItemSpawn, "item", true);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox(
                "快捷添加会使用当前选中单元作为单格位置；请先在画布上选择一个单元。多个怪物/道具点请重复添加。",
                MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("当前地图槽位", EditorStyles.boldLabel);
            bool any = false;
            foreach (MapSlot slot in new List<MapSlot>(_map.Slots))
            {
                any = true;
                bool selected = string.Equals(slot.Name, _selectedSlotName, StringComparison.Ordinal);
                string rowLabel =
                    (selected ? "▶ " : string.Empty) +
                    slot.Name + "  [" + slot.Kind + "]  " + FormatCellIds(slot.CellIds, 4);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(rowLabel, EditorStyles.miniButton, GUILayout.ExpandWidth(true)))
                {
                    SelectSlot(slot.Name);
                }
                if (GUILayout.Button("删除", GUILayout.Width(50f)))
                {
                    string slotName = slot.Name;
                    if (TryMutate(() => _map.RemoveSlot(slotName), "已删除槽位 " + slotName + "。") &&
                        string.Equals(_selectedSlotName, slotName, StringComparison.Ordinal))
                    {
                        ClearSlotSelection();
                    }
                }
                EditorGUILayout.EndHorizontal();
            }
            if (!any)
            {
                EditorGUILayout.LabelField("（无）");
            }

            MapSlot selectedSlot = null;
            if (!string.IsNullOrEmpty(_selectedSlotName))
            {
                _map.TryGetSlot(_selectedSlotName, out selectedSlot);
                if (selectedSlot == null)
                {
                    ClearSlotSelection();
                }
            }
            if (selectedSlot != null)
            {
                EditorGUILayout.Space();
                DrawSelectedSlotEditor(selectedSlot);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("新增其他槽位", EditorStyles.boldLabel);
            _newSlotName = EditorGUILayout.TextField("名称", _newSlotName);
            _newSlotKind = EditorGUILayout.TextField("类型", _newSlotKind);
            EditorGUILayout.BeginHorizontal();
            _newSlotCellIds = EditorGUILayout.TextField("单元 ID 列表", _newSlotCellIds);
            if (GUILayout.Button("用选中", GUILayout.Width(64f)))
            {
                if (_selectedCellId != 0)
                {
                    _newSlotCellIds = _selectedCellId.ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    SetMessage("请先在画布上选择单元。", true);
                }
            }
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("添加槽位"))
            {
                AddSlotFromFields();
            }
            EditorGUILayout.HelpBox(
                "用于区域、目标、兴趣点或自定义槽位。单元 ID 可用逗号、分号或空格分隔；空槽位能保存但会被校验器报告。",
                MessageType.None);
        }

        private void DrawSelectedSlotEditor(MapSlot slot)
        {
            EditorGUILayout.LabelField("编辑槽位：" + slot.Name, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "名称/类型/单元修改后点击『应用修改』保存。类型也可用文本直接输入任意非空值。",
                MessageType.None);

            _slotEditName = EditorGUILayout.TextField("名称", _slotEditName);
            _slotEditKind = EditorGUILayout.TextField("类型", _slotEditKind);
            _slotEditCellIds = EditorGUILayout.TextField("单元 ID", _slotEditCellIds);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("替换为选中格"))
            {
                SetSlotEditCellsFromSelection(false);
            }
            if (GUILayout.Button("追加选中格"))
            {
                SetSlotEditCellsFromSelection(true);
            }
            if (GUILayout.Button("清空"))
            {
                _slotEditCellIds = string.Empty;
                SetMessage("已清空单元列表；点击『应用修改』生效。", false);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox(
                "标准类型：spawn.player / spawn.enemy / spawn.item / zone / objective / point_of_interest。\n" +
                "出生点通常只放一个单元；当前战斗流程对每个槽位取单元列表的第一个。",
                MessageType.None);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("应用修改"))
            {
                ApplySlotEdits(slot);
            }
            if (GUILayout.Button("还原"))
            {
                SyncSlotEditFields(slot);
                ClearMessage();
                Repaint();
            }
            EditorGUILayout.EndHorizontal();

            DrawSlotProperties(slot);
        }

        private void SelectSlot(string name)
        {
            MapSlot slot;
            if (_map == null || !_map.TryGetSlot(name, out slot))
            {
                ClearSlotSelection();
                return;
            }
            _selectedSlotName = slot.Name;
            SyncSlotEditFields(slot);
            ClearMessage();
            Repaint();
        }

        private void ClearSlotSelection()
        {
            _selectedSlotName = string.Empty;
            _slotEditName = string.Empty;
            _slotEditKind = string.Empty;
            _slotEditCellIds = string.Empty;
        }

        private void SyncSlotEditFields(MapSlot slot)
        {
            if (slot == null)
            {
                ClearSlotSelection();
                return;
            }
            _slotEditName = slot.Name;
            _slotEditKind = slot.Kind;
            _slotEditCellIds = string.Join(", ", slot.CellIds);
        }

        private void SetSlotEditCellsFromSelection(bool append)
        {
            HexCell selected;
            if (_selectedCellId == 0 || !_map.TryGetCell(_selectedCellId, out selected))
            {
                SetMessage("请先在画布上选择一个单元。", true);
                return;
            }
            string id = selected.Id.ToString(CultureInfo.InvariantCulture);
            if (append && !string.IsNullOrWhiteSpace(_slotEditCellIds))
            {
                _slotEditCellIds = _slotEditCellIds.Trim() + ", " + id;
            }
            else
            {
                _slotEditCellIds = id;
            }
            SetMessage(
                "已填入选中单元 #" + selected.Id + "；点击『应用修改』生效。",
                false);
        }

        private void ApplySlotEdits(MapSlot slot)
        {
            if (_map == null || slot == null)
            {
                return;
            }
            string newName = (_slotEditName ?? string.Empty).Trim();
            string newKind = (_slotEditKind ?? string.Empty).Trim();
            if (newName.Length == 0)
            {
                SetMessage("槽位名称不能为空。", true);
                return;
            }
            if (newKind.Length == 0)
            {
                SetMessage("槽位类型不能为空。", true);
                return;
            }
            if (!string.Equals(newName, slot.Name, StringComparison.Ordinal) &&
                _map.TryGetSlot(newName, out _))
            {
                SetMessage("槽位名称 '" + newName + "' 已存在。", true);
                return;
            }

            List<int> parsedCellIds;
            if (!TryParseCellIds(_slotEditCellIds, out parsedCellIds))
            {
                SetMessage("单元 ID 列表格式错误。", true);
                return;
            }
            List<int> cellIds = NormalizeSlotCellIds(parsedCellIds);
            for (int i = 0; i < cellIds.Count; i++)
            {
                HexCell ignored;
                if (!_map.TryGetCell(cellIds[i], out ignored))
                {
                    SetMessage("单元 #" + cellIds[i] + " 不存在。", true);
                    return;
                }
            }

            bool nameChanged = !string.Equals(newName, slot.Name, StringComparison.Ordinal);
            bool kindChanged = !string.Equals(newKind, slot.Kind, StringComparison.Ordinal);
            bool cellsChanged = !CellListsEqual(cellIds, slot.CellIds);
            if (!nameChanged && !kindChanged && !cellsChanged)
            {
                SyncSlotEditFields(slot);
                SetMessage("槽位没有修改。", false);
                return;
            }

            string oldName = slot.Name;
            if (TryMutate(
                () =>
                {
                    if (!string.Equals(oldName, newName, StringComparison.Ordinal))
                    {
                        _map.RenameSlot(oldName, newName);
                    }
                    _map.SetSlotKind(newName, newKind);
                    _map.SetSlotCells(newName, cellIds);
                },
                "已更新槽位 " + newName + "。"))
            {
                _selectedSlotName = newName;
                MapSlot updated;
                if (_map.TryGetSlot(newName, out updated))
                {
                    SyncSlotEditFields(updated);
                }
            }
        }

        private void AddSpawnSlot(string kind, string baseName, bool numberedFromOne)
        {
            if (_map == null)
            {
                return;
            }
            HexCell selected;
            if (_selectedCellId == 0 || !_map.TryGetCell(_selectedCellId, out selected))
            {
                SetMessage("请先在画布上选择出生点所在的单元。", true);
                return;
            }

            string name = MakeUniqueSlotName(baseName, numberedFromOne);
            int cellId = selected.Id;
            MapSlot created = null;
            if (TryMutate(
                () =>
                {
                    created = _map.AddSlot(name, kind, cellId);
                },
                "已添加快捷槽位。"))
            {
                _selectedSlotName = created.Name;
                SyncSlotEditFields(created);
                SetMessage(
                    "已添加" + SlotKindDisplayName(kind) + "槽位 " + created.Name +
                    "，单元 #" + cellId + "。",
                    false);
            }
        }

        private string MakeUniqueSlotName(string baseName, bool numberedFromOne)
        {
            if (!numberedFromOne && !_map.TryGetSlot(baseName, out _))
            {
                return baseName;
            }
            int index = numberedFromOne ? 1 : 2;
            while (true)
            {
                string candidate = baseName + "_" + index.ToString(CultureInfo.InvariantCulture);
                if (!_map.TryGetSlot(candidate, out _))
                {
                    return candidate;
                }
                index++;
            }
        }

        private static string SlotKindDisplayName(string kind)
        {
            if (string.Equals(kind, MapSlotKinds.PlayerSpawn, StringComparison.Ordinal))
            {
                return "角色出生点";
            }
            if (string.Equals(kind, MapSlotKinds.EnemySpawn, StringComparison.Ordinal))
            {
                return "怪物出生点";
            }
            if (string.Equals(kind, MapSlotKinds.ItemSpawn, StringComparison.Ordinal))
            {
                return "道具点";
            }
            if (string.Equals(kind, MapSlotKinds.Zone, StringComparison.Ordinal))
            {
                return "区域";
            }
            if (string.Equals(kind, MapSlotKinds.Objective, StringComparison.Ordinal))
            {
                return "目标";
            }
            if (string.Equals(kind, MapSlotKinds.PointOfInterest, StringComparison.Ordinal))
            {
                return "兴趣点";
            }
            return kind;
        }

        private static List<int> NormalizeSlotCellIds(List<int> ids)
        {
            var result = new List<int>();
            var seen = new HashSet<int>();
            for (int i = 0; i < ids.Count; i++)
            {
                if (seen.Add(ids[i]))
                {
                    result.Add(ids[i]);
                }
            }
            return result;
        }

        private static bool CellListsEqual(IReadOnlyList<int> a, IReadOnlyList<int> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }

        private void DrawSlotProperties(MapSlot slot)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("槽位属性", EditorStyles.boldLabel);
            var entries = new List<KeyValuePair<PropertyKey, PropertyValue>>(slot.Properties.Entries);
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
                    TryMutate(() => slot.Properties.Remove(key));
                    continue;
                }
                if (changed)
                {
                    PropertyKey capturedKey = key;
                    PropertyValue capturedValue = nextValue;
                    TryMutate(() => slot.Properties.Set(capturedKey, capturedValue));
                }
            }
            if (entries.Count == 0)
            {
                EditorGUILayout.LabelField("（无）");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("添加槽位属性", EditorStyles.boldLabel);
            _newSlotPropertyKey = EditorGUILayout.TextField("属性键", _newSlotPropertyKey);
            _newSlotPropertyKind = (PropertyValueKind)EditorGUILayout.EnumPopup(
                "值类型",
                _newSlotPropertyKind);
            DrawNewSlotPropertyValueControls();
            if (GUILayout.Button("添加槽位属性"))
            {
                AddSlotProperty(slot);
            }
            EditorGUILayout.HelpBox(
                "属性键可自由约定，地图包不解释其语义，例如 facing、enemy_id 或 item_id。",
                MessageType.None);
        }

        private void DrawNewSlotPropertyValueControls()
        {
            switch (_newSlotPropertyKind)
            {
                case PropertyValueKind.Boolean:
                    _newSlotPropertyBool = EditorGUILayout.Toggle("值", _newSlotPropertyBool);
                    break;
                case PropertyValueKind.Integer:
                    _newSlotPropertyInt = EditorGUILayout.IntField("值", _newSlotPropertyInt);
                    break;
                case PropertyValueKind.Number:
                    _newSlotPropertyNumber = EditorGUILayout.DoubleField("值", _newSlotPropertyNumber);
                    break;
                case PropertyValueKind.Text:
                    _newSlotPropertyText = EditorGUILayout.TextField("值", _newSlotPropertyText);
                    break;
            }
        }

        private void AddSlotProperty(MapSlot slot)
        {
            if (string.IsNullOrWhiteSpace(_newSlotPropertyKey))
            {
                SetMessage("属性键不能为空。", true);
                return;
            }
            PropertyKey key;
            try
            {
                key = new PropertyKey(_newSlotPropertyKey);
            }
            catch (Exception exception)
            {
                SetMessage(exception.Message, true);
                return;
            }
            if (slot.Properties.ContainsKey(key))
            {
                SetMessage("该槽位已有同名属性。", true);
                return;
            }

            PropertyValue value;
            switch (_newSlotPropertyKind)
            {
                case PropertyValueKind.Boolean:
                    value = PropertyValue.FromBoolean(_newSlotPropertyBool);
                    break;
                case PropertyValueKind.Integer:
                    value = PropertyValue.FromInteger(_newSlotPropertyInt);
                    break;
                case PropertyValueKind.Number:
                    value = PropertyValue.FromNumber(_newSlotPropertyNumber);
                    break;
                default:
                    value = PropertyValue.FromText(_newSlotPropertyText ?? string.Empty);
                    break;
            }

            if (TryMutate(() => slot.Properties.Set(key, value), "已添加槽位属性 " + key))
            {
                _newSlotPropertyKey = string.Empty;
                _newSlotPropertyBool = false;
                _newSlotPropertyInt = 0;
                _newSlotPropertyNumber = 0d;
                _newSlotPropertyText = string.Empty;
            }
        }

        private void AddSlotFromFields()
        {
            if (string.IsNullOrWhiteSpace(_newSlotName))
            {
                SetMessage("槽位名称不能为空。", true);
                return;
            }
            List<int> cellIds;
            if (!TryParseCellIds(_newSlotCellIds, out cellIds))
            {
                SetMessage("单元 ID 列表格式错误。", true);
                return;
            }
            string name = _newSlotName;
            string kind = _newSlotKind;
            MapSlot created = null;
            if (TryMutate(
                () =>
                {
                    created = _map.AddSlot(name, kind, cellIds);
                },
                "已添加槽位 " + name + "。"))
            {
                _newSlotName = string.Empty;
                _selectedSlotName = created.Name;
                SyncSlotEditFields(created);
            }
        }

        // ---------------------------------------------------------------------
        // Validation tab
        // ---------------------------------------------------------------------

        private void DrawValidateTab()
        {
            EditorGUILayout.LabelField("校验选项", EditorStyles.boldLabel);
            _validationMode = (MapConnectivityMode)EditorGUILayout.EnumPopup(
                "连通性模式",
                _validationMode);
            _validateConnectivity = EditorGUILayout.ToggleLeft(
                "检查可战斗区域连通性",
                _validateConnectivity);
            _validationUseRoot = EditorGUILayout.ToggleLeft(
                "指定连通性起点",
                _validationUseRoot);
            using (new EditorGUI.DisabledScope(!_validationUseRoot))
            {
                _validationRootCellId = EditorGUILayout.IntField("起点单元 ID", _validationRootCellId);
            }
            if (GUILayout.Button("运行校验"))
            {
                RunValidation();
            }
            EditorGUILayout.HelpBox(
                "Structural：按 playable 单元 + 同平面邻接 + 有向连接检查；\n" +
                "Traversable：只把 playable && passable 单元作为节点。\n" +
                "动态占位/临时阻挡不属于静态地图校验。",
                MessageType.None);

            if (_validationReport == null)
            {
                EditorGUILayout.LabelField("尚未运行校验。");
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(
                "结果：错误 " + _validationReport.ErrorCount +
                " / 警告 " + _validationReport.WarningCount +
                " / 信息 " + _validationReport.InfoCount +
                "（共 " + _validationReport.Diagnostics.Count + " 条）",
                EditorStyles.boldLabel);
            if (_validationReport.IsValid)
            {
                EditorGUILayout.HelpBox("校验通过。", MessageType.Info);
            }
            int shown = 0;
            for (int i = 0; i < _validationReport.Diagnostics.Count && shown < 40; i++)
            {
                MapDiagnostic diagnostic = _validationReport.Diagnostics[i];
                MessageType type = diagnostic.Severity == MapDiagnosticSeverity.Error
                    ? MessageType.Error
                    : (diagnostic.Severity == MapDiagnosticSeverity.Warning
                        ? MessageType.Warning
                        : MessageType.Info);
                EditorGUILayout.HelpBox(FormatDiagnostic(diagnostic), type);
                shown++;
            }
            if (_validationReport.Diagnostics.Count > shown)
            {
                EditorGUILayout.LabelField(
                    "其余 " + (_validationReport.Diagnostics.Count - shown) + " 条未显示。");
            }
        }

        private void RunValidation()
        {
            if (_map == null)
            {
                return;
            }
            try
            {
                var options = new MapValidationOptions
                {
                    ConnectivityMode = _validationMode,
                    RequirePlayableCellsConnected = _validateConnectivity,
                    StartCellId = _validationUseRoot ? (int?)_validationRootCellId : null
                };
                _validationReport = MapValidator.Validate(_map, options);
                SetMessage(
                    _validationReport.IsValid
                        ? "校验通过。"
                        : "校验发现 " + _validationReport.ErrorCount + " 个错误。",
                    !_validationReport.IsValid);
            }
            catch (Exception exception)
            {
                _validationReport = null;
                SetMessage("校验失败：" + exception.Message, true);
            }
        }

        private static string FormatDiagnostic(MapDiagnostic diagnostic)
        {
            string text = "[" + diagnostic.Code + "] " + diagnostic.Message;
            if (diagnostic.CellIds != null && diagnostic.CellIds.Count > 0)
            {
                text += "\n单元: " + FormatCellIds(diagnostic.CellIds, 24);
            }
            if (!string.IsNullOrEmpty(diagnostic.SlotName))
            {
                text += "\n槽位: " + diagnostic.SlotName;
            }
            if (diagnostic.LinkId.HasValue)
            {
                text += "\n连接: #" + diagnostic.LinkId.Value;
            }
            return text;
        }

        // ---------------------------------------------------------------------
        // Shared helpers
        // ---------------------------------------------------------------------

        private static bool ReadBoolean(HexCell cell, PropertyKey key, bool fallback)
        {
            PropertyValue value;
            if (cell.Properties.TryGetValue(key, out value) &&
                value.Kind == PropertyValueKind.Boolean)
            {
                return value.AsBoolean();
            }
            return fallback;
        }

        private static int ReadInteger(HexCell cell, PropertyKey key, int fallback)
        {
            PropertyValue value;
            if (cell.Properties.TryGetValue(key, out value) &&
                value.Kind == PropertyValueKind.Integer)
            {
                return value.AsInteger();
            }
            return fallback;
        }

        private static string ReadText(HexCell cell, PropertyKey key, string fallback)
        {
            PropertyValue value;
            if (cell.Properties.TryGetValue(key, out value) &&
                value.Kind == PropertyValueKind.Text)
            {
                return value.AsText();
            }
            return fallback;
        }

        private static string FormatUnitCenter(HexCoord coord)
        {
            double x = Math.Sqrt(3.0) * (coord.Q + coord.R * 0.5);
            double y = 1.5 * coord.R;
            return "(" + x.ToString("0.###", CultureInfo.InvariantCulture) + ", " +
                   y.ToString("0.###", CultureInfo.InvariantCulture) + ")";
        }

        private static bool TryParseCellIds(string text, out List<int> ids)
        {
            ids = new List<int>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }
            string[] tokens = text.Split(
                new[] { ',', ';', '，', ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                int id;
                if (!int.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
                {
                    return false;
                }
                ids.Add(id);
            }
            return true;
        }

        private static string FormatCellIds(IReadOnlyList<int> ids, int maxCount = 8)
        {
            if (ids == null || ids.Count == 0)
            {
                return "（无）";
            }
            string result = string.Empty;
            int count = Math.Min(ids.Count, maxCount);
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    result += ", ";
                }
                result += ids[i];
            }
            if (ids.Count > count)
            {
                result += " … (+" + (ids.Count - count) + ")";
            }
            return result;
        }
    }
}
