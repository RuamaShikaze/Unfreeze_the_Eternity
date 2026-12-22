using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unfreeze.Eternity.CardDatabase;

namespace CardDatabase.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;
        private static string _dbPath;

        private static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            string workspace = FindWorkspace();
            string sourceDb = Path.Combine(workspace, "卡牌库", "test.db");
            if (!File.Exists(sourceDb))
            {
                Console.WriteLine("FAIL: 找不到源库 " + sourceDb);
                return 2;
            }

            string tempDir = Path.Combine(workspace, "Tools", "CardDatabase.Tests", ".tmp",
                "carddb-tests-" + Guid.NewGuid().ToString("N"));
            string tempRoot = Path.Combine(workspace, "Tools", "CardDatabase.Tests", ".tmp");
            Directory.CreateDirectory(tempDir);
            _dbPath = Path.Combine(tempDir, "test.db");
            File.Copy(sourceDb, _dbPath);

            try
            {
                Run("OpenAndSchema", TestOpenAndSchema);
                Run("QueryValues", TestQueryValues);
                Run("CrudSingleKey", TestCrudSingleKey);
                Run("CrudCompositeKey", TestCrudCompositeKey);
                Run("AutoIncrementDefaultsAndNull", TestAutoIncrementDefaultsAndNull);
                Run("ReadOnlyConnection", TestReadOnlyConnection);
                Run("ConstraintAndForeignKeys", TestConstraintAndForeignKeys);
                Run("InvalidInputs", TestInvalidInputs);
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
                try
                {
                    if (Directory.Exists(tempRoot) && Directory.GetFileSystemEntries(tempRoot).Length == 0)
                    {
                        Directory.Delete(tempRoot, true);
                    }
                }
                catch { }
            }

            Console.WriteLine();
            Console.WriteLine("PASSED=" + _passed + " FAILED=" + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static string FindWorkspace()
        {
            var starts = new List<string> { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string start in starts)
            {
                DirectoryInfo dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "卡牌库", "test.db")))
                    {
                        return dir.FullName;
                    }
                    dir = dir.Parent;
                }
            }
            throw new InvalidOperationException("无法从当前目录定位工作区（需要 卡牌库/test.db）。");
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("PASS " + name);
            }
            catch (Exception exception)
            {
                _failed++;
                Console.WriteLine("FAIL " + name + ": " + exception.Message);
            }
        }

        private static void True(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }

        private static void Equal(object expected, object actual, string message)
        {
            if (!Equals(expected, actual))
            {
                throw new Exception(message + " expected <" + Format(expected) + "> but got <" + Format(actual) + ">");
            }
        }

        private static string Format(object value)
        {
            if (value == null) return "NULL";
            if (value is byte[]) return "byte[" + ((byte[])value).Length + "]";
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static void TestOpenAndSchema()
        {
            using (SqliteDatabase db = SqliteDatabase.Open(_dbPath))
            {
                True(db.IsOpen, "database should be open");
                True(!db.IsReadOnly, "database should be writable");
                True(SqliteDatabase.LibraryVersion.StartsWith("3."), "SQLite version should start with 3.");
                Console.WriteLine("  SQLite " + SqliteDatabase.LibraryVersion + " at " + db.Path);

                IReadOnlyList<SqliteObjectInfo> objects = db.GetObjects();
                bool hasActions = false;
                bool hasView = false;
                foreach (SqliteObjectInfo info in objects)
                {
                    True(!info.Name.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase), "internal tables must be excluded: " + info.Name);
                    if (info.Name == "actions" && info.IsTable) hasActions = true;
                    if (info.Name == "v_actions_overview" && info.IsView) hasView = true;
                }
                True(hasActions, "actions table should be listed");
                True(hasView, "v_actions_overview view should be listed");
                True(objects.Count == 16, "expected 16 tables+views, got " + objects.Count);

                foreach (SqliteObjectInfo info in objects)
                {
                    IReadOnlyList<SqliteColumnInfo> objectColumns = db.GetColumns(info.Name);
                    for (int i = 0; i < objectColumns.Count; i++)
                    {
                        string columnName = objectColumns[i].Name;
                        True(SchemaDisplayNames.FieldLabel(columnName) != columnName,
                            "missing Chinese display label for " + info.Name + "." + columnName);
                    }
                }
                Equal("行动 ID（action_id）", SchemaDisplayNames.FieldLabel("action_id"),
                    "Chinese field label format");
                Equal("future_unknown_field", SchemaDisplayNames.FieldLabel("future_unknown_field"),
                    "unknown field fallback");

                string domain;
                True(SchemaFieldChoices.TryGetLookupDomain("category", out domain) &&
                     domain == "action_category", "category lookup domain");
                True(!SchemaFieldChoices.TryGetLookupDomain("future_unknown_field", out domain),
                    "unknown lookup domain");
                SqliteQueryResult categoryLookup = db.Query(
                    "SELECT COUNT(*) FROM lookup_values WHERE domain = 'action_category'");
                Equal(8L, categoryLookup.GetValue(0, 0), "action category lookup count");
                SqliteQueryResult actionsSchema = db.Query(
                    "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'actions'");
                string actionsSql = Convert.ToString(actionsSchema.GetValue(0, 0), CultureInfo.InvariantCulture);
                True(actionsSql.Contains("'status'") && actionsSql.Contains("'quest'")
                        && actionsSql.Contains("'story'") && actionsSql.Contains("'special'")
                        && actionsSql.Contains("'assist'"),
                    "actions.category check allows the new classification labels");
                ForeignKeyReference reference;
                True(SchemaFieldChoices.TryGetForeignKey("action_effects", "action_id", out reference) &&
                     reference.TableName == "actions", "action foreign key");
                True(!SchemaFieldChoices.TryGetForeignKey("actions", "action_id", out reference),
                    "primary key must remain a plain field");

                IReadOnlyList<SqliteColumnInfo> columns = db.GetColumns("actions");
                Equal(28, columns.Count, "actions column count");
                SqliteColumnInfo pk = columns[0];
                True(pk.Name == "action_id", "first column should be action_id");
                True(pk.IsPrimaryKey, "action_id should be primary key");
                SqliteColumnInfo cost = FindColumn(columns, "base_cost");
                True(cost.DeclaredType == "REAL", "base_cost should be REAL, got " + cost.DeclaredType);
                True(FindColumn(columns, "name_zh").Name == "name_zh", "name_zh column should exist");
                True(FindColumn(columns, "name_en").Name == "name_en", "name_en column should exist");
                True(FindColumn(columns, "rarity").Name == "rarity", "rarity column should exist");

                IReadOnlyList<SqliteColumnInfo> viewColumns = db.GetColumns("v_actions_overview");
                True(viewColumns.Count > 10, "view should expose its columns");
                foreach (SqliteColumnInfo column in viewColumns)
                {
                    True(!column.IsPrimaryKey, "view columns must not have primary keys");
                }

                Equal(56L, db.Query("SELECT COUNT(*) FROM actions").GetValue(0, 0), "actions count");
            }
        }

        private static void TestQueryValues()
        {
            using (SqliteDatabase db = SqliteDatabase.Open(_dbPath))
            {
                SqliteQueryResult result = db.Query(
                    "SELECT action_id, name_zh, name_en, rarity, category, base_cost, range, exhaust, notes " +
                    "FROM actions WHERE action_id = ?", "01001");
                Equal(1, result.RowCount, "row count for 01001");
                Equal("01001", result.GetValue(0, "action_id"), "action_id");
                Equal("打击", result.GetValue(0, "name_zh"), "name_zh");
                Equal("Strike", result.GetValue(0, "name_en"), "name_en");
                Equal("common", result.GetValue(0, "rarity"), "rarity");
                Equal("attack", result.GetValue(0, "category"), "category");
                True(Math.Abs(Convert.ToDouble(result.GetValue(0, "base_cost"), CultureInfo.InvariantCulture) - 15.0) < 0.0001,
                    "base_cost should be 15");
                Equal(1L, result.GetValue(0, "range"), "range should be integer 1");
                Equal(0L, result.GetValue(0, "exhaust"), "exhaust should be integer 0");

                SqliteQueryResult chinese = db.Query("SELECT action_id FROM actions WHERE name_zh = ?", "稻纹");
                Equal(1, chinese.RowCount, "Chinese parameter search");
                Equal("01013", chinese.GetValue(0, 0), "Chinese search result");

                SqliteQueryResult empty = db.Query("SELECT name_zh FROM actions WHERE name_zh = ?", "不存在的行动");
                Equal(0, empty.RowCount, "no rows expected");
            }
        }

        private static void TestCrudSingleKey()
        {
            using (SqliteDatabase db = SqliteDatabase.Open(_dbPath))
            {
                var values = new Dictionary<string, object>
                {
                    { "keyword_id", "test_keyword" },
                    { "name_zh", "测试关键词" },
                    { "keyword_type", "keyword" },
                    { "description", "这是一条测试记录。" },
                    { "source", "inferred" },
                };
                int inserted = db.Insert("keywords", values);
                Equal(1, inserted, "insert changes");

                SqliteQueryResult afterInsert = db.Query(
                    "SELECT name_zh, description FROM keywords WHERE keyword_id = ?", "test_keyword");
                Equal(1, afterInsert.RowCount, "inserted row count");
                Equal("测试关键词", afterInsert.GetValue(0, "name_zh"), "inserted Chinese text");

                int updated = db.Update(
                    "keywords",
                    new Dictionary<string, object> { { "description", "已更新描述" }, { "source", "rule" } },
                    new Dictionary<string, object> { { "keyword_id", "test_keyword" } });
                Equal(1, updated, "update changes");
                Equal("已更新描述", db.Query(
                    "SELECT description FROM keywords WHERE keyword_id = ?", "test_keyword").GetValue(0, 0), "updated value");

                int deleted = db.Delete("keywords", new Dictionary<string, object> { { "keyword_id", "test_keyword" } });
                Equal(1, deleted, "delete changes");
                Equal(0L, db.Query("SELECT COUNT(*) FROM keywords WHERE keyword_id = ?", "test_keyword").GetValue(0, 0), "deleted row count");
            }
        }

        private static void TestCrudCompositeKey()
        {
            using (SqliteDatabase db = SqliteDatabase.Open(_dbPath))
            {
                db.Insert("lookup_values", new Dictionary<string, object>
                {
                    { "domain", "test_domain" },
                    { "code", "code_a" },
                    { "label_zh", "标签A" },
                    { "description", "原始描述" },
                });
                int updated = db.Update(
                    "lookup_values",
                    new Dictionary<string, object> { { "label_zh", "标签B" } },
                    new Dictionary<string, object> { { "domain", "test_domain" }, { "code", "code_a" } });
                Equal(1, updated, "composite update");
                SqliteQueryResult result = db.Query(
                    "SELECT label_zh FROM lookup_values WHERE domain = ? AND code = ?", "test_domain", "code_a");
                Equal("标签B", result.GetValue(0, 0), "composite updated value");
                int deleted = db.Delete("lookup_values", new Dictionary<string, object>
                {
                    { "domain", "test_domain" }, { "code", "code_a" },
                });
                Equal(1, deleted, "composite delete");
            }
        }

        private static void TestAutoIncrementDefaultsAndNull()
        {
            using (SqliteDatabase db = SqliteDatabase.Open(_dbPath))
            {
                int inserted = db.Insert("open_items", new Dictionary<string, object>
                {
                    { "target_type", "global" },
                    { "field_name", "test_field" },
                    { "issue", "测试问题" },
                    { "how_to_fill", "测试补法" },
                    { "priority", "low" },
                });
                Equal(1, inserted, "insert open item");
                long id = db.LastInsertRowId;
                True(id > 0, "auto-increment item_id should be > 0");

                SqliteQueryResult result = db.Query(
                    "SELECT item_id, status, target_id, current_value FROM open_items WHERE item_id = ?", id);
                Equal(1, result.RowCount, "inserted open item row");
                Equal(id, result.GetValue(0, "item_id"), "auto-increment id");
                Equal("open", result.GetValue(0, "status"), "default status");
                True(result.GetValue(0, "target_id") == null, "target_id should be NULL");
                True(result.GetValue(0, "current_value") == null, "current_value should be NULL");

                db.Update("open_items", new Dictionary<string, object> { { "target_id", null } },
                    new Dictionary<string, object> { { "item_id", id } });
                db.Update("open_items", new Dictionary<string, object> { { "target_id", "null-test" } },
                    new Dictionary<string, object> { { "item_id", id } });
                Equal("null-test", db.Query("SELECT target_id FROM open_items WHERE item_id = ?", id).GetValue(0, 0), "set non-null text");
                db.Update("open_items", new Dictionary<string, object> { { "target_id", DBNull.Value } },
                    new Dictionary<string, object> { { "item_id", id } });
                True(db.Query("SELECT target_id FROM open_items WHERE item_id = ?", id).GetValue(0, 0) == null, "set NULL via DBNull");

                int deleted = db.Delete("open_items", new Dictionary<string, object> { { "item_id", id } });
                Equal(1, deleted, "delete open item");
            }
        }

        private static void TestReadOnlyConnection()
        {
            string path = _dbPath;
            using (SqliteDatabase db = SqliteDatabase.Open(path, true))
            {
                True(db.IsReadOnly, "should be read-only");
                Equal(56L, db.Query("SELECT COUNT(*) FROM actions").GetValue(0, 0), "read-only count still works");
                bool threw = false;
                try
                {
                    db.Insert("keywords", new Dictionary<string, object>
                    {
                        { "keyword_id", "readonly_test" }, { "name_zh", "只读" },
                        { "keyword_type", "keyword" }, { "description", "x" }, { "source", "inferred" },
                    });
                }
                catch (InvalidOperationException)
                {
                    threw = true;
                }
                True(threw, "write should be rejected in read-only mode");
            }
        }

        private static void TestConstraintAndForeignKeys()
        {
            using (SqliteDatabase db = SqliteDatabase.Open(_dbPath))
            {
                bool duplicateThrew = false;
                try
                {
                    db.Insert("keywords", new Dictionary<string, object>
                    {
                        { "keyword_id", "exhaust" }, { "name_zh", "重复" },
                        { "keyword_type", "keyword" }, { "description", "重复" }, { "source", "inferred" },
                    });
                }
                catch (SqliteException exception)
                {
                    duplicateThrew = true;
                    True(exception.ResultCode != 0, "constraint error should carry a SQLite result code");
                }
                True(duplicateThrew, "duplicate primary key should fail");

                bool foreignKeyThrew = false;
                try
                {
                    db.Insert("action_effects", new Dictionary<string, object>
                    {
                        { "action_id", "missing_action" }, { "seq", 999L },
                        { "timing", "resolve" }, { "effect_type", "damage_single" },
                        { "source", "card_text" },
                    });
                }
                catch (SqliteException)
                {
                    foreignKeyThrew = true;
                }
                True(foreignKeyThrew, "foreign key violation should fail (PRAGMA foreign_keys=ON)");
            }
        }

        private static void TestInvalidInputs()
        {
            using (SqliteDatabase db = SqliteDatabase.Open(_dbPath))
            {
                bool updateThrew = false;
                try
                {
                    db.Update("actions", new Dictionary<string, object>(), new Dictionary<string, object> { { "action_id", "01001" } });
                }
                catch (ArgumentException)
                {
                    updateThrew = true;
                }
                True(updateThrew, "empty update values should be rejected");

                bool parameterThrew = false;
                try
                {
                    db.Query("SELECT * FROM actions WHERE action_id = ?");
                }
                catch (ArgumentException)
                {
                    parameterThrew = true;
                }
                True(parameterThrew, "parameter count mismatch should be rejected");

                bool multiThrew = false;
                try
                {
                    db.Query("SELECT 1; SELECT 2");
                }
                catch (NotSupportedException)
                {
                    multiThrew = true;
                }
                True(multiThrew, "multiple statements should be rejected");

                bool missingTableThrew = false;
                try
                {
                    db.GetColumns("no_such_table");
                }
                catch (ArgumentException)
                {
                    missingTableThrew = true;
                }
                True(missingTableThrew, "missing table should be rejected");

                Equal("weird\"name", SqliteDatabase.QuoteIdentifier("weird\"name").Trim('"').Replace("\"\"", "\""), "identifier quoting");
            }
        }

        private static SqliteColumnInfo FindColumn(IReadOnlyList<SqliteColumnInfo> columns, string name)
        {
            foreach (SqliteColumnInfo column in columns)
            {
                if (column.Name == name) return column;
            }
            throw new Exception("Column not found: " + name);
        }
    }
}
