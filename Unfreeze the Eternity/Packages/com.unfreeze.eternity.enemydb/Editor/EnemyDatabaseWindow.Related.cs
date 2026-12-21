using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.EnemyDatabase;

namespace Unfreeze.Eternity.EnemyDatabase.Editor
{
    public sealed partial class EnemyDatabaseWindow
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

        private string _relatedCacheKey;
        private string _relatedError;
        private readonly List<string> _relatedRuleLabels = new List<string>();
        private readonly List<string> _relatedStepLabels = new List<string>();
        private readonly List<string> _relatedOpenItemLabels = new List<string>();

        private bool HasActiveFilter
        {
            get { return !string.IsNullOrEmpty(_appliedSearch) || _columnFilters.Count > 0; }
        }

        private static bool IsRelatedTabTable(string objectName)
        {
            return string.Equals(objectName, "enemies", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(objectName, "enemy_intents", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(objectName, "enemy_attack_templates", StringComparison.OrdinalIgnoreCase);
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

        private void DrawEnemyRelatedTab()
        {
            string objectName = _selectedObjectName;
            string recordId = GetCurrentRecordId(objectName);
            if (string.IsNullOrEmpty(recordId))
            {
                EditorGUILayout.HelpBox("当前记录没有可用的记录 ID。", MessageType.Info);
                return;
            }

            EnsureRelatedData(objectName, recordId);
            string displayName = GetCurrentFieldText("name");
            string title = "关联数据 · " + recordId;
            if (!string.IsNullOrEmpty(displayName))
            {
                title += " " + displayName;
            }
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);

            if (_dirty)
            {
                EditorGUILayout.HelpBox(
                    "当前记录有未保存的修改；下面的关联数据按已保存的记录显示。",
                    MessageType.Info);
            }
            if (!string.IsNullOrEmpty(_relatedError))
            {
                EditorGUILayout.HelpBox("读取关联数据失败：" + _relatedError, MessageType.Error);
                return;
            }

            _relatedScroll = EditorGUILayout.BeginScrollView(_relatedScroll, GUILayout.ExpandHeight(true));

            if (string.Equals(objectName, "enemies", StringComparison.OrdinalIgnoreCase))
            {
                DrawRelatedGroup(
                    "AI 规则",
                    _relatedRuleLabels,
                    "enemy_ai_rules",
                    new List<ColumnFilter> { new ColumnFilter("enemy_id", recordId) },
                    new Dictionary<string, string> { { "enemy_id", recordId } });
                DrawRelatedGroup(
                    "待办事项",
                    _relatedOpenItemLabels,
                    "open_items",
                    new List<ColumnFilter>
                    {
                        new ColumnFilter("target_type", "enemy"),
                        new ColumnFilter("target_id", recordId),
                    },
                    new Dictionary<string, string> { { "target_type", "enemy" }, { "target_id", recordId } });
            }
            else if (string.Equals(objectName, "enemy_intents", StringComparison.OrdinalIgnoreCase))
            {
                DrawRelatedGroup(
                    "意图步骤",
                    _relatedStepLabels,
                    "enemy_intent_steps",
                    new List<ColumnFilter> { new ColumnFilter("intent_id", recordId) },
                    new Dictionary<string, string> { { "intent_id", recordId } });
                DrawRelatedGroup(
                    "AI 规则",
                    _relatedRuleLabels,
                    "enemy_ai_rules",
                    new List<ColumnFilter> { new ColumnFilter("intent_id", recordId) },
                    new Dictionary<string, string> { { "intent_id", recordId } });
                DrawRelatedGroup(
                    "待办事项",
                    _relatedOpenItemLabels,
                    "open_items",
                    new List<ColumnFilter>
                    {
                        new ColumnFilter("target_type", "intent"),
                        new ColumnFilter("target_id", recordId),
                    },
                    new Dictionary<string, string> { { "target_type", "intent" }, { "target_id", recordId } });
            }
            else if (string.Equals(objectName, "enemy_attack_templates", StringComparison.OrdinalIgnoreCase))
            {
                DrawRelatedGroup(
                    "引用此模板的步骤",
                    _relatedStepLabels,
                    "enemy_intent_steps",
                    new List<ColumnFilter> { new ColumnFilter("area_template_id", recordId) },
                    new Dictionary<string, string> { { "area_template_id", recordId } });
                DrawRelatedGroup(
                    "待办事项",
                    _relatedOpenItemLabels,
                    "open_items",
                    new List<ColumnFilter>
                    {
                        new ColumnFilter("target_type", "attack_template"),
                        new ColumnFilter("target_id", recordId),
                    },
                    new Dictionary<string, string> { { "target_type", "attack_template" }, { "target_id", recordId } });
            }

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

        private void EnsureRelatedData(string objectName, string recordId)
        {
            string cacheKey = objectName + "|" + recordId;
            if (string.Equals(_relatedCacheKey, cacheKey, StringComparison.Ordinal))
            {
                return;
            }

            _relatedCacheKey = cacheKey;
            _relatedError = null;
            _relatedRuleLabels.Clear();
            _relatedStepLabels.Clear();
            _relatedOpenItemLabels.Clear();

            try
            {
                if (string.Equals(objectName, "enemies", StringComparison.OrdinalIgnoreCase))
                {
                    SqliteQueryResult rules = _db.Query(
                        "SELECT r.rule_id, r.intent_id, i.name, r.priority, r.weight, r.enabled " +
                        "FROM enemy_ai_rules r LEFT JOIN enemy_intents i ON i.intent_id = r.intent_id " +
                        "WHERE r.enemy_id = ? ORDER BY r.priority DESC, r.rule_id", recordId);
                    for (int i = 0; i < rules.RowCount; i++)
                    {
                        object[] row = rules.Rows[i];
                        string ruleId = Text(row[0]);
                        string intentId = Text(row[1]);
                        string intentName = Text(row[2]);
                        string priority = Text(row[3]);
                        string weight = Text(row[4]);
                        string enabled = Text(row[5]);
                        _relatedRuleLabels.Add(
                            "#" + ruleId + " " + (string.IsNullOrEmpty(intentName) ? intentId : intentName) +
                            "（" + intentId + "） · 优先级 " + priority +
                            " · 权重 " + weight +
                            " · " + (enabled == "1" ? "启用" : "停用"));
                    }
                    LoadOpenItemLabels("enemy", recordId);
                }
                else if (string.Equals(objectName, "enemy_intents", StringComparison.OrdinalIgnoreCase))
                {
                    SqliteQueryResult steps = _db.Query(
                        "SELECT seq, step_type, area_template_id, damage_type, move_rule, amount_formula " +
                        "FROM enemy_intent_steps WHERE intent_id = ? ORDER BY seq", recordId);
                    for (int i = 0; i < steps.RowCount; i++)
                    {
                        object[] row = steps.Rows[i];
                        string seq = Text(row[0]);
                        string stepType = Text(row[1]);
                        string templateId = Text(row[2]);
                        string damageType = Text(row[3]);
                        string moveRule = Text(row[4]);
                        string amount = Text(row[5]);
                        var label = new StringBuilder();
                        label.Append(seq).Append(". ").Append(GetLookupText("step_type", stepType));
                        if (string.Equals(stepType, "attack", StringComparison.OrdinalIgnoreCase))
                        {
                            label.Append(" · ").Append(templateId)
                                .Append(" / ").Append(GetLookupText("damage_type", damageType));
                        }
                        else if (string.Equals(stepType, "move", StringComparison.OrdinalIgnoreCase))
                        {
                            label.Append(" · ").Append(GetLookupText("move_rule", moveRule));
                        }
                        else if (!string.IsNullOrEmpty(amount))
                        {
                            label.Append(" · ").Append(amount);
                        }
                        _relatedStepLabels.Add(label.ToString());
                    }

                    SqliteQueryResult rules = _db.Query(
                        "SELECT rule_id, enemy_id, priority, weight, enabled " +
                        "FROM enemy_ai_rules WHERE intent_id = ? ORDER BY enemy_id, priority DESC, rule_id",
                        recordId);
                    for (int i = 0; i < rules.RowCount; i++)
                    {
                        object[] row = rules.Rows[i];
                        _relatedRuleLabels.Add(
                            "#" + Text(row[0]) + " 敌人 " + Text(row[1]) +
                            " · 优先级 " + Text(row[2]) + " · 权重 " + Text(row[3]) +
                            " · " + (Text(row[4]) == "1" ? "启用" : "停用"));
                    }
                    LoadOpenItemLabels("intent", recordId);
                }
                else if (string.Equals(objectName, "enemy_attack_templates", StringComparison.OrdinalIgnoreCase))
                {
                    SqliteQueryResult steps = _db.Query(
                        "SELECT s.intent_id, s.seq, i.name " +
                        "FROM enemy_intent_steps s LEFT JOIN enemy_intents i ON i.intent_id = s.intent_id " +
                        "WHERE s.area_template_id = ? ORDER BY s.intent_id, s.seq", recordId);
                    for (int i = 0; i < steps.RowCount; i++)
                    {
                        object[] row = steps.Rows[i];
                        string intentId = Text(row[0]);
                        string intentName = Text(row[2]);
                        _relatedStepLabels.Add(
                            (string.IsNullOrEmpty(intentName) ? intentId : intentName) +
                            "（" + intentId + "） 步骤 " + Text(row[1]));
                    }
                    LoadOpenItemLabels("attack_template", recordId);
                }
            }
            catch (Exception exception)
            {
                _relatedError = exception.Message;
            }
        }

        private void LoadOpenItemLabels(string targetType, string recordId)
        {
            SqliteQueryResult openItems = _db.Query(
                "SELECT item_id, field_name, priority, status " +
                "FROM open_items WHERE target_type = ? AND target_id = ? ORDER BY item_id",
                targetType, recordId);
            for (int i = 0; i < openItems.RowCount; i++)
            {
                object[] row = openItems.Rows[i];
                _relatedOpenItemLabels.Add(
                    "#" + Text(row[0]) + " " + Text(row[1]) + "（" +
                    GetLookupText("open_item_priority", Text(row[2])) + " / " +
                    GetLookupText("open_item_status", Text(row[3])) + "）");
            }
        }

        private string GetCurrentRecordId(string objectName)
        {
            if (!IsRelatedTabTable(objectName) || _isNewRecord || _selectedRowIndex < 0 || _originalRow == null)
            {
                return null;
            }

            string columnName;
            if (string.Equals(objectName, "enemies", StringComparison.OrdinalIgnoreCase))
            {
                columnName = "enemy_id";
            }
            else if (string.Equals(objectName, "enemy_intents", StringComparison.OrdinalIgnoreCase))
            {
                columnName = "intent_id";
            }
            else
            {
                columnName = "template_id";
            }

            int index;
            if (!_columnIndexByName.TryGetValue(columnName, out index) ||
                index < 0 || index >= _originalRow.Length)
            {
                return null;
            }
            return Text(_originalRow[index]);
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

        private static string Text(object value)
        {
            return value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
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
            _relatedCacheKey = null;
            _relatedError = null;
            _relatedRuleLabels.Clear();
            _relatedStepLabels.Clear();
            _relatedOpenItemLabels.Clear();
            _relatedScroll = Vector2.zero;
        }
    }
}
