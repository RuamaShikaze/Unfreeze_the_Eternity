using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Unfreeze.Eternity.EnemyDatabase;

namespace Unfreeze.Eternity.EnemyDatabase.Editor
{
    public sealed partial class EnemyDatabaseWindow
    {
        private sealed class ChoiceOption
        {
            public ChoiceOption(string value, string text)
            {
                Value = value ?? string.Empty;
                Text = text ?? string.Empty;
            }

            public string Value { get; private set; }

            /// <summary>Chinese display text (or the reference row label).</summary>
            public string Text { get; private set; }
        }

        private readonly Dictionary<string, List<ChoiceOption>> _lookupOptionCache =
            new Dictionary<string, List<ChoiceOption>>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, List<ChoiceOption>> _referenceOptionCache =
            new Dictionary<string, List<ChoiceOption>>(StringComparer.OrdinalIgnoreCase);

        private bool _choiceCacheLoaded;

        private void InvalidateChoiceCaches()
        {
            _lookupOptionCache.Clear();
            _referenceOptionCache.Clear();
            _choiceCacheLoaded = false;
        }

        private void EnsureChoiceCaches()
        {
            if (_choiceCacheLoaded || _db == null)
            {
                return;
            }

            _lookupOptionCache.Clear();
            _choiceCacheLoaded = true;
            try
            {
                SqliteQueryResult result = _db.Query(
                    "SELECT domain, code, label_zh FROM lookup_values ORDER BY domain, code");
                for (int i = 0; i < result.RowCount; i++)
                {
                    object[] row = result.Rows[i];
                    string domain = Convert.ToString(row[0], CultureInfo.InvariantCulture);
                    string code = Convert.ToString(row[1], CultureInfo.InvariantCulture);
                    string label = row[2] == null ? string.Empty : Convert.ToString(row[2], CultureInfo.InvariantCulture);
                    if (string.IsNullOrEmpty(domain))
                    {
                        continue;
                    }

                    List<ChoiceOption> options;
                    if (!_lookupOptionCache.TryGetValue(domain, out options))
                    {
                        options = new List<ChoiceOption>();
                        _lookupOptionCache.Add(domain, options);
                    }
                    options.Add(new ChoiceOption(code, string.IsNullOrEmpty(label) ? code : label));
                }
            }
            catch
            {
                // Older or incomplete test databases may not have a lookup table; text fields remain usable.
            }
        }

        private bool TryGetFieldChoiceOptions(
            SqliteColumnInfo column,
            out List<ChoiceOption> options,
            out ForeignKeyReference reference)
        {
            options = null;
            reference = null;

            if (SchemaFieldChoices.TryGetForeignKey(_selectedObjectName, column.Name, out reference))
            {
                options = GetReferenceOptions(reference);
                return options.Count > 0;
            }

            string domain;
            if (SchemaFieldChoices.TryGetLookupDomain(_selectedObjectName, column.Name, out domain))
            {
                EnsureChoiceCaches();
                if (_lookupOptionCache.TryGetValue(domain, out options) && options.Count > 0)
                {
                    return true;
                }
            }

            options = null;
            reference = null;
            return false;
        }

        private List<ChoiceOption> GetReferenceOptions(ForeignKeyReference reference)
        {
            string key = reference.TableName + "." + reference.ValueColumn + "." + reference.LabelColumn;
            List<ChoiceOption> options;
            if (_referenceOptionCache.TryGetValue(key, out options))
            {
                return options;
            }

            options = new List<ChoiceOption>();
            _referenceOptionCache[key] = options;
            if (_db == null)
            {
                return options;
            }

            try
            {
                string sql = "SELECT " +
                             SqliteDatabase.QuoteIdentifier(reference.ValueColumn) + ", " +
                             SqliteDatabase.QuoteIdentifier(reference.LabelColumn) +
                             " FROM " + SqliteDatabase.QuoteIdentifier(reference.TableName) +
                             " ORDER BY " + SqliteDatabase.QuoteIdentifier(reference.ValueColumn);
                SqliteQueryResult result = _db.Query(sql);
                for (int i = 0; i < result.RowCount; i++)
                {
                    object[] row = result.Rows[i];
                    string value = row[0] == null ? string.Empty : Convert.ToString(row[0], CultureInfo.InvariantCulture);
                    string label = row[1] == null ? string.Empty : Convert.ToString(row[1], CultureInfo.InvariantCulture);
                    options.Add(new ChoiceOption(value, string.IsNullOrEmpty(label) ? value : label));
                }
            }
            catch
            {
                options.Clear();
            }
            return options;
        }

