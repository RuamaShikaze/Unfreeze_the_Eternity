using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.CardDatabase;

namespace Unfreeze.Eternity.CardDatabase.Editor
{
    public sealed partial class CardDatabaseWindow
    {
        private sealed class ColumnFilter
        {
            public ColumnFilter(string column, string value)
            {
                Column = column;
                Value = value;
            }

            public string Column { get; private set; }

            public string Value { get; private set; }
        }

        private string _relatedActionId;
        private string _relatedError;
        private readonly List<string> _relatedEffectLabels = new List<string>();
        private readonly List<string> _relatedKeywordLabels = new List<string>();
        private readonly List<string> _relatedOpenItemLabels = new List<string>();

        private bool HasActiveFilter
        {
            get { return !string.IsNullOrEmpty(_appliedSearch) || _columnFilters.Count > 0; }
        }

        private void DrawColumnFilterSummary()
        {
            if (_columnFilters.Count == 0)
            {
                return;
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                new GUIContent("字段筛选：" + DescribeFilters(_columnFilters),
                    "字段筛选使用精确匹配；与上方搜索同时使用时取交集。"),
                EditorStyles.miniLabel,
                GUILayout.ExpandWidth(true));
            if (GUILayout.Button("清除字段筛选", GUILayout.Width(96f)))
            {
                ClearColumnFilters();
            }
            EditorGUILayout.EndHorizontal();
        }

        private bool OpenTableWithFilters(string objectName, IList<ColumnFilter> filters)
        {
            if (_db == null)
            {
                return false;
            }

            int index = FindObjectIndex(objectName);
            if (index < 0)
            {
                SetMessage("找不到目标表/视图：" + objectName, MessageType.Error);
                return false;
            }

            if (!ConfirmDiscardChanges())
            {
                return false;
            }

            _selectedObjectIndex = index;
            if (!LoadSelectedObject())
            {
                return false;
            }

            _columnFilters.Clear();
            if (filters != null)
            {
                for (int i = 0; i < filters.Count; i++)
                {
                    ColumnFilter filter = filters[i];
                    if (filter != null && !string.IsNullOrEmpty(filter.Column))
                    {
                        _columnFilters.Add(new ColumnFilter(filter.Column, filter.Value));
                    }
                }
            }
            _searchText = string.Empty;
            _appliedSearch = string.Empty;
            return LoadPage(0, 0);
        }

        private void OpenRelatedTable(string objectName, IList<ColumnFilter> filters)
        {
            if (OpenTableWithFilters(objectName, filters))
            {
                SetMessage("已打开 " + objectName + "（" + DescribeFilters(filters) + "）",
                    MessageType.Info);
            }
        }

        private void OpenRelatedNew(
            string objectName,
            IList<ColumnFilter> filters,
            Dictionary<string, string> prefills)
        {
            if (_db == null || _db.IsReadOnly)
            {
                SetMessage("当前数据库只读，不能新增记录。", MessageType.Warning);
                return;
            }

            if (!OpenTableWithFilters(objectName, filters))
            {
                return;
            }
            if (!_isEditableTable)
            {
                SetMessage("目标表不可写：" + _readOnlyReason, MessageType.Warning);
                return;
            }

            BeginNewRecord();
            if (prefills != null)
            {
                foreach (KeyValuePair<string, string> pair in prefills)
                {
                    PrefillFieldValue(pair.Key, pair.Value);
                }
            }
            SetMessage("已打开 " + objectName + " 的新增记录，关联字段已预填。", MessageType.Info);
        }

        private void PrefillFieldValue(string columnName, string value)
        {
            int index;
            if (!_columnIndexByName.TryGetValue(columnName, out index) ||
                index < 0 || index >= _fieldBuffers.Count)
            {
                return;
            }

            FieldBuffer buffer = _fieldBuffers[index];
            if (value == null)
            {
                buffer.IsNull = true;
                buffer.Text = string.Empty;
            }
            else
            {
                buffer.IsNull = false;
                buffer.Text = value;
            }
        }

