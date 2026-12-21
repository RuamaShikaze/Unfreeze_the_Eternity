using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.CardDatabase;

namespace Unfreeze.Eternity.CardDatabase.Editor
{
    public sealed partial class CardDatabaseWindow
    {
        private static readonly HashSet<string> MultilineFieldNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "description", "notes", "source_text", "review_note", "issue",
                "current_value", "how_to_fill", "details", "summary",
                "params_json", "rules_json",
            };

        private sealed class FieldBuffer
        {
            public SqliteColumnInfo Column;
            public string Text = string.Empty;
            public bool IsNull;
        }

        // ---------------------------------------------------------------------
        // Record editor
        // ---------------------------------------------------------------------

        private void DrawRecordEditor()
        {
            EditorGUILayout.BeginVertical(
                EditorStyles.helpBox,
                GUILayout.ExpandWidth(true),
                GUILayout.ExpandHeight(true));

            DrawRecordHeader();

            if (_columns.Count == 0)
            {
                EditorGUILayout.HelpBox("该对象没有可见字段。", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            DrawRecordButtons();

            if (!_isNewRecord && _selectedRowIndex < 0)
            {
                EditorGUILayout.HelpBox("在左侧选择一条记录，或点击『新增』创建记录。", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            bool showRelated = !_isNewRecord && _selectedRowIndex >= 0 &&
                               string.Equals(_selectedObjectName, "actions", StringComparison.OrdinalIgnoreCase);
            if (showRelated)
            {
                _recordDetailTab = GUILayout.Toolbar(
                    _recordDetailTab,
                    new string[] { "字段", "关联数据" });
            }

            if (showRelated && _recordDetailTab == 1)
            {
                DrawActionRelatedTab();
            }
            else
            {
                _editorScroll = EditorGUILayout.BeginScrollView(_editorScroll, GUILayout.ExpandHeight(true));
                for (int i = 0; i < _fieldBuffers.Count; i++)
                {
                    DrawField(_fieldBuffers[i]);
                }
                EditorGUILayout.EndScrollView();
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawRecordHeader()
        {
            EditorGUILayout.BeginHorizontal();

            string title;
            if (_isNewRecord)
            {
                title = "新增记录";
            }
            else if (_selectedRowIndex >= 0)
            {
                title = _isEditableTable ? "编辑记录" : "查看记录";
                string keySummary = BuildOriginalPrimaryKeySummary();
                if (!string.IsNullOrEmpty(keySummary))
                {
                    title += "  ·  " + keySummary;
                }
            }
            else
            {
                title = "未选择记录";
            }
            if (_dirty)
            {
                title += " *";
            }

            EditorGUILayout.LabelField(new GUIContent(title, "带 * 表示当前记录有未保存的修改。"),
                EditorStyles.boldLabel, GUILayout.ExpandWidth(true));

            EditorGUILayout.EndHorizontal();

            if (!_isEditableTable && !string.IsNullOrEmpty(_readOnlyReason))
            {
                EditorGUILayout.HelpBox(
                    _readOnlyReason + "：可以查看全部字段；只读时不提供新增、修改和删除。",
                    MessageType.None);
            }
        }

        private void DrawRecordButtons()
        {
            EditorGUILayout.BeginHorizontal();
            bool hasRecord = !_isNewRecord && _selectedRowIndex >= 0;

            EditorGUI.BeginDisabledGroup(!_isEditableTable || _isNewRecord);
            if (GUILayout.Button("新增", GUILayout.Width(64)))
            {
                if (ConfirmDiscardChanges())
                {
                    BeginNewRecord();
                }
            }
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(!_isEditableTable || (!_isNewRecord && !hasRecord));
            if (_isNewRecord)
            {
                if (GUILayout.Button("插入记录", GUILayout.Width(80)))
                {
                    SaveRecord(true);
                }
            }
            else
            {
                if (GUILayout.Button("保存修改", GUILayout.Width(80)))
                {
                    SaveRecord(false);
                }
                if (GUILayout.Button("删除记录", GUILayout.Width(80)))
                {
                    DeleteSelectedRecord();
                }
            }
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(!_isNewRecord && !hasRecord);
            if (GUILayout.Button("重置", GUILayout.Width(64)))
            {
                ResetRecord();
            }
            EditorGUI.EndDisabledGroup();

            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField(
                _isNewRecord ? "新记录" : (hasRecord ? "按主键定位" : string.Empty),
                EditorStyles.miniLabel,
                GUILayout.Width(80));
            EditorGUILayout.EndHorizontal();
        }

        private void DrawField(FieldBuffer buffer)
        {
            SqliteColumnInfo column = buffer.Column;
            bool canEdit = _isEditableTable && !column.IsHidden;
            bool canBeNull = CanBeNullInEditor(column);

            EditorGUILayout.BeginHorizontal();

            string label = BuildFieldLabel(column);
            EditorGUILayout.LabelField(
                new GUIContent(label, BuildFieldTooltip(column)),
                column.IsPrimaryKey ? EditorStyles.boldLabel : EditorStyles.label,
                GUILayout.Width(300f));

            bool oldNull = buffer.IsNull;
            bool newNull = oldNull;
            EditorGUI.BeginDisabledGroup(!canBeNull);
            newNull = EditorGUILayout.ToggleLeft("NULL", oldNull, GUILayout.Width(54f));
            EditorGUI.EndDisabledGroup();

            string oldText = buffer.Text;
            string newText = oldText;
            bool textEnabled = canEdit && !newNull;

            string choiceText;
            if (TryDrawFieldChoiceControl(column, buffer, textEnabled, newNull, out choiceText))
            {
                newText = choiceText;
            }
            else
            {
                EditorGUI.BeginDisabledGroup(!textEnabled);
                string shown = newNull ? string.Empty : oldText;
                if (IsMultilineField(column))
                {
                    newText = EditorGUILayout.TextArea(shown, GUILayout.MinHeight(44f), GUILayout.ExpandWidth(true));
                }
                else
                {
                    newText = EditorGUILayout.TextField(shown, GUILayout.ExpandWidth(true));
                }
                EditorGUI.EndDisabledGroup();
            }

            if (newNull != oldNull)
            {
                buffer.IsNull = newNull;
            }
            if (!newNull && newText != oldText)
            {
                buffer.Text = newText;
            }
            if (newNull != oldNull || (!newNull && newText != oldText))
            {
                MarkDirty();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void MarkDirty()
        {
            _dirty = true;
            ClearInfoMessage();
        }

        private string BuildFieldLabel(SqliteColumnInfo column)
        {
            string type = string.IsNullOrEmpty(column.DeclaredType) ? "?" : column.DeclaredType;
            string label = SchemaDisplayNames.FieldLabel(column.Name) + "  [" + type + "]";
            if (column.IsPrimaryKey)
            {
                label += " 主键";
            }
            if (column.NotNull)
            {
                label += " 非空";
            }
            if (column.IsHidden)
            {
                label += " 隐藏";
            }
            return label;
        }

        private string BuildFieldTooltip(SqliteColumnInfo column)
        {
            string tooltip = "字段：" + SchemaDisplayNames.FieldLabel(column.Name) +
                             "；类型：" +
                             (string.IsNullOrEmpty(column.DeclaredType) ? "无声明类型" : column.DeclaredType);
            tooltip += column.IsPrimaryKey ? "；主键（PK）" : string.Empty;
            tooltip += column.NotNull ? "；非空（NOT NULL）" : "；允许 NULL";
            tooltip += column.IsHidden ? "；隐藏/生成列（只读，不参与写入）" : string.Empty;
            if (!string.IsNullOrEmpty(column.DefaultSql))
            {
                tooltip += "；默认值：" + column.DefaultSql;
            }
            return tooltip;
        }

        private bool IsMultilineField(SqliteColumnInfo column)
        {
            return column.Name.EndsWith("_json", StringComparison.OrdinalIgnoreCase) ||
                   MultilineFieldNames.Contains(column.Name);
        }

        private bool CanBeNullInEditor(SqliteColumnInfo column)
        {
            if (!_isEditableTable || column.IsHidden)
            {
                return false;
            }
            if (column.IsPrimaryKey)
            {
                return _isNewRecord && IsAutoIncrementIntegerPrimaryKey(column);
            }
            if (column.NotNull)
            {
                return false;
            }
            return true;
        }

        private bool IsAutoIncrementIntegerPrimaryKey(SqliteColumnInfo column)
        {
            if (_primaryKeyColumns.Count != 1 || !column.IsPrimaryKey)
            {
                return false;
            }
            return string.Equals(column.DeclaredType.Trim(), "INTEGER", StringComparison.OrdinalIgnoreCase);
        }

        private void BeginNewRecord()
        {
            ClearInfoMessage();
            _recordDetailTab = 0;
            _isNewRecord = true;
            _selectedRowIndex = -1;
            _originalRow = null;
            _dirty = false;
            _editorScroll = Vector2.zero;
            _fieldBuffers.Clear();

            for (int i = 0; i < _columns.Count; i++)
            {
                SqliteColumnInfo column = _columns[i];
                bool isNull;
                string text;

                if (column.IsHidden)
                {
                    isNull = true;
                    text = string.Empty;
                }
                else if (column.DefaultSql != null)
                {
                    ParseDefaultSql(column.DefaultSql, out text, out isNull);
                }
                else
                {
                    text = string.Empty;
                    isNull = !column.NotNull;
                }

                if (column.IsPrimaryKey && !IsAutoIncrementIntegerPrimaryKey(column))
                {
                    isNull = false;
                }
                if (column.NotNull && !column.IsHidden)
                {
                    isNull = false;
                }

                _fieldBuffers.Add(new FieldBuffer
                {
                    Column = column,
                    Text = text ?? string.Empty,
                    IsNull = isNull,
                });
            }
        }

        private static void ParseDefaultSql(string defaultSql, out string text, out bool isNull)
        {
            string value = defaultSql == null ? string.Empty : defaultSql.Trim();
            if (value.Length == 0 || value.Equals("NULL", StringComparison.OrdinalIgnoreCase))
            {
                text = string.Empty;
                isNull = true;
                return;
            }
            if (value.Length >= 2 && value[0] == '\'' && value[value.Length - 1] == '\'')
            {
                text = value.Substring(1, value.Length - 2).Replace("''", "'");
                isNull = false;
                return;
            }
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
            {
                text = value.Substring(1, value.Length - 2).Replace("\"\"", "\"");
                isNull = false;
                return;
            }
            // Numeric literal or an expression such as CURRENT_TIMESTAMP. Numeric text is
            // converted according to the column affinity on save.
            text = value;
            isNull = false;
        }

        private void ResetRecord()
        {
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            if (_isNewRecord)
            {
                BeginNewRecord();
            }
            else if (_selectedRowIndex >= 0)
            {
                SelectRowInternal(_selectedRowIndex);
            }
            else
            {
                ClearEditorState();
            }
        }

        // ---------------------------------------------------------------------
        // Create / Update / Delete
        // ---------------------------------------------------------------------

        private void SaveRecord(bool insert)
        {
            if (!_isEditableTable)
            {
                return;
            }

            var values = new Dictionary<string, object>();
            string error = null;
            for (int i = 0; i < _fieldBuffers.Count; i++)
            {
                FieldBuffer buffer = _fieldBuffers[i];
                SqliteColumnInfo column = buffer.Column;
                if (column.IsHidden)
                {
                    continue;
                }

                object value = ConvertBufferToValue(buffer, out error);
                if (error != null)
                {
                    SetMessage(error, MessageType.Error);
                    return;
                }
                if (value == null)
                {
                    if (column.NotNull)
                    {
                        SetMessage("字段 '" + column.Name + "' 为 NOT NULL，不能设为 NULL。", MessageType.Error);
                        return;
                    }
                    if (column.IsPrimaryKey && !(insert && IsAutoIncrementIntegerPrimaryKey(column)))
                    {
                        SetMessage("主键字段 '" + column.Name + "' 不能为 NULL。", MessageType.Error);
                        return;
                    }
                }
                values[column.Name] = value;
            }

            if (insert)
            {
                InsertRecord(values);
            }
            else
            {
                UpdateRecord(values);
            }
        }

        private void InsertRecord(Dictionary<string, object> values)
        {
            string table = _selectedObject.Name;
            try
            {
                _db.Insert(table, values);
            }
            catch (Exception exception)
            {
                SetMessage("新增失败：" + exception.Message, MessageType.Error);
                return;
            }

            List<object> newKeys;
            bool hasKeys = TryGetPrimaryKeyValues(values, true, out newKeys);
            _dirty = false;
            InvalidateChoiceCaches();
            InvalidateRelatedCache();
            LoadPage(_pageIndex, -1);

            int found = hasKeys ? FindRowByPrimaryKey(newKeys) : -1;
            if (found >= 0)
            {
                SelectRowInternal(found);
                SetMessage("已新增记录，主键：" + BuildPrimaryKeySummary(newKeys), MessageType.Info);
            }
            else
            {
                SetMessage(
                    "已新增记录" +
                    (hasKeys ? "（主键：" + BuildPrimaryKeySummary(newKeys) + "）" : string.Empty) +
                    "；当前页/搜索条件下未显示，可搜索其主键。",
                    MessageType.Info);
            }
            Repaint();
        }

        private void UpdateRecord(Dictionary<string, object> values)
        {
            if (_selectedRowIndex < 0 || _originalRow == null)
            {
                SetMessage("没有选中的记录。", MessageType.Error);
                return;
            }

            Dictionary<string, object> keys;
            if (!TryBuildOriginalPrimaryKeyDictionary(out keys, out string error))
            {
                SetMessage(error, MessageType.Error);
                return;
            }

            string table = _selectedObject.Name;
            int changeCount;
            try
            {
                changeCount = _db.Update(table, values, keys);
            }
            catch (Exception exception)
            {
                SetMessage("保存失败：" + exception.Message, MessageType.Error);
                return;
            }

            List<object> newKeys;
            bool hasKeys = TryGetPrimaryKeyValues(values, false, out newKeys);
            List<object> fallbackKeys = null;
            if (!hasKeys)
            {
                TryGetPrimaryKeyValuesFromOriginal(out fallbackKeys);
            }
            _dirty = false;
            InvalidateChoiceCaches();
            InvalidateRelatedCache();
            LoadPage(_pageIndex, -1);

            if (!hasKeys && fallbackKeys != null && fallbackKeys.Count > 0)
            {
                newKeys = fallbackKeys;
                hasKeys = true;
            }

            int found = hasKeys ? FindRowByPrimaryKey(newKeys) : -1;
            if (found >= 0)
            {
                SelectRowInternal(found);
                SetMessage(
                    "已保存" + (changeCount > 0 ? "（主键：" + BuildPrimaryKeySummary(newKeys) + "）" : "（没有字段发生变化）"),
                    MessageType.Info);
            }
            else
            {
                SetMessage("已保存；记录已不在当前页/搜索结果中。", MessageType.Info);
            }
            Repaint();
        }

        private void DeleteSelectedRecord()
        {
            if (!_isEditableTable || _isNewRecord || _selectedRowIndex < 0)
            {
                return;
            }

            Dictionary<string, object> keys;
            if (!TryBuildOriginalPrimaryKeyDictionary(out keys, out string error))
            {
                SetMessage(error, MessageType.Error);
                return;
            }

            string summary = BuildDictionaryKeySummary(keys);
            if (!EditorUtility.DisplayDialog(
                    "删除记录",
                    "确定从表 '" + _selectedObject.Name + "' 删除这条记录？\n" + summary,
                    "删除",
                    "取消"))
            {
                return;
            }

            int changeCount;
            try
            {
                changeCount = _db.Delete(_selectedObject.Name, keys);
            }
            catch (Exception exception)
            {
                SetMessage("删除失败：" + exception.Message, MessageType.Error);
                return;
            }

            int preferred = _selectedRowIndex;
            _dirty = false;
            InvalidateChoiceCaches();
            InvalidateRelatedCache();
            LoadPage(_pageIndex, preferred);
            if (changeCount > 0)
            {
                SetMessage("已删除记录（" + summary + "）。", MessageType.Info);
            }
            else
            {
                SetMessage("没有删除任何行（记录可能已被外部修改）。", MessageType.Warning);
            }
            Repaint();
        }

        // ---------------------------------------------------------------------
        // Key and value helpers
        // ---------------------------------------------------------------------

        private bool TryBuildOriginalPrimaryKeyDictionary(out Dictionary<string, object> keys, out string error)
        {
            keys = new Dictionary<string, object>();
            error = null;
            if (_primaryKeyColumns.Count == 0)
            {
                error = "该表没有主键，无法定位记录。";
                return false;
            }
            if (_originalRow == null)
            {
                error = "没有选中的记录。";
                return false;
            }
            for (int i = 0; i < _primaryKeyColumns.Count; i++)
            {
                SqliteColumnInfo pk = _primaryKeyColumns[i];
                int index;
                if (!_columnIndexByName.TryGetValue(pk.Name, out index) || index < 0 || index >= _originalRow.Length)
                {
                    error = "主键字段 '" + pk.Name + "' 没有对应列。";
                    return false;
                }
                object value = _originalRow[index];
                if (value == null)
                {
                    error = "主键字段 '" + pk.Name + "' 为空，无法安全定位记录。";
                    return false;
                }
                keys[pk.Name] = value;
            }
            return true;
        }

        private bool TryGetPrimaryKeyValuesFromOriginal(out List<object> keys)
        {
            keys = new List<object>();
            Dictionary<string, object> dictionary;
            string error;
            if (!TryBuildOriginalPrimaryKeyDictionary(out dictionary, out error))
            {
                return false;
            }
            for (int i = 0; i < _primaryKeyColumns.Count; i++)
            {
                keys.Add(dictionary[_primaryKeyColumns[i].Name]);
            }
            return true;
        }

        private bool TryGetPrimaryKeyValues(
            Dictionary<string, object> values,
            bool allowLastInsertRowId,
            out List<object> keys)
        {
            keys = new List<object>();
            bool hasAnyKey = _primaryKeyColumns.Count > 0;
            if (!hasAnyKey)
            {
                return false;
            }
            for (int i = 0; i < _primaryKeyColumns.Count; i++)
            {
                SqliteColumnInfo pk = _primaryKeyColumns[i];
                object value;
                if (!values.TryGetValue(pk.Name, out value) || value == null)
                {
                    if (allowLastInsertRowId && IsAutoIncrementIntegerPrimaryKey(pk))
                    {
                        value = _db.LastInsertRowId;
                    }
                    else
                    {
                        return false;
                    }
                }
                keys.Add(value);
            }
            return true;
        }

        private string BuildOriginalPrimaryKeySummary()
        {
            Dictionary<string, object> keys;
            string error;
            if (!TryBuildOriginalPrimaryKeyDictionary(out keys, out error))
            {
                return string.Empty;
            }
            return BuildDictionaryKeySummary(keys);
        }

        private string BuildDictionaryKeySummary(Dictionary<string, object> keys)
        {
            if (keys == null || keys.Count == 0)
            {
                return string.Empty;
            }
            var parts = new List<string>();
            for (int i = 0; i < _primaryKeyColumns.Count; i++)
            {
                SqliteColumnInfo pk = _primaryKeyColumns[i];
                object value;
                if (keys.TryGetValue(pk.Name, out value))
                {
                    parts.Add(pk.Name + "=" + Shorten(FormatValue(value, pk), 60));
                }
            }
            if (parts.Count == 0)
            {
                foreach (KeyValuePair<string, object> pair in keys)
                {
                    parts.Add(pair.Key + "=" + Shorten(FormatValue(pair.Value, null), 60));
                }
            }
            return string.Join(", ", parts.ToArray());
        }

        private string BuildPrimaryKeySummary(List<object> values)
        {
            if (values == null || values.Count == 0)
            {
                return string.Empty;
            }
            var parts = new List<string>();
            for (int i = 0; i < _primaryKeyColumns.Count && i < values.Count; i++)
            {
                parts.Add(_primaryKeyColumns[i].Name + "=" +
                          Shorten(FormatValue(values[i], _primaryKeyColumns[i]), 60));
            }
            return string.Join(", ", parts.ToArray());
        }

        private int FindRowByPrimaryKey(List<object> keys)
        {
            if (keys == null || _primaryKeyColumns.Count == 0 || keys.Count != _primaryKeyColumns.Count)
            {
                return -1;
            }
            for (int rowIndex = 0; rowIndex < _rows.RowCount; rowIndex++)
            {
                object[] row = _rows.Rows[rowIndex];
                bool matches = true;
                for (int i = 0; i < _primaryKeyColumns.Count; i++)
                {
                    int columnIndex = _rows.GetColumnIndex(_primaryKeyColumns[i].Name);
                    if (columnIndex < 0 || columnIndex >= row.Length)
                    {
                        matches = false;
                        break;
                    }
                    if (!ValuesEqual(row[columnIndex], keys[i]))
                    {
                        matches = false;
                        break;
                    }
                }
                if (matches)
                {
                    return rowIndex;
                }
            }
            return -1;
        }

        private static bool ValuesEqual(object left, object right)
        {
            if (left == null || right == null)
            {
                return left == null && right == null;
            }
            byte[] leftBytes = left as byte[];
            byte[] rightBytes = right as byte[];
            if (leftBytes != null || rightBytes != null)
            {
                if (leftBytes == null || rightBytes == null || leftBytes.Length != rightBytes.Length)
                {
                    return false;
                }
                for (int i = 0; i < leftBytes.Length; i++)
                {
                    if (leftBytes[i] != rightBytes[i])
                    {
                        return false;
                    }
                }
                return true;
            }
            if (IsNumeric(left) && IsNumeric(right))
            {
                return Convert.ToDouble(left, CultureInfo.InvariantCulture) ==
                       Convert.ToDouble(right, CultureInfo.InvariantCulture);
            }
            return object.Equals(left, right);
        }

        private static bool IsNumeric(object value)
        {
            return value is long || value is int || value is short || value is byte ||
                   value is double || value is float || value is decimal;
        }

        private object ConvertBufferToValue(FieldBuffer buffer, out string error)
        {
            error = null;
            if (buffer.IsNull)
            {
                return null;
            }

            SqliteColumnInfo column = buffer.Column;
            string type = (column.DeclaredType ?? string.Empty).ToUpperInvariant();
            string text = buffer.Text ?? string.Empty;

            if (type.Contains("BLOB"))
            {
                try
                {
                    return text.Length == 0 ? new byte[0] : Convert.FromBase64String(text.Trim());
                }
                catch (FormatException)
                {
                    error = "字段 '" + column.Name + "' 声明为 BLOB，请填写 Base64 文本（或勾选 NULL）。";
                    return null;
                }
            }

            if (type.Contains("INT"))
            {
                long longValue;
                if (!long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out longValue))
                {
                    error = "字段 '" + column.Name + "' 需要整数（INTEGER），当前值不是整数。";
                    return null;
                }
                return longValue;
            }

            if (type.Contains("CHAR") || type.Contains("CLOB") || type.Contains("TEXT"))
            {
                return text;
            }

            if (type.Contains("REAL") || type.Contains("FLOA") || type.Contains("DOUB"))
            {
                double doubleValue;
                if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out doubleValue))
                {
                    error = "字段 '" + column.Name + "' 需要浮点数（REAL），当前值不是数字。";
                    return null;
                }
                return doubleValue;
            }

            if (type.Contains("NUMERIC") || type.Contains("DECIMAL") || type.Length == 0)
            {
                long longValue;
                if (long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out longValue))
                {
                    return longValue;
                }
                double doubleValue;
                if (double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out doubleValue))
                {
                    return doubleValue;
                }
                return text;
            }

            return text;
        }
    }
}
