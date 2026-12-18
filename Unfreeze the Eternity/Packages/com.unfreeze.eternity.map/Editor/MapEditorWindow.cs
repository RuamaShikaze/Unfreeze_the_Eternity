using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Serialization;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.Map.Editor
{
    /// <summary>
    /// IMGUI map editor built on top of the engine-neutral Core and Queries assemblies.
    /// Editing uses transient HexMap working copies and serializes through MapDocumentMapper;
    /// nothing here changes the runtime data format.
    /// </summary>
    public sealed partial class MapEditorWindow : EditorWindow
    {
        private const string LastAssetGuidPref = "Unfreeze.Eternity.MapEditor.LastAssetGuid";
        private const float SidePanelWidth = 430f;
        private const int MaxUndo = 50;

        private const int TabMap = 0;
        private const int TabCell = 1;
        private const int TabLinks = 2;
        private const int TabSlots = 3;
        private const int TabValidate = 4;

        private static readonly string[] ToolLabels =
        {
            "选择", "绘格", "擦除", "阻挡移动", "展示格", "阻挡攻击", "阻挡视线"
        };

        private static readonly string[] SideTabLabels =
        {
            "地图", "单元", "连接", "出生点/槽位", "校验"
        };

        private enum MapTool
        {
            Select = 0,
            Paint = 1,
            Erase = 2,
            TogglePassable = 3,
            TogglePlayable = 4,
            ToggleBlocksAttack = 5,
            ToggleBlocksSight = 6
        }

        private MapAsset _asset;
        private HexMap _map;
        private bool _dirty;
        private bool _pendingFrame;
        private string _message = string.Empty;
        private bool _hasMessage;
        private bool _messageIsError;

        private MapTool _activeTool = MapTool.Select;
        private int _sideTab = TabMap;
        private int _plane;
        private int _selectedCellId;
        private Rect _canvasRect;
        private float _cellSize = 28f;
        private Vector2 _pan;
        private Vector2 _sideScroll;

        private readonly List<MapDocumentDto> _undoStack = new List<MapDocumentDto>();
        private readonly List<MapDocumentDto> _redoStack = new List<MapDocumentDto>();

        private bool _mouseInCanvas;
        private HexCoord _mouseCoord;

        private bool _isPanning;
        private Vector2 _panStart;
        private Vector2 _panStartMouse;
        private bool _leftDragging;
        private bool _strokeUndoPushed;
        private readonly HashSet<HexCoord> _strokeVisited = new HashSet<HexCoord>();

        private MapValidationReport _validationReport;
        private MapConnectivityMode _validationMode = MapConnectivityMode.Structural;
        private bool _validateConnectivity = true;
        private bool _validationUseRoot;
        private int _validationRootCellId = 1;

        private int _fillCenterQ;
        private int _fillCenterR;
        private int _fillRadius = 9;

        private PropertyValueKind _newPropertyKind = PropertyValueKind.Text;
        private string _newPropertyKey = string.Empty;
        private bool _newPropertyBool;
        private int _newPropertyInt;
        private double _newPropertyNumber;
        private string _newPropertyText = string.Empty;

        private int _newLinkFrom;
        private int _newLinkTo;
        private string _newLinkKind = MapLinkKinds.Stairs;
        private int _newLinkCost = 1;
        private bool _newLinkBidirectional = true;

        private string _newSlotName = string.Empty;
        private string _newSlotKind = MapSlotKinds.Zone;
        private string _newSlotCellIds = string.Empty;
        private string _selectedSlotName = string.Empty;
        private string _slotEditName = string.Empty;
        private string _slotEditKind = string.Empty;
        private string _slotEditCellIds = string.Empty;

        private PropertyValueKind _newSlotPropertyKind = PropertyValueKind.Text;
        private string _newSlotPropertyKey = string.Empty;
        private bool _newSlotPropertyBool;
        private int _newSlotPropertyInt;
        private double _newSlotPropertyNumber;
        private string _newSlotPropertyText = string.Empty;

        private GUIStyle _cellLabelStyle;
        private GUIStyle _canvasHintStyle;
        private GUIStyle _slotMarkerStyle;

        private void OnEnable()
        {
            titleContent = new GUIContent("Hex Map Editor");
            minSize = new Vector2(1080f, 640f);
            wantsMouseMove = true;

            string guid = EditorPrefs.GetString(LastAssetGuidPref, string.Empty);
            if (string.IsNullOrEmpty(guid))
            {
                return;
            }
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            MapAsset asset = AssetDatabase.LoadAssetAtPath<MapAsset>(path);
            if (asset != null)
            {
                TryLoadAsset(asset);
            }
        }

        private void OnLostFocus()
        {
            _isPanning = false;
            EndLeftStroke();
            _mouseInCanvas = false;
            Repaint();
        }

        public static void OpenWindow()
        {
            MapEditorWindow window = GetWindow<MapEditorWindow>();
            window.titleContent = new GUIContent("Hex Map Editor");
            window.Show();
        }

        public static void OpenAsset(MapAsset asset)
        {
            if (asset == null)
            {
                return;
            }
            MapEditorWindow window = GetWindow<MapEditorWindow>();
            window.Show();
            window.RequestOpenAsset(asset);
        }

        private void OnGUI()
        {
            DrawToolbar();
            float toolbarBottom = GUILayoutUtility.GetLastRect().yMax;

            float contentHeight = Mathf.Max(100f, position.height - toolbarBottom);
            Rect canvasRect = new Rect(
                0f,
                toolbarBottom,
                Mathf.Max(100f, position.width - SidePanelWidth),
                contentHeight);
            Rect sideRect = new Rect(
                position.width - SidePanelWidth,
                toolbarBottom,
                SidePanelWidth,
                contentHeight);
            _canvasRect = canvasRect;

            HandleCanvasInput(canvasRect);
            DrawCanvas(canvasRect);
            DrawSidePanel(sideRect);
        }

        private void DrawToolbar()
        {
            EditorGUILayout.BeginVertical(EditorStyles.toolbar);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("资产", EditorStyles.miniLabel, GUILayout.Width(32f));
            MapAsset next = (MapAsset)EditorGUILayout.ObjectField(
                _asset,
                typeof(MapAsset),
                false,
                GUILayout.Width(230f),
                GUILayout.Height(18f));
            if (next != _asset)
            {
                RequestOpenAsset(next);
            }
            if (GUILayout.Button("新建", EditorStyles.toolbarButton))
            {
                NewMap();
            }
            using (new EditorGUI.DisabledScope(_map == null))
            {
                if (GUILayout.Button("保存", EditorStyles.toolbarButton))
                {
                    SaveCurrent();
                }
                if (GUILayout.Button("另存为", EditorStyles.toolbarButton))
                {
                    SaveAs();
                }
                if (GUILayout.Button("导出 JSON", EditorStyles.toolbarButton))
                {
                    ExportJson();
                }
            }
            if (GUILayout.Button("导入 JSON", EditorStyles.toolbarButton))
            {
                ImportJson();
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label(
                _dirty ? "● 未保存" : (_asset != null ? "已保存" : "未保存资产"),
                EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(_map == null || _undoStack.Count == 0))
            {
                if (GUILayout.Button("撤销", EditorStyles.toolbarButton))
                {
                    Undo();
                }
            }
            using (new EditorGUI.DisabledScope(_map == null || _redoStack.Count == 0))
            {
                if (GUILayout.Button("重做", EditorStyles.toolbarButton))
                {
                    Redo();
                }
            }
            GUILayout.Space(8f);
            GUILayout.Label("平面", EditorStyles.miniLabel, GUILayout.Width(30f));
            int newPlane = EditorGUILayout.IntField(_plane, GUILayout.Width(46f));
            if (newPlane != _plane)
            {
                _plane = newPlane;
                _pendingFrame = true;
                EndLeftStroke();
                Repaint();
            }
            if (GUILayout.Button("适应视图", EditorStyles.toolbarButton))
            {
                _pendingFrame = true;
                Repaint();
            }
            GUILayout.Space(8f);
            using (new EditorGUI.DisabledScope(_map == null))
            {
                int toolIndex = GUILayout.Toolbar(
                    (int)_activeTool,
                    ToolLabels,
                    EditorStyles.toolbarButton,
                    GUILayout.ExpandWidth(true));
                if (toolIndex != (int)_activeTool)
                {
                    _activeTool = (MapTool)toolIndex;
                    EndLeftStroke();
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void RequestOpenAsset(MapAsset next)
        {
            if (next == _asset)
            {
                return;
            }
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            if (next == null)
            {
                SetWorkingMap(null, null, false);
                ClearMessage();
                Repaint();
            }
            else
            {
                TryLoadAsset(next);
            }
        }

        private bool TryLoadAsset(MapAsset asset)
        {
            if (asset == null)
            {
                return false;
            }
            HexMap map;
            try
            {
                map = asset.ToHexMap();
            }
            catch (Exception exception)
            {
                SetMessage("加载地图资产失败：" + exception.Message, true);
                return false;
            }
            SetWorkingMap(map, asset, false);
            SetMessage("已打开地图 " + map.Id, false);
            return true;
        }

        private void SetWorkingMap(HexMap map, MapAsset asset, bool dirty)
        {
            _asset = asset;
            _map = map;
            _dirty = dirty;
            _undoStack.Clear();
            _redoStack.Clear();
            _selectedCellId = 0;
            _selectedSlotName = string.Empty;
            _slotEditName = string.Empty;
            _slotEditKind = string.Empty;
            _slotEditCellIds = string.Empty;
            _validationReport = null;
            _mouseInCanvas = false;
            _isPanning = false;
            EndLeftStroke();
            if (map != null)
            {
                IReadOnlyList<int> planes = map.GetPlanes();
                _plane = planes.Count > 0 ? planes[0] : 0;
            }
            else
            {
                _plane = 0;
            }
            _pendingFrame = true;
            if (asset != null)
            {
                StoreLastAsset(asset);
            }
            Repaint();
        }

        private void StoreLastAsset(MapAsset asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (!string.IsNullOrEmpty(guid))
            {
                EditorPrefs.SetString(LastAssetGuidPref, guid);
            }
        }

        private void NewMap()
        {
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            string path = EditorUtility.SaveFilePanelInProject(
                "新建六边形地图",
                "NewHexMap",
                "asset",
                "选择地图资产保存位置",
                "Assets");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            string fileName = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = "new_map";
            }
            HexMap map = new HexMap(fileName, fileName, 1);
            MapAsset asset = WriteMapAsset(map, path);
            if (asset == null)
            {
                return;
            }
            SetWorkingMap(map, asset, false);
            SetMessage("已创建地图资产：" + path, false);
        }

        private bool SaveCurrent()
        {
            if (_map == null)
            {
                return false;
            }
            if (_asset == null)
            {
                return SaveAs();
            }
            try
            {
                _asset.SetFromHexMap(_map);
                EditorUtility.SetDirty(_asset);
                AssetDatabase.SaveAssets();
                _dirty = false;
                SetMessage("已保存：" + AssetDatabase.GetAssetPath(_asset), false);
                Repaint();
                return true;
            }
            catch (Exception exception)
            {
                SetMessage("保存失败：" + exception.Message, true);
                return false;
            }
        }

        private bool SaveAs()
        {
            if (_map == null)
            {
                return false;
            }
            string path = EditorUtility.SaveFilePanelInProject(
                "另存为地图资产",
                SafeFileName(_map.Id, "HexMap"),
                "asset",
                "选择地图资产保存位置",
                "Assets");
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            MapAsset asset = WriteMapAsset(_map, path);
            if (asset == null)
            {
                return false;
            }
            _asset = asset;
            _dirty = false;
            StoreLastAsset(asset);
            SetMessage("已另存为：" + path, false);
            Repaint();
            return true;
        }

        private MapAsset WriteMapAsset(HexMap map, string path)
        {
            UnityEngine.Object existingObject = AssetDatabase.LoadMainAssetAtPath(path);
            MapAsset existingAsset = existingObject as MapAsset;
            if (existingObject != null && existingAsset == null)
            {
                SetMessage("目标路径已存在非地图资产：" + path, true);
                return null;
            }
            if (existingAsset != null)
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "覆盖地图资产",
                    "以下资产已存在：\n" + path + "\n\n是否覆盖？",
                    "覆盖",
                    "取消");
                if (!overwrite)
                {
                    return null;
                }
            }

            try
            {
                MapAsset asset = existingAsset;
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<MapAsset>();
                    asset.SetFromHexMap(map);
                    AssetDatabase.CreateAsset(asset, path);
                }
                else
                {
                    asset.SetFromHexMap(map);
                    EditorUtility.SetDirty(asset);
                }
                AssetDatabase.SaveAssets();
                return asset;
            }
            catch (Exception exception)
            {
                SetMessage("保存失败：" + exception.Message, true);
                return null;
            }
        }

        private bool ConfirmDiscardChanges()
        {
            if (_map == null || !_dirty)
            {
                return true;
            }
            int choice = EditorUtility.DisplayDialogComplex(
                "未保存的修改",
                "当前地图有尚未保存到资产的修改。",
                "保存",
                "丢弃",
                "取消");
            if (choice == 0)
            {
                return SaveCurrent();
            }
            return choice == 1;
        }

        private void ExportJson()
        {
            if (_map == null)
            {
                return;
            }
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string path = EditorUtility.SaveFilePanel(
                "导出地图 JSON",
                projectRoot,
                SafeFileName(_map.Id, "map") + ".json",
                "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            try
            {
                string json = MapJson.Serialize(_map, true);
                File.WriteAllText(path, json, new UTF8Encoding(false));
                SetMessage("已导出 JSON：" + path, false);
            }
            catch (Exception exception)
            {
                SetMessage("导出 JSON 失败：" + exception.Message, true);
            }
        }

        private void ImportJson()
        {
            string path = EditorUtility.OpenFilePanel("导入地图 JSON", string.Empty, "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            HexMap imported;
            string error;
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (!MapJson.TryDeserialize(json, out imported, out error))
                {
                    SetMessage("导入失败：" + error, true);
                    return;
                }
            }
            catch (Exception exception)
            {
                SetMessage("读取 JSON 失败：" + exception.Message, true);
                return;
            }
            if (!ConfirmDiscardChanges())
            {
                return;
            }

            SetWorkingMap(imported, null, true);
            SetMessage("已导入 JSON；当前为内存中的地图，尚未保存为 Unity 资产。", false);
        }

        private void Undo()
        {
            if (_map == null || _undoStack.Count == 0)
            {
                return;
            }
            MapDocumentDto current;
            try
            {
                current = MapDocumentMapper.FromMap(_map);
            }
            catch (Exception exception)
            {
                SetMessage("撤销失败：" + exception.Message, true);
                return;
            }
            MapDocumentDto previous = _undoStack[_undoStack.Count - 1];
            _undoStack.RemoveAt(_undoStack.Count - 1);
            HexMap restored;
            try
            {
                restored = MapDocumentMapper.ToMap(previous);
            }
            catch (Exception exception)
            {
                _undoStack.Add(previous);
                SetMessage("撤销失败：" + exception.Message, true);
                return;
            }
            _redoStack.Add(current);
            if (_redoStack.Count > MaxUndo)
            {
                _redoStack.RemoveAt(0);
            }
            _map = restored;
            EnsureSelection();
            EnsureSlotSelection();
            MarkDirty();
            ClearMessage();
            Repaint();
        }

        private void Redo()
        {
            if (_map == null || _redoStack.Count == 0)
            {
                return;
            }
            MapDocumentDto current;
            try
            {
                current = MapDocumentMapper.FromMap(_map);
            }
            catch (Exception exception)
            {
                SetMessage("重做失败：" + exception.Message, true);
                return;
            }
            MapDocumentDto next = _redoStack[_redoStack.Count - 1];
            _redoStack.RemoveAt(_redoStack.Count - 1);
            HexMap restored;
            try
            {
                restored = MapDocumentMapper.ToMap(next);
            }
            catch (Exception exception)
            {
                _redoStack.Add(next);
                SetMessage("重做失败：" + exception.Message, true);
                return;
            }
            _undoStack.Add(current);
            if (_undoStack.Count > MaxUndo)
            {
                _undoStack.RemoveAt(0);
            }
            _map = restored;
            EnsureSelection();
            EnsureSlotSelection();
            MarkDirty();
            ClearMessage();
            Repaint();
        }

        private void EnsureSelection()
        {
            if (_selectedCellId == 0 || _map == null)
            {
                return;
            }
            HexCell ignored;
            if (!_map.TryGetCell(_selectedCellId, out ignored))
            {
                _selectedCellId = 0;
            }
        }

        private void EnsureSlotSelection()
        {
            if (_map == null || string.IsNullOrEmpty(_selectedSlotName))
            {
                return;
            }
            MapSlot slot;
            if (!_map.TryGetSlot(_selectedSlotName, out slot))
            {
                ClearSlotSelection();
                return;
            }
            SyncSlotEditFields(slot);
        }

        private bool TryMutate(Action mutation, string successMessage = null)
        {
            if (_map == null || mutation == null)
            {
                return false;
            }
            MapDocumentDto before;
            try
            {
                before = MapDocumentMapper.FromMap(_map);
                mutation();
            }
            catch (Exception exception)
            {
                SetMessage(exception.Message, true);
                return false;
            }
            AddUndoSnapshot(before);
            MarkDirty();
            if (!string.IsNullOrEmpty(successMessage))
            {
                SetMessage(successMessage, false);
            }
            else
            {
                ClearMessage();
            }
            Repaint();
            return true;
        }

        private bool TryStrokeMutate(Action mutation)
        {
            if (_map == null || mutation == null)
            {
                return false;
            }
            MapDocumentDto before = null;
            if (!_strokeUndoPushed)
            {
                try
                {
                    before = MapDocumentMapper.FromMap(_map);
                }
                catch (Exception exception)
                {
                    SetMessage(exception.Message, true);
                    return false;
                }
            }
            try
            {
                mutation();
            }
            catch (Exception exception)
            {
                SetMessage(exception.Message, true);
                return false;
            }
            if (!_strokeUndoPushed)
            {
                AddUndoSnapshot(before);
                _strokeUndoPushed = true;
            }
            MarkDirty();
            ClearMessage();
            Repaint();
            return true;
        }

        private void AddUndoSnapshot(MapDocumentDto snapshot)
        {
            if (snapshot == null)
            {
                return;
            }
            _undoStack.Add(snapshot);
            if (_undoStack.Count > MaxUndo)
            {
                _undoStack.RemoveAt(0);
            }
            _redoStack.Clear();
        }

        private void MarkDirty()
        {
            _dirty = true;
            _validationReport = null;
        }

        private void EndLeftStroke()
        {
            _leftDragging = false;
            _strokeUndoPushed = false;
            _strokeVisited.Clear();
        }

        private void SetMessage(string message, bool isError)
        {
            _message = message ?? string.Empty;
            _messageIsError = isError;
            _hasMessage = !string.IsNullOrEmpty(_message);
            Repaint();
        }

        private void ClearMessage()
        {
            _message = string.Empty;
            _messageIsError = false;
            _hasMessage = false;
        }

        private static string SafeFileName(string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return fallback;
            }
            char[] invalid = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                builder.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
            }
            string result = builder.ToString().Trim();
            return string.IsNullOrEmpty(result) ? fallback : result;
        }
    }
}
