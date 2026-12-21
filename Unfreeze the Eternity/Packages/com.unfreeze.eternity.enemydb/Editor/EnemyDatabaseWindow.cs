using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.EnemyDatabase;

namespace Unfreeze.Eternity.EnemyDatabase.Editor
{
    /// <summary>
    /// IMGUI editor window for explicit CRUD on every table and every field of the SQLite
    /// enemy database. Tables are edited by primary key; views and key-less tables are read-only.
    /// </summary>
    public sealed partial class EnemyDatabaseWindow : EditorWindow
    {
        private const string LastPathPref = "Unfreeze.Eternity.EnemyDatabase.LastPath";
        private const string ReadOnlyPref = "Unfreeze.Eternity.EnemyDatabase.LastReadOnly";
        private const string LastObjectPref = "Unfreeze.Eternity.EnemyDatabase.LastObject";
        private const int PageSize = 100;
        private const float ObjectPanelWidth = 230f;
        private const float RowListWidth = 340f;

        private SqliteDatabase _db;
        private string _dbPath = string.Empty;
        private bool _openReadOnly;
        private string _connectedPath = string.Empty;
        private bool _connectedReadOnly;

        private readonly List<SqliteObjectInfo> _objects = new List<SqliteObjectInfo>();
        private int _selectedObjectIndex = -1;
        private SqliteObjectInfo _selectedObject;
        private string _selectedObjectName = string.Empty;

        private readonly List<SqliteColumnInfo> _columns = new List<SqliteColumnInfo>();
        private readonly List<SqliteColumnInfo> _primaryKeyColumns = new List<SqliteColumnInfo>();
        private readonly Dictionary<string, int> _columnIndexByName =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private bool _isEditableTable;
        private string _readOnlyReason = string.Empty;

        private string _searchText = string.Empty;
        private string _appliedSearch = string.Empty;
        private int _pageIndex;
        private int _totalRows;
        private SqliteQueryResult _rows = new SqliteQueryResult();

        private int _selectedRowIndex = -1;
        private bool _isNewRecord;
        private object[] _originalRow;
        private readonly List<FieldBuffer> _fieldBuffers = new List<FieldBuffer>();
        private bool _dirty;
        private readonly List<ColumnFilter> _columnFilters = new List<ColumnFilter>();
        private int _recordDetailTab;

        private Vector2 _objectScroll;
        private Vector2 _rowScroll;
        private Vector2 _editorScroll;
        private Vector2 _relatedScroll;
        private string _message = string.Empty;
        private MessageType _messageType = MessageType.Info;
        private bool _hasMessage;