        private string GetLookupText(string domain, string code)
        {
            if (string.IsNullOrEmpty(domain))
            {
                return code ?? string.Empty;
            }
            EnsureChoiceCaches();
            List<ChoiceOption> options;
            if (_lookupOptionCache.TryGetValue(domain, out options))
            {
                for (int i = 0; i < options.Count; i++)
                {
                    if (string.Equals(options[i].Value, code, StringComparison.OrdinalIgnoreCase))
                    {
                        return options[i].Text;
                    }
                }
            }
            return code ?? string.Empty;
        }

        /// <summary>
        /// Draws a lookup/reference dropdown for the field. Returns false when the field has no
        /// configured choices; DrawField then falls back to the normal text control.
        /// </summary>
        private bool TryDrawFieldChoiceControl(
            SqliteColumnInfo column,
            FieldBuffer buffer,
            bool editable,
            bool isNull,
            out string newText)
        {
            newText = buffer.Text ?? string.Empty;

            List<ChoiceOption> options;
            ForeignKeyReference reference;
            if (!TryGetFieldChoiceOptions(column, out options, out reference))
            {
                return false;
            }

            string current = buffer.Text ?? string.Empty;
            int selectedIndex = FindOptionIndex(options, current);
            List<ChoiceOption> display = options;
            string[] labels;
            bool hasFallback = selectedIndex < 0;
            if (hasFallback)
            {
                labels = new string[options.Count + 1];
                labels[0] = string.IsNullOrEmpty(current) ? "（空字符串）" : "（未登记）" + current;
                for (int i = 0; i < options.Count; i++)
                {
                    labels[i + 1] = FormatChoiceLabel(options[i]);
                }
                selectedIndex = 0;
            }
            else
            {
                labels = new string[options.Count];
                for (int i = 0; i < options.Count; i++)
                {
                    labels[i] = FormatChoiceLabel(options[i]);
                }
            }

            EditorGUI.BeginDisabledGroup(!editable || isNull);
            int newIndex = EditorGUILayout.Popup(selectedIndex, labels, GUILayout.ExpandWidth(true));
            EditorGUI.EndDisabledGroup();

            if (newIndex >= 0)
            {
                if (hasFallback)
                {
                    if (newIndex > 0)
                    {
                        newText = display[newIndex - 1].Value;
                    }
                }
                else if (newIndex < display.Count)
                {
                    newText = display[newIndex].Value;
                }
            }

            if (reference != null)
            {
                EditorGUI.BeginDisabledGroup(isNull || string.IsNullOrEmpty(current));
                if (GUILayout.Button(new GUIContent("→", "打开引用的记录"), GUILayout.Width(24f)))
                {
                    OpenReferenceRecord(reference, current);
                }
                EditorGUI.EndDisabledGroup();
            }

            return true;
        }

        private static int FindOptionIndex(List<ChoiceOption> options, string value)
        {
            for (int i = 0; i < options.Count; i++)
            {
                if (string.Equals(options[i].Value, value, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static string FormatChoiceLabel(ChoiceOption option)
        {
            if (string.IsNullOrEmpty(option.Text) || string.Equals(option.Text, option.Value, StringComparison.Ordinal))
            {
                return option.Value;
            }
            return option.Text + "（" + option.Value + "）";
        }

        private void OpenReferenceRecord(ForeignKeyReference reference, string value)
        {
            if (reference == null || string.IsNullOrEmpty(value))
            {
                return;
            }
            var filters = new List<ColumnFilter>
            {
                new ColumnFilter(reference.ValueColumn, value),
            };
            if (OpenTableWithFilters(reference.TableName, filters))
            {
                SetMessage("已打开 " + reference.TableName + "（" +
                           SchemaDisplayNames.FieldLabel(reference.ValueColumn) + " = " + value + "）",
                    MessageType.Info);
            }
        }
    }
}