        private void DrawActionRelatedTab()
        {
            string actionId = GetCurrentActionId();
            if (string.IsNullOrEmpty(actionId))
            {
                EditorGUILayout.HelpBox("当前记录没有可用的行动 ID。", MessageType.Info);
                return;
            }

            EnsureRelatedData(actionId);
            string actionName = GetCurrentFieldText("name_zh");
            string title = "关联数据 · " + actionId;
            if (!string.IsNullOrEmpty(actionName))
            {
                title += " " + actionName;
            }
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);

            if (_dirty)
            {
                EditorGUILayout.HelpBox(
                    "当前行动字段有未保存的修改；下面的关联数据按已保存的记录显示。",
                    MessageType.Info);
            }
            if (!string.IsNullOrEmpty(_relatedError))
            {
                EditorGUILayout.HelpBox("读取关联数据失败：" + _relatedError, MessageType.Error);
                return;
            }

            _relatedScroll = EditorGUILayout.BeginScrollView(_relatedScroll, GUILayout.ExpandHeight(true));

            DrawRelatedGroup(
                "行动效果",
                _relatedEffectLabels,
                "action_effects",
                new List<ColumnFilter> { new ColumnFilter("action_id", actionId) },
                new Dictionary<string, string> { { "action_id", actionId } });

            DrawRelatedGroup(
                "关键词",
                _relatedKeywordLabels,
                "action_keywords",
                new List<ColumnFilter> { new ColumnFilter("action_id", actionId) },
                new Dictionary<string, string> { { "action_id", actionId } });

            DrawRelatedGroup(
                "待办事项",
                _relatedOpenItemLabels,
                "open_items",
                new List<ColumnFilter>
                {
                    new ColumnFilter("target_type", "action"),
                    new ColumnFilter("target_id", actionId),
                },
                new Dictionary<string, string>
                {
                    { "target_type", "action" },
                    { "target_id", actionId },
                });

            EditorGUILayout.EndScrollView();
        }

