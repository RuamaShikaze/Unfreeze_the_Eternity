using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unfreeze.Eternity.EnemyDatabase;

namespace EnemyDatabase.Tests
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
            string sourceDb = Path.Combine(workspace, "敌人库", "test.db");
            if (!File.Exists(sourceDb))
            {
                Console.WriteLine("FAIL: 找不到源库 " + sourceDb);
                return 2;
            }

            string tempDir = Path.Combine(workspace, "Tools", "EnemyDatabase.Tests", ".tmp",
                "enemydb-tests-" + Guid.NewGuid().ToString("N"));
            string tempRoot = Path.Combine(workspace, "Tools", "EnemyDatabase.Tests", ".tmp");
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
                    if (File.Exists(Path.Combine(dir.FullName, "敌人库", "test.db")))
                    {
                        return dir.FullName;
                    }
                    dir = dir.Parent;
                }
            }
            throw new InvalidOperationException("无法从当前目录定位工作区（需要 敌人库/test.db）。");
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
                bool hasEnemies = false;
                bool hasView = false;
                int tableCount = 0;
                int viewCount = 0;
                foreach (SqliteObjectInfo info in objects)
                {
                    True(!info.Name.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase),
                        "internal tables must be excluded: " + info.Name);
                    if (info.IsTable) tableCount++;
                    if (info.IsView) viewCount++;
                    if (info.Name == "enemies" && info.IsTable) hasEnemies = true;
                    if (info.Name == "v_enemies_overview" && info.IsView) hasView = true;
                }
                True(hasEnemies, "enemies table should be listed");
                True(hasView, "v_enemies_overview view should be listed");
                Equal(9, tableCount, "expected 9 user tables, got " + tableCount);
                Equal(6, viewCount, "expected 6 views, got " + viewCount);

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
                Equal("敌人 ID（enemy_id）", SchemaDisplayNames.FieldLabel("enemy_id"),
                    "Chinese field label format");
                Equal("future_unknown_field", SchemaDisplayNames.FieldLabel("future_unknown_field"),
                    "unknown field fallback");

                string domain;
                True(SchemaFieldChoices.TryGetLookupDomain("enemies", "tier", out domain) &&
                     domain == "tier", "tier lookup domain");
                True(SchemaFieldChoices.TryGetLookupDomain("open_items", "priority", out domain) &&
                     domain == "open_item_priority", "open_items priority is a lookup");
                True(!SchemaFieldChoices.TryGetLookupDomain("enemy_ai_rules", "priority", out domain),
                    "AI rule priority must stay a plain integer");
                True(!SchemaFieldChoices.TryGetLookupDomain("enemies", "future_unknown_field", out domain),
                    "unknown lookup domain");
                ForeignKeyReference reference;
                True(SchemaFieldChoices.TryGetForeignKey("enemy_ai_rules", "enemy_id", out reference) &&
                     reference.TableName == "enemies", "enemy foreign key");
                True(!SchemaFieldChoices.TryGetForeignKey("enemies", "enemy_id", out reference),
                    "primary key must remain a plain field");

                IReadOnlyList<SqliteColumnInfo> columns = db.GetColumns("enemies");
                Equal(16, columns.Count, "enemies column count");
                SqliteColumnInfo pk = columns[0];
                True(pk.Name == "enemy_id", "first column should be enemy_id");
                True(pk.IsPrimaryKey, "enemy_id should be primary key");
                True(FindColumn(columns, "max_hp").DeclaredType == "INTEGER", "max_hp should be INTEGER");
                True(FindColumn(columns, "aggro_distance").Name == "aggro_distance", "aggro_distance should exist");
                True(FindColumn(columns, "ai_mode").Name == "ai_mode", "ai_mode should exist");
                True(FindColumn(columns, "targeting_rule").Name == "targeting_rule", "targeting_rule should exist");

                IReadOnlyList<SqliteColumnInfo> viewColumns = db.GetColumns("v_enemies_overview");
                True(viewColumns.Count > 10, "view should expose its columns");
                foreach (SqliteColumnInfo column in viewColumns)
                {
                    True(!column.IsPrimaryKey, "view columns must not have primary keys");
                }

                Equal(5L, db.Query("SELECT COUNT(*) FROM enemies").GetValue(0, 0), "enemies count");
            }
        }

        private static void TestQueryValues()
        {
            using (SqliteDatabase db = SqliteDatabase.Open(_dbPath))
            {
                SqliteQueryResult result = db.Query(
                    "SELECT enemy_id, name, tier, max_hp, speed, aggro_distance, move_budget, ai_mode, " +
                    "targeting_rule FROM enemies WHERE enemy_id = ?", "0101");
                Equal(1, result.RowCount, "row count for 0101");
                Equal("0101", result.GetValue(0, "enemy_id"), "enemy_id");
                Equal("蚀时巡卫", result.GetValue(0, "name"), "name");
                Equal("normal", result.GetValue(0, "tier"), "tier");
                Equal(28L, result.GetValue(0, "max_hp"), "max_hp");
                Equal(6L, result.GetValue(0, "speed"), "speed");
                Equal(4L, result.GetValue(0, "aggro_distance"), "aggro_distance");
                Equal(3L, result.GetValue(0, "move_budget"), "move_budget");
                Equal("weighted_random", result.GetValue(0, "ai_mode"), "ai_mode");
                Equal("taunt_first_then_nearest", result.GetValue(0, "targeting_rule"), "targeting_rule");

                SqliteQueryResult chinese = db.Query("SELECT enemy_id FROM enemies WHERE name = ?", "空棺守望者");
                Equal(1, chinese.RowCount, "Chinese parameter search");
                Equal("0105", chinese.GetValue(0, 0), "Chinese search result");

                SqliteQueryResult empty = db.Query("SELECT name FROM enemies WHERE name = ?", "不存在的敌人");
                Equal(0, empty.RowCount, "no rows expected");
            }
        }

        private static void TestCrudSingleKey()
        {
            using (SqliteDatabase db = SqliteDatabase.Open(_dbPath))
            {
                var values = new Dictionary<string, object>
                {
                    { "mechanic_id", "test_mechanic" },
                    { "name", "测试机制" },
                    { "summary", "测试摘要" },
                    { "details", "测试详情" },
                    { "source", "inferred" },
                };
                int inserted = db.Insert("mechanics", values);
                Equal(1, inserted, "insert changes");

                SqliteQueryResult afterInsert = db.Query(
                    "SELECT name, details FROM mechanics WHERE mechanic_id = ?", "test_mechanic");
                Equal(1, afterInsert.RowCount, "inserted row count");
                Equal("测试机制", afterInsert.GetValue(0, "name"), "inserted Chinese text");

                int updated = db.Update(
                    "mechanics",
                    new Dictionary<string, object> { { "details", "已更新详情" }, { "source", "rule" } },
                    new Dictionary<string, object> { { "mechanic_id", "test_mechanic" } });
                Equal(1, updated, "update changes");
                Equal("已更新详情", db.Query(
                    "SELECT details FROM mechanics WHERE mechanic_id = ?", "test_mechanic").GetValue(0, 0),
                    "updated value");

                int deleted = db.Delete("mechanics", new Dictionary<string, object>
                {
                    { "mechanic_id", "test_mechanic" },
                });
                Equal(1, deleted, "delete changes");
                Equal(0L, db.Query("SELECT COUNT(*) FROM mechanics WHERE mechanic_id = ?", "test_mechanic")
                    .GetValue(0, 0), "deleted row count");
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
                Equal("null-test", db.Query("SELECT target_id FROM open_items WHERE item_id = ?", id)
                    .GetValue(0, 0), "set non-null text");
                db.Update("open_items", new Dictionary<string, object> { { "target_id", DBNull.Value } },
                    new Dictionary<string, object> { { "item_id", id } });
                True(db.Query("SELECT target_id FROM open_items WHERE item_id = ?", id).GetValue(0, 0) == null,
                    "set NULL via DBNull");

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
                Equal(5L, db.Query("SELECT COUNT(*) FROM enemies").GetValue(0, 0), "read-only count still works");
                bool threw = false;
                try
                {
                    db.Insert("mechanics", new Dictionary<string, object>
                    {
                        { "mechanic_id", "readonly_test" },
                        { "name", "只读" },
                        { "summary", "x" },
                        { "details", "x" },
                        { "source", "inferred" },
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
                    db.Insert("mechanics", new Dictionary<string, object>
                    {
                        { "mechanic_id", "enemy_attack_region" },
                        { "name", "重复" },
                        { "summary", "重复" },
                        { "details", "重复" },
                        { "source", "inferred" },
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
                    db.Insert("enemy_ai_rules", new Dictionary<string, object>
                    {
                        { "enemy_id", "missing_enemy" },
                        { "intent_id", "xun_wei_slash" },
                        { "priority", 0L },
                        { "weight", 1.0 },
                        { "condition", "always" },
                        { "source", "inferred" },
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
                    db.Update("enemies", new Dictionary<string, object>(),
                        new Dictionary<string, object> { { "enemy_id", "0101" } });
                }
                catch (ArgumentException)
                {
                    updateThrew = true;
                }
                True(updateThrew, "empty update values should be rejected");

                bool parameterThrew = false;
                try
                {
                    db.Query("SELECT * FROM enemies WHERE enemy_id = ?");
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

                Equal("weird\"name",
                    SqliteDatabase.QuoteIdentifier("weird\"name").Trim('"').Replace("\"\"", "\""),
                    "identifier quoting");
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
