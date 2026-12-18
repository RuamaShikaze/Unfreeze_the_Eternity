using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;
using Unfreeze.Eternity.Map.Serialization;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.Map.Editor
{
    /// <summary>
    /// Editor for reusable region templates: enemy attack patterns, action ranges, movement or
    /// teleport range shapes, zones, and any custom shape sharing the same region document.
    /// </summary>
    public sealed partial class RegionEditorWindow : EditorWindow
    {
        private const string LastAssetGuidPref = "Unfreeze.Eternity.MapEditor.LastRegionAssetGuid";
        private const float SidePanelWidth = 450f;
        private const int MaxUndo = 50;

        private const int TabRegion = 0;
        private const int TabShapes = 1;
        private const int TabCell = 2;
        private const int TabPreview = 3;

        private static readonly string[] ToolLabels = { "选择", "绘格", "擦除" };
        private static readonly string[] TabLabels = { "区域", "形状", "单元", "预览" };

        private enum RegionTool
        {
            Select = 0,
            Paint = 1,
            Erase = 2
        }

        private RegionAsset _asset;
        private RegionDefinition _region;
        private bool _dirty;
        private bool _pendingFrame;
        private string _message = string.Empty;
        private bool _hasMessage;
        private bool _messageIsError;

        private RegionTool _activeTool = RegionTool.Select;
        private int _sideTab = TabRegion;
        private bool _hasSelectedCell;
        private HexCoord _selectedCoord;
        private Rect _canvasRect;
        private float _cellSize = 32f;
        private Vector2 _pan;
        private Vector2 _sideScroll;

        private readonly List<RegionDocumentDto> _undoStack = new List<RegionDocumentDto>();
        private readonly List<RegionDocumentDto> _redoStack = new List<RegionDocumentDto>();

        private bool _mouseInCanvas;
        private HexCoord _mouseCoord;

        private bool _isPanning;
        private Vector2 _panStart;
        private Vector2 _panStartMouse;
        private bool _leftDragging;
        private bool _strokeUndoPushed;
        private readonly HashSet<HexCoord> _strokeVisited = new HashSet<HexCoord>();

        private int _diskCenterQ;
        private int _diskCenterR;
        private int _diskRadius = 2;
        private int _ringCenterQ;
        private int _ringCenterR;
        private int _ringRadius = 1;
        private int _lineFromQ;
        private int _lineFromR;
        private int _lineToQ = 2;
        private int _lineToR;
        private string _batchValuesText = "1";

        private MapAsset _previewMapAsset;
        private int _previewAnchorCellId = 1;
        private bool _previewUseFilterOrigin;
        private int _previewFilterOriginCellId = 1;
        private RegionPlacementResult _previewResult;

        private GUIStyle _cellValueStyle;
        private GUIStyle _canvasHintStyle;

        private void OnEnable()
        {
            titleContent = new GUIContent("Region Editor");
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
            RegionAsset asset = AssetDatabase.LoadAssetAtPath<RegionAsset>(path);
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
            RegionEditorWindow window = GetWindow<RegionEditorWindow>();
            window.titleContent = new GUIContent("Region Editor");
            window.Show();
        }

        public static void OpenAsset(RegionAsset asset)
        {
            if (asset == null)
            {
                return;
            }
            RegionEditorWindow window = GetWindow<RegionEditorWindow>();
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
            RegionAsset next = (RegionAsset)EditorGUILayout.ObjectField(
                _asset,
                typeof(RegionAsset),
                false,
                GUILayout.Width(230f),
                GUILayout.Height(18f));
            if (next != _asset)
            {
                RequestOpenAsset(next);
            }
            if (GUILayout.Button("新建", EditorStyles.toolbarButton))
            {
                NewRegion();
            }
            using (new EditorGUI.DisabledScope(_region == null))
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
            using (new EditorGUI.DisabledScope(_region == null || _undoStack.Count == 0))
            {
                if (GUILayout.Button("撤销", EditorStyles.toolbarButton))
                {
                    Undo();
                }
            }
            using (new EditorGUI.DisabledScope(_region == null || _redoStack.Count == 0))
            {
                if (GUILayout.Button("重做", EditorStyles.toolbarButton))
                {
                    Redo();
                }
            }
            if (GUILayout.Button("适应视图", EditorStyles.toolbarButton))
            {
                _pendingFrame = true;
                Repaint();
            }
            GUILayout.Space(8f);
            using (new EditorGUI.DisabledScope(_region == null))
            {
                int toolIndex = GUILayout.Toolbar(
                    (int)_activeTool,
                    ToolLabels,
                    EditorStyles.toolbarButton,
                    GUILayout.Width(190f));
                if (toolIndex != (int)_activeTool)
                {
                    _activeTool = (RegionTool)toolIndex;
                    EndLeftStroke();
                }
            }
            GUILayout.FlexibleSpace();
            if (_region != null)
            {
                GUILayout.Label("单元 " + _region.CellCount, EditorStyles.miniLabel);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void RequestOpenAsset(RegionAsset next)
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
                SetWorkingRegion(null, null, false);
                ClearMessage();
                Repaint();
            }
            else
            {
                TryLoadAsset(next);
            }
        }

        private bool TryLoadAsset(RegionAsset asset)
        {
            if (asset == null)
            {
                return false;
            }
            RegionDefinition region;
            try
            {
                region = asset.ToRegion();
            }
            catch (Exception exception)
            {
                SetMessage("加载区域资产失败：" + exception.Message, true);
                return false;
            }
            SetWorkingRegion(region, asset, false);
            SetMessage("已打开区域 " + region.Id, false);
            return true;
        }

        private void SetWorkingRegion(RegionDefinition region, RegionAsset asset, bool dirty)
        {
            _asset = asset;
            _region = region;
            _dirty = dirty;
            _undoStack.Clear();
            _redoStack.Clear();
            _hasSelectedCell = false;
            _mouseInCanvas = false;
            _previewResult = null;
            _isPanning = false;
            EndLeftStroke();
            _pendingFrame = true;
            if (asset != null)
            {
                StoreLastAsset(asset);
            }
            Repaint();
        }

        private void StoreLastAsset(RegionAsset asset)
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

        private void NewRegion()
        {
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            string path = EditorUtility.SaveFilePanelInProject(
                "新建区域模板",
                "NewRegion",
                "asset",
                "选择区域资产保存位置",
                "Assets");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            string fileName = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = "new_region";
            }
            var region = new RegionDefinition(fileName, fileName);
            string error;
            RegionAsset asset = WriteRegionAsset(region, path, out error);
            if (asset == null)
            {
                if (!string.IsNullOrEmpty(error))
                {
                    SetMessage(error, true);
                }
                return;
            }
            SetWorkingRegion(region, asset, false);
            SetMessage("已创建区域资产：" + path, false);
        }

        private bool SaveCurrent()
        {
            if (_region == null)
            {
                return false;
            }
            if (_asset == null)
            {
                return SaveAs();
            }
            try
            {
                _asset.SetFromRegion(_region);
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
            if (_region == null)
            {
                return false;
            }
            string path = EditorUtility.SaveFilePanelInProject(
                "另存为区域资产",
                SafeFileName(_region.Id, "Region"),
                "asset",
                "选择区域资产保存位置",
                "Assets");
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            string error;
            RegionAsset asset = WriteRegionAsset(_region, path, out error);
            if (asset == null)
            {
                if (!string.IsNullOrEmpty(error))
                {
                    SetMessage(error, true);
                }
                return false;
            }
            _asset = asset;
            _dirty = false;
            StoreLastAsset(asset);
            SetMessage("已另存为：" + path, false);
            Repaint();
            return true;
        }

        private RegionAsset WriteRegionAsset(RegionDefinition region, string path, out string error)
        {
            error = null;
            UnityEngine.Object existingObject = AssetDatabase.LoadMainAssetAtPath(path);
            RegionAsset existingAsset = existingObject as RegionAsset;
            if (existingObject != null && existingAsset == null)
            {
                error = "目标路径已存在非区域资产：" + path;
                return null;
            }
            if (existingAsset != null)
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "覆盖区域资产",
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
                RegionAsset asset = existingAsset;
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<RegionAsset>();
                    asset.SetFromRegion(region);
                    AssetDatabase.CreateAsset(asset, path);
                }
                else
                {
                    asset.SetFromRegion(region);
                    EditorUtility.SetDirty(asset);
                }
                AssetDatabase.SaveAssets();
                return asset;
            }
            catch (Exception exception)
            {
                error = "保存区域资产失败：" + exception.Message;
                return null;
            }
        }

        private bool ConfirmDiscardChanges()
        {
            if (_region == null || !_dirty)
            {
                return true;
            }
            int choice = EditorUtility.DisplayDialogComplex(
                "未保存的修改",
                "当前区域有尚未保存到资产的修改。",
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
            if (_region == null)
            {
                return;
            }
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string path = EditorUtility.SaveFilePanel(
                "导出区域 JSON",
                projectRoot,
                SafeFileName(_region.Id, "region") + ".json",
                "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            try
            {
                string json = RegionJson.Serialize(_region, true);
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
            string path = EditorUtility.OpenFilePanel("导入区域 JSON", string.Empty, "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            RegionDefinition imported;
            string error;
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (!RegionJson.TryDeserialize(json, out imported, out error))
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

            SetWorkingRegion(imported, null, true);
            SetMessage("已导入 JSON；当前为内存中的区域，尚未保存为 Unity 资产。", false);
        }

        private void Undo()
        {
            if (_region == null || _undoStack.Count == 0)
            {
                return;
            }
            RegionDocumentDto current;
            try
            {
                current = RegionDocumentMapper.FromRegion(_region);
            }
            catch (Exception exception)
            {
                SetMessage("撤销失败：" + exception.Message, true);
                return;
            }
            RegionDocumentDto previous = _undoStack[_undoStack.Count - 1];
            _undoStack.RemoveAt(_undoStack.Count - 1);
            RegionDefinition restored;
            try
            {
                restored = RegionDocumentMapper.ToRegion(previous);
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
            _region = restored;
            EnsureSelection();
            MarkDirty();
            ClearMessage();
            Repaint();
        }

        private void Redo()
        {
            if (_region == null || _redoStack.Count == 0)
            {
                return;
            }
            RegionDocumentDto current;
            try
            {
                current = RegionDocumentMapper.FromRegion(_region);
            }
            catch (Exception exception)
            {
                SetMessage("重做失败：" + exception.Message, true);
                return;
            }
            RegionDocumentDto next = _redoStack[_redoStack.Count - 1];
            _redoStack.RemoveAt(_redoStack.Count - 1);
            RegionDefinition restored;
            try
            {
                restored = RegionDocumentMapper.ToRegion(next);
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
            _region = restored;
            EnsureSelection();
            MarkDirty();
            ClearMessage();
            Repaint();
        }

        private void EnsureSelection()
        {
            if (!_hasSelectedCell || _region == null)
            {
                return;
            }
            if (!_region.HasCell(_selectedCoord))
            {
                _hasSelectedCell = false;
            }
        }

        private bool TryMutate(Action mutation, string successMessage = null)
        {
            if (_region == null || mutation == null)
            {
                return false;
            }
            RegionDocumentDto before;
            try
            {
                before = RegionDocumentMapper.FromRegion(_region);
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
            if (_region == null || mutation == null)
            {
                return false;
            }
            RegionDocumentDto before = null;
            if (!_strokeUndoPushed)
            {
                try
                {
                    before = RegionDocumentMapper.FromRegion(_region);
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

        private void AddUndoSnapshot(RegionDocumentDto snapshot)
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
            _previewResult = null;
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