        private void DrawRelatedGroup(
            string title,
            List<string> labels,
            string objectName,
            IList<ColumnFilter> filters,
            Dictionary<string, string> prefills)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(title + "（" + labels.Count + "）", EditorStyles.boldLabel,
                GUILayout.ExpandWidth(true));
            if (GUILayout.Button("打开表", GUILayout.Width(64f)))
            {
                OpenRelatedTable(objectName, filters);
            }
            EditorGUI.BeginDisabledGroup(_db == null || _db.IsReadOnly);
            if (GUILayout.Button("新增", GUILayout.Width(54f)))
            {
                OpenRelatedNew(objectName, filters, prefills);
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            if (labels.Count == 0)
            {
                EditorGUILayout.LabelField("（无）", EditorStyles.miniLabel);
            }
            else
            {
                for (int i = 0; i < labels.Count; i++)
                {
                    EditorGUILayout.LabelField("· " + Shorten(labels[i], 150), EditorStyles.miniLabel);
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void EnsureRelatedData(string actionId)
        {
            if (string.Equals(_relatedActionId, actionId, StringComparison.Ordinal))
            {
                return;
            }

            _relatedActionId = actionId;
            _relatedError = null;
            _relatedEffectLabels.Clear();
            _relatedKeywordLabels.Clear();
            _relatedOpenItemLabels.Clear();

            try
            {
                SqliteQueryResult effects = _db.Query(
                    "SELECT seq, effect_type, amount_formula, condition " +
                    "FROM action_effects WHERE action_id = ? ORDER BY seq", actionId);
                for (int i = 0; i < effects.RowCount; i++)
                {
                    object[] row = effects.Rows[i];
                    string seq = Convert.ToString(row[0], CultureInfo.InvariantCulture);
                    string effectType = row[1] == null ? string.Empty : Convert.ToString(row[1], CultureInfo.InvariantCulture);
                    string amount = row[2] == null ? string.Empty : Convert.ToString(row[2], CultureInfo.InvariantCulture);
                    string condition = row[3] == null ? string.Empty : Convert.ToString(row[3], CultureInfo.InvariantCulture);

                    var label = new StringBuilder();
                    label.Append(seq);
                    label.Append(". ");
                    label.Append(GetLookupText("effect_type", effectType));
                    if (!string.IsNullOrEmpty(amount))
                    {
                        label.Append(" · ").Append(amount);
                    }
                    if (!string.IsNullOrEmpty(condition))
                    {
                        label.Append("（").Append(condition).Append("）");
                    }
                    _relatedEffectLabels.Add(label.ToString());
                }

                SqliteQueryResult keywords = _db.Query(
                    "SELECT k.keyword_id, k.name_zh " +
                    "FROM action_keywords ak JOIN keywords k ON k.keyword_id = ak.keyword_id " +
                    "WHERE ak.action_id = ? ORDER BY k.keyword_id", actionId);
                for (int i = 0; i < keywords.RowCount; i++)
                {
                    object[] row = keywords.Rows[i];
                    string name = row[1] == null || string.IsNullOrEmpty(Convert.ToString(row[1], CultureInfo.InvariantCulture))
                        ? Convert.ToString(row[0], CultureInfo.InvariantCulture)
                        : Convert.ToString(row[1], CultureInfo.InvariantCulture);
                    _relatedKeywordLabels.Add(name);
                }

                SqliteQueryResult openItems = _db.Query(
                    "SELECT item_id, field_name, priority, status " +
                    "FROM open_items WHERE target_type = 'action' AND target_id = ? ORDER BY item_id", actionId);
                for (int i = 0; i < openItems.RowCount; i++)
                {
                    object[] row = openItems.Rows[i];
                    string itemId = Convert.ToString(row[0], CultureInfo.InvariantCulture);
                    string fieldName = row[1] == null ? string.Empty : Convert.ToString(row[1], CultureInfo.InvariantCulture);
                    string priority = row[2] == null ? string.Empty : Convert.ToString(row[2], CultureInfo.InvariantCulture);
                    string status = row[3] == null ? string.Empty : Convert.ToString(row[3], CultureInfo.InvariantCulture);
                    _relatedOpenItemLabels.Add(
                        "#" + itemId + " " + fieldName + "（" +
                        GetLookupText("open_item_priority", priority) + " / " +
                        GetLookupText("open_item_status", status) + "）");
                }
            }
            catch (Exception exception)
            {
                _relatedError = exception.Message;
            }
        }

        private string GetCurrentActionId()
        {
            if (!string.Equals(_selectedObjectName, "actions", StringComparison.OrdinalIgnoreCase) ||
                _isNewRecord || _selectedRowIndex < 0 || _originalRow == null)
            {
                return null;
            }

            int index;
            if (!_columnIndexByName.TryGetValue("action_id", out index) ||
                index < 0 || index >= _originalRow.Length)
            {
                return null;
            }
            return _originalRow[index] == null
                ? null
                : Convert.ToString(_originalRow[index], CultureInfo.InvariantCulture);
        }

        private string GetCurrentFieldText(string columnName)
        {
            int index;
            if (!_columnIndexByName.TryGetValue(columnName, out index) ||
                index < 0 || index >= _fieldBuffers.Count)
            {
                return string.Empty;
            }
            return _fieldBuffers[index].Text ?? string.Empty;
        }

        private string DescribeFilters(IList<ColumnFilter> filters)
        {
            if (filters == null || filters.Count == 0)
            {
                return "无额外筛选";
            }

            var builder = new StringBuilder();
            for (int i = 0; i < filters.Count; i++)
            {
                ColumnFilter filter = filters[i];
                if (filter == null || string.IsNullOrEmpty(filter.Column))
                {
                    continue;
                }
                if (builder.Length > 0)
                {
                    builder.Append("；");
                }
                builder.Append(SchemaDisplayNames.FieldNameZh(filter.Column) ?? filter.Column);
                builder.Append(" = ");
                builder.Append(Shorten(filter.Value ?? string.Empty, 40));
            }
            return builder.ToString();
        }

        private void ClearColumnFilters()
        {
            if (_columnFilters.Count == 0)
            {
                return;
            }
            if (!ConfirmDiscardChanges())
            {
                return;
            }
            _columnFilters.Clear();
            LoadPage(0, 0);
        }

        private void InvalidateRelatedCache()
        {
            _relatedActionId = null;
            _relatedError = null;
            _relatedEffectLabels.Clear();
            _relatedKeywordLabels.Clear();
            _relatedOpenItemLabels.Clear();
            _relatedScroll = Vector2.zero;
        }
    }
}
