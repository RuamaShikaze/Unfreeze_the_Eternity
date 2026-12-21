using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.EnemyDatabase
{
    public sealed class SqliteException : Exception
    {
        public int ResultCode { get; private set; }

        public SqliteException(int resultCode, string message)
            : base(message)
        {
            ResultCode = resultCode;
        }
    }

    public sealed class SqliteObjectInfo
    {
        internal SqliteObjectInfo(string name, string type)
        {
            Name = name;
            Type = type;
        }

        public string Name { get; private set; }

        /// <summary>"table" or "view".</summary>
        public string Type { get; private set; }

        public bool IsView
        {
            get { return string.Equals(Type, "view", StringComparison.OrdinalIgnoreCase); }
        }

        public bool IsTable
        {
            get { return string.Equals(Type, "table", StringComparison.OrdinalIgnoreCase); }
        }
    }

    public sealed class SqliteColumnInfo
    {
        internal SqliteColumnInfo()
        {
        }

        public int Cid { get; internal set; }

        public string Name { get; internal set; }

        /// <summary>The declared type from PRAGMA table_xinfo (empty for untyped columns/views).</summary>
        public string DeclaredType { get; internal set; }

        public bool NotNull { get; internal set; }

        public string DefaultSql { get; internal set; }

        /// <summary>1-based position within the primary key; 0 when not part of the primary key.</summary>
        public int PrimaryKeyIndex { get; internal set; }

        /// <summary>PRAGMA table_xinfo hidden flag: 0 normal, 1 hidden, 2 generated virtual, 3 generated stored.</summary>
        public int Hidden { get; internal set; }

        public bool IsPrimaryKey
        {
            get { return PrimaryKeyIndex > 0; }
        }

        public bool IsHidden
        {
            get { return Hidden != 0; }
        }
    }

    public sealed class SqliteQueryResult
    {
        private readonly List<string> _columns = new List<string>();
        private readonly List<object[]> _rows = new List<object[]>();

        public IList<string> Columns
        {
            get { return _columns; }
        }

        public IList<object[]> Rows
        {
            get { return _rows; }
        }

        public int RowCount
        {
            get { return _rows.Count; }
        }

        public int GetColumnIndex(string name)
        {
            for (int i = 0; i < _columns.Count; i++)
            {
                if (string.Equals(_columns[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        public object GetValue(int rowIndex, int columnIndex)
        {
            if (rowIndex < 0 || rowIndex >= _rows.Count)
            {
                throw new ArgumentOutOfRangeException("rowIndex");
            }
            return _rows[rowIndex][columnIndex];
        }

        public object GetValue(int rowIndex, string columnName)
        {
            int index = GetColumnIndex(columnName);
            if (index < 0)
            {
                throw new ArgumentException("Column '" + columnName + "' does not exist in the result.", "columnName");
            }
            return GetValue(rowIndex, index);
        }
    }
}
