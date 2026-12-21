using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Unfreeze.Eternity.EnemyDatabase
{
    /// <summary>
    /// Small explicit SQLite wrapper used by the Enemy Database editor window.
    /// Every table/column identifier is quoted; values are always bound as parameters.
    /// </summary>
    public sealed class SqliteDatabase : IDisposable
    {
        private IntPtr _db;

        private SqliteDatabase(IntPtr db, string path, bool readOnly)
        {
            _db = db;
            Path = path;
            IsReadOnly = readOnly;
        }

        public string Path { get; private set; }

        public bool IsReadOnly { get; private set; }

        public bool IsOpen
        {
            get { return _db != IntPtr.Zero; }
        }

        public long LastInsertRowId
        {
            get
            {
                EnsureOpen();
                return SqliteNative.LastInsertRowId(_db);
            }
        }

        public static string LibraryVersion
        {
            get
            {
                IntPtr ptr = SqliteNative.LibVersion();
                return ptr == IntPtr.Zero ? string.Empty : Marshal.PtrToStringAnsi(ptr);
            }
        }

        public static int LibraryVersionNumber
        {
            get { return SqliteNative.LibVersionNumber(); }
        }

        public static SqliteDatabase Open(string path, bool readOnly = false)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("数据库路径不能为空。", "path");
            }

            string fullPath = System.IO.Path.GetFullPath(path);
            int flags = readOnly ? SqliteNative.SQLITE_OPEN_READONLY : SqliteNative.SQLITE_OPEN_READWRITE;
            flags |= SqliteNative.SQLITE_OPEN_FULLMUTEX;

            int initializeResult = SqliteNative.Initialize();
            if (initializeResult != SqliteNative.SQLITE_OK)
            {
                throw new SqliteException(initializeResult, "SQLite 初始化失败（" + initializeResult + "）。");
            }

            IntPtr db;
            int rc = SqliteNative.Open16(fullPath, out db);
            if (rc != SqliteNative.SQLITE_OK)
            {
                string message = db != IntPtr.Zero ? GetErrorMessage(db, rc) : "无法打开数据库：" + fullPath;
                if (db != IntPtr.Zero)
                {
                    SqliteNative.CloseV2(db);
                }
                throw new SqliteException(rc, message);
            }

            var database = new SqliteDatabase(db, fullPath, readOnly);
            try
            {
                SqliteNative.BusyTimeout(db, 5000);
                database.Execute("PRAGMA foreign_keys = ON");
                return database;
            }
            catch
            {
                database.Dispose();
                throw;
            }
        }

        public static string QuoteIdentifier(string identifier)
        {
            if (string.IsNullOrEmpty(identifier))
            {
                throw new ArgumentException("标识符不能为空。", "identifier");
            }
            return "\"" + identifier.Replace("\"", "\"\"") + "\"";
        }

        public IReadOnlyList<SqliteObjectInfo> GetObjects()
        {
            SqliteQueryResult result = Query(
                "SELECT type, name FROM sqlite_master " +
                "WHERE type IN ('table', 'view') AND name NOT LIKE 'sqlite_%' " +
                "ORDER BY CASE type WHEN 'table' THEN 0 ELSE 1 END, name COLLATE NOCASE");

            var objects = new List<SqliteObjectInfo>(result.RowCount);
            for (int i = 0; i < result.RowCount; i++)
            {
                object[] row = result.Rows[i];
                objects.Add(new SqliteObjectInfo(Convert.ToString(row[1], CultureInfo.InvariantCulture),
                    Convert.ToString(row[0], CultureInfo.InvariantCulture)));
            }
            return objects;
        }

        public IReadOnlyList<SqliteColumnInfo> GetColumns(string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName))
            {
                throw new ArgumentException("表或视图名不能为空。", "objectName");
            }

            SqliteQueryResult result = Query("PRAGMA table_xinfo(" + QuoteIdentifier(objectName) + ")");
            if (result.RowCount == 0)
            {
                throw new ArgumentException("表或视图不存在：" + objectName, "objectName");
            }

            var columns = new List<SqliteColumnInfo>(result.RowCount);
            for (int i = 0; i < result.RowCount; i++)
            {
                object[] row = result.Rows[i];
                var column = new SqliteColumnInfo
                {
                    Cid = Convert.ToInt32(row[0], CultureInfo.InvariantCulture),
                    Name = Convert.ToString(row[1], CultureInfo.InvariantCulture),
                    DeclaredType = row[2] == null ? string.Empty : Convert.ToString(row[2], CultureInfo.InvariantCulture),
                    NotNull = Convert.ToInt32(row[3], CultureInfo.InvariantCulture) != 0,
                    DefaultSql = row[4] == null ? null : Convert.ToString(row[4], CultureInfo.InvariantCulture),
                    PrimaryKeyIndex = Convert.ToInt32(row[5], CultureInfo.InvariantCulture),
                    Hidden = result.Columns.Count > 6 ? Convert.ToInt32(row[6], CultureInfo.InvariantCulture) : 0,
                };
                columns.Add(column);
            }

            columns.Sort(delegate(SqliteColumnInfo left, SqliteColumnInfo right)
            {
                return left.Cid.CompareTo(right.Cid);
            });
            return columns;
        }

        public SqliteQueryResult Query(string sql, params object[] parameters)
        {
            EnsureOpen();
            IntPtr statement = Prepare(sql);
            try
            {
                BindParameters(statement, parameters);
                var result = new SqliteQueryResult();

                int columnCount = SqliteNative.ColumnCount(statement);
                for (int i = 0; i < columnCount; i++)
                {
                    IntPtr namePtr = SqliteNative.ColumnName16(statement, i);
                    result.Columns.Add(namePtr == IntPtr.Zero ? string.Empty : Marshal.PtrToStringUni(namePtr));
                }

                int rc;
                while ((rc = SqliteNative.Step(statement)) == SqliteNative.SQLITE_ROW)
                {
                    object[] row = new object[columnCount];
                    for (int i = 0; i < columnCount; i++)
                    {
                        row[i] = ReadColumn(statement, i);
                    }
                    result.Rows.Add(row);
                }

                if (rc != SqliteNative.SQLITE_DONE)
                {
                    throw CreateException(rc);
                }
                return result;
            }
            finally
            {
                SqliteNative.Finalize(statement);
            }
        }

        public int Execute(string sql, params object[] parameters)
        {
            EnsureOpen();
            IntPtr statement = Prepare(sql);
            try
            {
                BindParameters(statement, parameters);
                int rc;
                while ((rc = SqliteNative.Step(statement)) == SqliteNative.SQLITE_ROW)
                {
                    // PRAGMA/EXPLAIN statements may produce rows; callers that need rows should use Query.
                }
                if (rc != SqliteNative.SQLITE_DONE)
                {
                    throw CreateException(rc);
                }
                return SqliteNative.Changes(_db);
            }
            finally
            {
                SqliteNative.Finalize(statement);
            }
        }

        public int Insert(string table, IReadOnlyDictionary<string, object> values)
        {
            EnsureWritable();
            if (values == null)
            {
                throw new ArgumentNullException("values");
            }

            var columns = new List<string>();
            var parameters = new List<object>();
            foreach (KeyValuePair<string, object> pair in values)
            {
                columns.Add(QuoteIdentifier(pair.Key));
                parameters.Add(pair.Value);
            }

            string sql;
            if (columns.Count == 0)
            {
                sql = "INSERT INTO " + QuoteIdentifier(table) + " DEFAULT VALUES";
            }
            else
            {
                sql = "INSERT INTO " + QuoteIdentifier(table) + " (" + string.Join(", ", columns.ToArray()) +
                      ") VALUES (" + BuildPlaceholders(columns.Count) + ")";
            }
            return Execute(sql, parameters.ToArray());
        }

        public int Update(
            string table,
            IReadOnlyDictionary<string, object> values,
            IReadOnlyDictionary<string, object> keys)
        {
            EnsureWritable();
            if (values == null || values.Count == 0)
            {
                throw new ArgumentException("至少需要一个要更新的字段。", "values");
            }
            if (keys == null || keys.Count == 0)
            {
                throw new ArgumentException("更新必须指定定位条件（主键）。", "keys");
            }

            var assignments = new List<string>();
            var parameters = new List<object>();
            foreach (KeyValuePair<string, object> pair in values)
            {
                assignments.Add(QuoteIdentifier(pair.Key) + " = ?");
                parameters.Add(pair.Value);
            }

            string where = BuildWhere(keys, parameters);
            string sql = "UPDATE " + QuoteIdentifier(table) + " SET " + string.Join(", ", assignments.ToArray()) +
                         " WHERE " + where;
            return Execute(sql, parameters.ToArray());
        }

        public int Delete(string table, IReadOnlyDictionary<string, object> keys)
        {
            EnsureWritable();
            if (keys == null || keys.Count == 0)
            {
                throw new ArgumentException("删除必须指定定位条件（主键）。", "keys");
            }

            var parameters = new List<object>();
            string where = BuildWhere(keys, parameters);
            string sql = "DELETE FROM " + QuoteIdentifier(table) + " WHERE " + where;
            return Execute(sql, parameters.ToArray());
        }

        public void Dispose()
        {
            if (_db != IntPtr.Zero)
            {
                SqliteNative.CloseV2(_db);
                _db = IntPtr.Zero;
            }
        }

        private static string BuildPlaceholders(int count)
        {
            if (count <= 0)
            {
                return string.Empty;
            }
            var builder = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                if (i > 0) builder.Append(", ");
                builder.Append('?');
            }
            return builder.ToString();
        }

        private static string BuildWhere(
            IReadOnlyDictionary<string, object> keys,
            List<object> parameters)
        {
            var builder = new StringBuilder();
            bool first = true;
            foreach (KeyValuePair<string, object> pair in keys)
            {
                if (!first)
                {
                    builder.Append(" AND ");
                }
                first = false;
                builder.Append(QuoteIdentifier(pair.Key));
                if (pair.Value == null || pair.Value == DBNull.Value)
                {
                    builder.Append(" IS NULL");
                }
                else
                {
                    builder.Append(" = ?");
                    parameters.Add(pair.Value);
                }
            }
            return builder.ToString();
        }

        private void EnsureOpen()
        {
            if (_db == IntPtr.Zero)
            {
                throw new ObjectDisposedException("SqliteDatabase");
            }
        }

        private void EnsureWritable()
        {
            EnsureOpen();
            if (IsReadOnly)
            {
                throw new InvalidOperationException("数据库以只读方式打开，不能写入。");
            }
        }

        private IntPtr Prepare(string sql)
        {
            if (string.IsNullOrWhiteSpace(sql))
            {
                throw new ArgumentException("SQL 不能为空。", "sql");
            }

            IntPtr statement;
            IntPtr tail;
            int rc = SqliteNative.Prepare16V2(_db, sql, -1, out statement, out tail);
            if (rc != SqliteNative.SQLITE_OK)
            {
                if (statement != IntPtr.Zero)
                {
                    SqliteNative.Finalize(statement);
                }
                throw CreateException(rc);
            }
            if (statement == IntPtr.Zero)
            {
                throw new ArgumentException("SQL 文本没有可执行语句。", "sql");
            }
            if (tail != IntPtr.Zero)
            {
                string remainder = Marshal.PtrToStringUni(tail);
                if (!string.IsNullOrWhiteSpace(remainder))
                {
                    SqliteNative.Finalize(statement);
                    throw new NotSupportedException(
                        "每次调用只支持一条 SQL 语句；剩余未解析内容：" + remainder.Trim());
                }
            }
            return statement;
        }

        private void BindParameters(IntPtr statement, object[] parameters)
        {
            if (parameters == null)
            {
                parameters = new object[0];
            }
            int expected = SqliteNative.BindParameterCount(statement);
            if (parameters.Length != expected)
            {
                throw new ArgumentException(
                    "SQL 参数个数不匹配：需要 " + expected + " 个，实际 " + parameters.Length + " 个。",
                    "parameters");
            }
            for (int i = 0; i < parameters.Length; i++)
            {
                BindParameter(statement, i + 1, parameters[i]);
            }
        }

        private void BindParameter(IntPtr statement, int index, object value)
        {
            int rc;
            if (value == null || value == DBNull.Value)
            {
                rc = SqliteNative.BindNull(statement, index);
            }
            else if (value is string)
            {
                rc = BindText(statement, index, (string)value);
            }
            else if (value is byte[])
            {
                byte[] bytes = (byte[])value;
                rc = SqliteNative.BindBlob(statement, index, bytes, bytes.Length, SqliteNative.SQLITE_TRANSIENT);
            }
            else if (value is bool)
            {
                rc = SqliteNative.BindInt64(statement, index, (bool)value ? 1L : 0L);
            }
            else if (value is long || value is int || value is short || value is sbyte ||
                     value is byte || value is ushort || value is uint)
            {
                rc = SqliteNative.BindInt64(statement, index, Convert.ToInt64(value, CultureInfo.InvariantCulture));
            }
            else if (value is double || value is float || value is decimal)
            {
                rc = SqliteNative.BindDouble(statement, index, Convert.ToDouble(value, CultureInfo.InvariantCulture));
            }
            else if (value is DateTime)
            {
                rc = BindText(statement, index, ((DateTime)value).ToString("o", CultureInfo.InvariantCulture));
            }
            else
            {
                rc = BindText(statement, index, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
            }

            if (rc != SqliteNative.SQLITE_OK)
            {
                throw CreateException(rc);
            }
        }

        private static int BindText(IntPtr statement, int index, string value)
        {
            return SqliteNative.BindText16(statement, index, value ?? string.Empty, -1, SqliteNative.SQLITE_TRANSIENT);
        }

        private static object ReadColumn(IntPtr statement, int index)
        {
            int type = SqliteNative.ColumnType(statement, index);
            switch (type)
            {
                case SqliteNative.SQLITE_INTEGER:
                    return SqliteNative.ColumnInt64(statement, index);
                case SqliteNative.SQLITE_FLOAT:
                    return SqliteNative.ColumnDouble(statement, index);
                case SqliteNative.SQLITE_TEXT:
                    IntPtr textPtr = SqliteNative.ColumnText16(statement, index);
                    return textPtr == IntPtr.Zero ? null : Marshal.PtrToStringUni(textPtr);
                case SqliteNative.SQLITE_BLOB:
                    int length = SqliteNative.ColumnBytes(statement, index);
                    byte[] blob = new byte[length];
                    if (length > 0)
                    {
                        IntPtr blobPtr = SqliteNative.ColumnBlob(statement, index);
                        if (blobPtr != IntPtr.Zero)
                        {
                            Marshal.Copy(blobPtr, blob, 0, length);
                        }
                    }
                    return blob;
                default:
                    return null;
            }
        }

        private SqliteException CreateException(int rc)
        {
            return new SqliteException(rc, GetErrorMessage(_db, rc));
        }

        private static string GetErrorMessage(IntPtr db, int rc)
        {
            if (db != IntPtr.Zero)
            {
                IntPtr messagePtr = SqliteNative.ErrMsg16(db);
                if (messagePtr != IntPtr.Zero)
                {
                    string message = Marshal.PtrToStringUni(messagePtr);
                    if (!string.IsNullOrEmpty(message))
                    {
                        return message;
                    }
                }
            }
            return "SQLite error " + rc.ToString(CultureInfo.InvariantCulture);
        }
    }
}