        public static void OpenWindow()
        {
            EnemyDatabaseWindow window = GetWindow<EnemyDatabaseWindow>();
            window.titleContent = new GUIContent("Enemy Database");
            window.minSize = new Vector2(1260f, 720f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Enemy Database");
            minSize = new Vector2(1260f, 720f);

            string lastPath = EditorPrefs.GetString(LastPathPref, string.Empty);
            if (string.IsNullOrEmpty(lastPath) || !File.Exists(lastPath))
            {
                string defaultPath = GetDefaultDatabasePath();
                if (File.Exists(defaultPath))
                {
                    lastPath = defaultPath;
                }
                else if (string.IsNullOrEmpty(lastPath))
                {
                    lastPath = defaultPath;
                }
            }
            _dbPath = lastPath;
            _openReadOnly = EditorPrefs.GetBool(ReadOnlyPref, false);

            if (File.Exists(_dbPath))
            {
                OpenDatabase(EditorPrefs.GetString(LastObjectPref, "enemies"), false);
            }
        }

        private void OnDisable()
        {
            DisposeDatabase();
        }

        private void OnGUI()
        {
            DrawTopToolbar();

            if (_db != null)
            {
                DrawConnectionRow();
            }

            if (_hasMessage)
            {
                EditorGUILayout.HelpBox(_message, _messageType);
            }

            if (_db == null)
            {
                DrawNotConnected();
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            DrawObjectList();

            EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawMainArea();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        // ---------------------------------------------------------------------
        // Top toolbar and connection
        // ---------------------------------------------------------------------

        private void DrawTopToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            EditorGUILayout.LabelField("数据库", EditorStyles.miniLabel, GUILayout.Width(44));

            _dbPath = EditorGUILayout.TextField(_dbPath, EditorStyles.toolbarTextField,
                GUILayout.ExpandWidth(true));

            if (GUILayout.Button("浏览…", EditorStyles.toolbarButton, GUILayout.Width(56)))
            {
                BrowseDatabase();
            }

            bool readOnly = GUILayout.Toggle(_openReadOnly, "只读", EditorStyles.toolbarButton,
                GUILayout.Width(44));
            if (readOnly != _openReadOnly)
            {
                _openReadOnly = readOnly;
            }

            if (GUILayout.Button(_db == null ? "打开" : "重新打开", EditorStyles.toolbarButton,
                    GUILayout.Width(76)))
            {
                OpenDatabase(EditorPrefs.GetString(LastObjectPref, _selectedObjectName), true);
            }

            if (_db != null && GUILayout.Button("关闭", EditorStyles.toolbarButton, GUILayout.Width(44)))
            {
                CloseDatabase();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawConnectionRow()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                "已连接：" + _connectedPath,
                EditorStyles.miniLabel,
                GUILayout.ExpandWidth(true));
            EditorGUILayout.LabelField(
                "SQLite " + SqliteDatabase.LibraryVersion + (_connectedReadOnly ? "（只读）" : string.Empty),
                EditorStyles.miniLabel,
                GUILayout.Width(160));
            if (GUILayout.Button("刷新结构", GUILayout.Width(76)))
            {
                RefreshObjects();
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawNotConnected()
        {
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "尚未连接数据库。\n\n默认路径：" + GetDefaultDatabasePath() +
                "\n在上方输入路径或点击『浏览…』选择 SQLite 文件，然后点击『打开』。\n" +
                "当前窗口是编辑器工具：表按主键支持新增 / 读取 / 修改 / 删除，视图为只读。",
                MessageType.Info);
        }

        private void BrowseDatabase()
        {
            string directory = System.IO.Path.GetDirectoryName(_dbPath);
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                directory = System.IO.Path.GetDirectoryName(GetDefaultDatabasePath());
            }
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                directory = Application.dataPath;
            }

            string selected = EditorUtility.OpenFilePanel("选择 SQLite 数据库", directory, "db");
            if (string.IsNullOrEmpty(selected))
            {
                return;
            }
            _dbPath = selected;
            OpenDatabase(EditorPrefs.GetString(LastObjectPref, _selectedObjectName), true);
        }

        private void OpenDatabase(string preferredObject, bool promptIfDirty)
        {
            if (promptIfDirty && !ConfirmDiscardChanges())
            {
                return;
            }

            if (!File.Exists(_dbPath))
            {
                SetMessage("数据库文件不存在：" + _dbPath, MessageType.Error);
                return;
            }

            SqliteDatabase database;
            try
            {
                database = SqliteDatabase.Open(_dbPath, _openReadOnly);
            }
            catch (Exception exception)
            {
                SetMessage("无法打开数据库：" + exception.Message, MessageType.Error);
                return;
            }

            DisposeDatabase();
            _db = database;
            _connectedPath = database.Path;
            _connectedReadOnly = database.IsReadOnly;
            EditorPrefs.SetString(LastPathPref, database.Path);
            EditorPrefs.SetBool(ReadOnlyPref, _openReadOnly);

            if (LoadObjects(preferredObject))
            {
                SetMessage(
                    "已打开 " + database.Path + "（SQLite " + SqliteDatabase.LibraryVersion +
                    (_connectedReadOnly ? "，只读" : string.Empty) + "）",
                    MessageType.Info);
            }
            Repaint();
        }

        private void CloseDatabase()
        {
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            DisposeDatabase();
            SetMessage("数据库已关闭。", MessageType.Info);
            Repaint();
        }

        private void DisposeDatabase()
        {
            if (_db != null)
            {
                _db.Dispose();
                _db = null;
            }
            _connectedPath = string.Empty;
            _connectedReadOnly = false;
            _objects.Clear();
            _selectedObjectIndex = -1;
            _selectedObject = null;
            ResetObjectState();
        }

        private void ResetObjectState()
        {
            _columns.Clear();
            _primaryKeyColumns.Clear();
            _columnIndexByName.Clear();
            _isEditableTable = false;
            _readOnlyReason = string.Empty;
            _searchText = string.Empty;
            _appliedSearch = string.Empty;
            _columnFilters.Clear();
            _recordDetailTab = 0;
            InvalidateChoiceCaches();
            InvalidateRelatedCache();
            _pageIndex = 0;
            _totalRows = 0;
            _rows = new SqliteQueryResult();
            ClearEditorState();
        }

        private void RefreshObjects()
        {
            if (_db == null)
            {
                return;
            }
            if (!ConfirmDiscardChanges())
            {
                return;
            }

            string preferred = _selectedObjectName;
            if (LoadObjects(preferred))
            {
                SetMessage("表结构已刷新。", MessageType.Info);
            }
            Repaint();
        }

        private bool LoadObjects(string preferredObject)
        {
            _objects.Clear();
            _selectedObjectIndex = -1;
            _selectedObject = null;

            try
            {
                IReadOnlyList<SqliteObjectInfo> objects = _db.GetObjects();
                _objects.AddRange(objects);
            }
            catch (Exception exception)
            {
                SetMessage("读取表列表失败：" + exception.Message, MessageType.Error);
                ResetObjectState();
                return false;
            }

            if (_objects.Count == 0)
            {
                ResetObjectState();
                SetMessage("数据库中没有表或视图。", MessageType.Info);
                return false;
            }

            int index = FindObjectIndex(preferredObject);
            if (index < 0)
            {
                index = FindObjectIndex("enemies");
            }
            if (index < 0)
            {
                index = 0;
            }
            _selectedObjectIndex = index;
            return LoadSelectedObject();
        }

        private int FindObjectIndex(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return -1;
            }
            for (int i = 0; i < _objects.Count; i++)
            {
                if (string.Equals(_objects[i].Name, name, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }

        private bool LoadSelectedObject()
        {
            ResetObjectState();
            if (_selectedObjectIndex < 0 || _selectedObjectIndex >= _objects.Count)
            {
                return false;
            }

            _selectedObject = _objects[_selectedObjectIndex];
            _selectedObjectName = _selectedObject.Name;
            EditorPrefs.SetString(LastObjectPref, _selectedObjectName);

            try
            {
                IReadOnlyList<SqliteColumnInfo> columns = _db.GetColumns(_selectedObject.Name);
                _columns.AddRange(columns);
            }
            catch (Exception exception)
            {
                SetMessage("读取字段失败：" + exception.Message, MessageType.Error);
                return false;
            }

            for (int i = 0; i < _columns.Count; i++)
            {
                _columnIndexByName[_columns[i].Name] = i;
            }

            var primaryKeys = new List<SqliteColumnInfo>();
            for (int i = 0; i < _columns.Count; i++)
            {
                if (_columns[i].IsPrimaryKey)
                {
                    primaryKeys.Add(_columns[i]);
                }
            }
            primaryKeys.Sort(delegate(SqliteColumnInfo left, SqliteColumnInfo right)
            {
                return left.PrimaryKeyIndex.CompareTo(right.PrimaryKeyIndex);
            });
            _primaryKeyColumns.AddRange(primaryKeys);

            if (_selectedObject.IsView)
            {
                _readOnlyReason = "视图（只读）";
            }
            else if (_db.IsReadOnly)
            {
                _readOnlyReason = "数据库只读";
            }
            else if (_primaryKeyColumns.Count == 0)
            {
                _readOnlyReason = "表没有主键（只读）";
            }
            else
            {
                _readOnlyReason = string.Empty;
            }
            _isEditableTable = _selectedObject.IsTable && !_db.IsReadOnly && _primaryKeyColumns.Count > 0;

            return LoadPage(0, 0);
        }

        // ---------------------------------------------------------------------
        // Main area
        // ---------------------------------------------------------------------

        private void DrawMainArea()
        {
            if (_selectedObject == null)
            {
                EditorGUILayout.HelpBox("请在左侧选择一张表或视图。", MessageType.Info);
                return;
            }

            DrawObjectHeader();
            DrawSearchBar();

            EditorGUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            DrawRowList();
            DrawRecordEditor();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawObjectHeader()
        {
            EditorGUILayout.BeginHorizontal();
            string title = _selectedObject.Name + "  [" + (_selectedObject.IsView ? "视图" : "表") + "]";
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel, GUILayout.ExpandWidth(true));
            if (!string.IsNullOrEmpty(_readOnlyReason))
            {
                EditorGUILayout.LabelField(_readOnlyReason, EditorStyles.miniLabel, GUILayout.Width(160));
            }
            string countText = HasActiveFilter
                ? "筛选后 " + _totalRows + " 条"
                : "共 " + _totalRows + " 条";
            EditorGUILayout.LabelField(countText + " · 字段 " + _columns.Count, EditorStyles.miniLabel,
                GUILayout.Width(170));
            EditorGUILayout.EndHorizontal();
        }

        private void DrawSearchBar()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                new GUIContent("搜索", "在所有字段中查找子串；英文不区分大小写。"),
                GUILayout.Width(40));
            _searchText = EditorGUILayout.TextField(_searchText, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("搜索", GUILayout.Width(56)))
            {
                ApplySearch();
            }
            if (GUILayout.Button("清空搜索", GUILayout.Width(72)))
            {
                ClearSearch();
            }
            if (GUILayout.Button("刷新", GUILayout.Width(56)))
            {
                RefreshRows();
            }
            EditorGUILayout.EndHorizontal();
            DrawColumnFilterSummary();
        }

        private void ApplySearch()
        {
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            _appliedSearch = _searchText == null ? string.Empty : _searchText.Trim();
            LoadPage(0, 0);
        }

        private void ClearSearch()
        {
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            _searchText = string.Empty;
            _appliedSearch = string.Empty;
            LoadPage(0, 0);
        }

        private void RefreshRows()
        {
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            InvalidateChoiceCaches();
            InvalidateRelatedCache();
            int selection = _selectedRowIndex >= 0 ? _selectedRowIndex : 0;
            LoadPage(_pageIndex, selection);
        }

        private void GoToPage(int page)
        {
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            LoadPage(page, 0);
        }

        // ---------------------------------------------------------------------
        // Object list
        // ---------------------------------------------------------------------

        private void DrawObjectList()
        {
            EditorGUILayout.BeginVertical(
                EditorStyles.helpBox,
                GUILayout.Width(ObjectPanelWidth),
                GUILayout.ExpandHeight(true));
            EditorGUILayout.LabelField("表 / 视图", EditorStyles.boldLabel);

            _objectScroll = EditorGUILayout.BeginScrollView(_objectScroll, GUILayout.ExpandHeight(true));
            string lastType = null;
            for (int i = 0; i < _objects.Count; i++)
            {
                SqliteObjectInfo info = _objects[i];
                if (!string.Equals(info.Type, lastType, StringComparison.OrdinalIgnoreCase))
                {
                    if (lastType != null)
                    {
                        EditorGUILayout.Space(4f);
                    }
                    EditorGUILayout.LabelField(info.IsTable ? "表" : "视图", EditorStyles.miniBoldLabel);
                    lastType = info.Type;
                }

                bool selected = i == _selectedObjectIndex;
                Color oldColor = GUI.backgroundColor;
                if (selected)
                {
                    GUI.backgroundColor = new Color(0.55f, 0.8f, 1f, 1f);
                }
                if (GUILayout.Button(info.Name, GUILayout.ExpandWidth(true), GUILayout.MinHeight(22f)))
                {
                    if (!selected && ConfirmDiscardChanges())
                    {
                        _selectedObjectIndex = i;
                        LoadSelectedObject();
                    }
                }
                GUI.backgroundColor = oldColor;
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.LabelField("单击切换；视图只读", EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
        }

        // ---------------------------------------------------------------------
        // Row list and rows
        // ---------------------------------------------------------------------

        private void DrawRowList()
        {
            EditorGUILayout.BeginVertical(
                EditorStyles.helpBox,
                GUILayout.Width(RowListWidth),
                GUILayout.ExpandHeight(true));
            EditorGUILayout.LabelField(
                "记录" + (HasActiveFilter ? "（已筛选）" : string.Empty),
                EditorStyles.boldLabel);

            _rowScroll = EditorGUILayout.BeginScrollView(_rowScroll, GUILayout.ExpandHeight(true));
            if (_rows.RowCount == 0)
            {
                EditorGUILayout.HelpBox("没有记录。", MessageType.Info);
            }
            else
            {
                for (int i = 0; i < _rows.RowCount; i++)
                {
                    bool selected = !_isNewRecord && _selectedRowIndex == i;
                    Color oldColor = GUI.backgroundColor;
                    if (selected)
                    {
                        GUI.backgroundColor = new Color(0.45f, 0.75f, 1f, 1f);
                    }
                    if (GUILayout.Button(BuildRowLabel(i), GUILayout.ExpandWidth(true), GUILayout.MinHeight(22f)))
                    {
                        if (_selectedRowIndex != i || _isNewRecord)
                        {
                            if (ConfirmDiscardChanges())
                            {
                                SelectRowInternal(i);
                            }
                        }
                    }
                    GUI.backgroundColor = oldColor;
                }
            }
            EditorGUILayout.EndScrollView();

            DrawPager();
            EditorGUILayout.EndVertical();
        }

        private void DrawPager()
        {
            int pageCount = GetPageCount();
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(_pageIndex <= 0);
            if (GUILayout.Button("上一页", GUILayout.Width(64)))
            {
                GoToPage(_pageIndex - 1);
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.LabelField(
                "第 " + (_pageIndex + 1) + " / " + pageCount + " 页",
                EditorStyles.miniLabel,
                GUILayout.Width(92));

            EditorGUI.BeginDisabledGroup(_pageIndex >= pageCount - 1);
            if (GUILayout.Button("下一页", GUILayout.Width(64)))
            {
                GoToPage(_pageIndex + 1);
            }
            EditorGUI.EndDisabledGroup();

            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField("每页 " + PageSize + " 条", EditorStyles.miniLabel,
                GUILayout.Width(80));
            EditorGUILayout.EndHorizontal();
        }

        private int GetPageCount()
        {
            return Math.Max(1, (_totalRows + PageSize - 1) / PageSize);
        }

        private string BuildRowLabel(int rowIndex)
        {
            object[] row = _rows.Rows[rowIndex];
            int count = Math.Min(2, _columns.Count);
            if (count == 0)
            {
                return "（行 " + (rowIndex + 1) + "）";
            }
            var parts = new List<string>();
            for (int i = 0; i < count; i++)
            {
                string value = i < row.Length ? FormatValue(row[i], _columns[i]) : string.Empty;
                if (string.IsNullOrEmpty(value))
                {
                    value = "NULL";
                }
                parts.Add(Shorten(value, 42));
            }
            return string.Join(" · ", parts.ToArray());
        }

        private bool LoadPage(int page, int selectRowIndex)
        {
            ClearInfoMessage();
            if (_selectedObject == null || _columns.Count == 0)
            {
                _rows = new SqliteQueryResult();
                _totalRows = 0;
                _pageIndex = 0;
                ClearEditorState();
                return false;
            }

            try
            {
                List<object> filterArguments;
                string where = BuildFilter(out filterArguments);
                string table = SqliteDatabase.QuoteIdentifier(_selectedObject.Name);

                string countSql = "SELECT COUNT(*) FROM " + table +
                                  (where.Length > 0 ? " WHERE " + where : string.Empty);
                _totalRows = Convert.ToInt32(
                    _db.Query(countSql, filterArguments.ToArray()).GetValue(0, 0),
                    CultureInfo.InvariantCulture);

                int pageCount = GetPageCount();
                if (page < 0)
                {
                    page = 0;
                }
                if (page >= pageCount)
                {
                    page = pageCount - 1;
                }
                _pageIndex = page;

                var arguments = new List<object>(filterArguments);
                arguments.Add((long)PageSize);
                arguments.Add((long)(_pageIndex * PageSize));

                string sql = "SELECT * FROM " + table +
                             (where.Length > 0 ? " WHERE " + where : string.Empty) +
                             " ORDER BY " + BuildOrderBy() + " LIMIT ? OFFSET ?";
                _rows = _db.Query(sql, arguments.ToArray());

                if (selectRowIndex >= 0 && selectRowIndex < _rows.RowCount)
                {
                    SelectRowInternal(selectRowIndex);
                }
                else
                {
                    ClearEditorState();
                }
                return true;
            }
            catch (Exception exception)
            {
                _rows = new SqliteQueryResult();
                _totalRows = 0;
                _pageIndex = 0;
                ClearEditorState();
                SetMessage("读取记录失败：" + exception.Message, MessageType.Error);
                return false;
            }
        }

        private string BuildFilter(out List<object> arguments)
        {
            arguments = new List<object>();
            var clauses = new List<string>();
            if (!string.IsNullOrEmpty(_appliedSearch) && _columns.Count > 0)
            {
                var builder = new StringBuilder();
                builder.Append('(');
                for (int i = 0; i < _columns.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(" OR ");
                    }
                    builder.Append("instr(lower(CAST(");
                    builder.Append(SqliteDatabase.QuoteIdentifier(_columns[i].Name));
                    builder.Append(" AS TEXT)), lower(?)) > 0");
                    arguments.Add(_appliedSearch);
                }
                builder.Append(')');
                clauses.Add(builder.ToString());
            }

            for (int i = 0; i < _columnFilters.Count; i++)
            {
                ColumnFilter filter = _columnFilters[i];
                if (filter == null || string.IsNullOrEmpty(filter.Column) ||
                    !_columnIndexByName.ContainsKey(filter.Column))
                {
                    continue;
                }
                clauses.Add(SqliteDatabase.QuoteIdentifier(filter.Column) + " = ?");
                arguments.Add(filter.Value ?? string.Empty);
            }
            return string.Join(" AND ", clauses.ToArray());
        }

        private string BuildOrderBy()
        {
            var columns = new List<string>();
            for (int i = 0; i < _primaryKeyColumns.Count; i++)
            {
                columns.Add(SqliteDatabase.QuoteIdentifier(_primaryKeyColumns[i].Name));
            }
            if (columns.Count == 0 && _columns.Count > 0)
            {
                columns.Add(SqliteDatabase.QuoteIdentifier(_columns[0].Name));
            }
            if (columns.Count == 0)
            {
                return "rowid";
            }
            return string.Join(", ", columns.ToArray());
        }

        private void SelectRowInternal(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _rows.RowCount)
            {
                ClearEditorState();
                return;
            }

            object[] row = _rows.Rows[rowIndex];
            ClearInfoMessage();
            InvalidateRelatedCache();
            _isNewRecord = false;
            _selectedRowIndex = rowIndex;
            _dirty = false;
            _editorScroll = Vector2.zero;

            var aligned = new object[_columns.Count];
            _fieldBuffers.Clear();
            for (int i = 0; i < _columns.Count; i++)
            {
                object value = null;
                int sourceIndex = _rows.GetColumnIndex(_columns[i].Name);
                if (sourceIndex >= 0 && sourceIndex < row.Length)
                {
                    value = row[sourceIndex];
                }
                aligned[i] = value;

                var buffer = new FieldBuffer
                {
                    Column = _columns[i],
                    IsNull = value == null,
                    Text = value == null ? string.Empty : FormatValue(value, _columns[i]),
                };
                _fieldBuffers.Add(buffer);
            }
            _originalRow = aligned;
        }

        private void ClearEditorState()
        {
            _selectedRowIndex = -1;
            _isNewRecord = false;
            _originalRow = null;
            _fieldBuffers.Clear();
            _dirty = false;
        }

        private bool ConfirmDiscardChanges()
        {
            if (!_dirty)
            {
                return true;
            }
            return EditorUtility.DisplayDialog(
                "未保存的修改",
                "当前记录有未保存的修改。继续操作将丢弃这些修改。",
                "丢弃并继续",
                "取消");
        }

        // ---------------------------------------------------------------------
        // Messages and small helpers
        // ---------------------------------------------------------------------

        private void SetMessage(string message, MessageType type)
        {
            _message = message ?? string.Empty;
            _messageType = type;
            _hasMessage = !string.IsNullOrEmpty(_message);
            Repaint();
        }

        private void ClearInfoMessage()
        {
            if (_hasMessage && _messageType == MessageType.Info)
            {
                _message = string.Empty;
                _hasMessage = false;
            }
        }

        private static string GetDefaultDatabasePath()
        {
            DirectoryInfo projectDirectory = Directory.GetParent(Application.dataPath);
            if (projectDirectory == null || projectDirectory.Parent == null)
            {
                return string.Empty;
            }
            string projectRoot = projectDirectory.FullName;
            string workspaceRoot = projectDirectory.Parent.FullName;
            string candidate = System.IO.Path.Combine(workspaceRoot, "敌人库", "test.db");
            if (File.Exists(candidate))
            {
                return candidate;
            }
            candidate = System.IO.Path.Combine(projectRoot, "敌人库", "test.db");
            if (File.Exists(candidate))
            {
                return candidate;
            }
            return System.IO.Path.Combine(workspaceRoot, "敌人库", "test.db");
        }

        private static string FormatValue(object value, SqliteColumnInfo column)
        {
            if (value == null)
            {
                return string.Empty;
            }
            if (value is byte[])
            {
                return Convert.ToBase64String((byte[])value);
            }
            if (value is double)
            {
                return ((double)value).ToString("R", CultureInfo.InvariantCulture);
            }
            if (value is float)
            {
                return ((float)value).ToString("R", CultureInfo.InvariantCulture);
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static string Shorten(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            string singleLine = text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            if (singleLine.Length <= maxLength)
            {
                return singleLine;
            }
            return singleLine.Substring(0, maxLength - 1) + "…";
        }

    }
}
