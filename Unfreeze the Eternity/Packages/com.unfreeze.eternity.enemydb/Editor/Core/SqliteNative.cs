using System;
using System.Runtime.InteropServices;

namespace Unfreeze.Eternity.EnemyDatabase
{
    /// <summary>
    /// Minimal P/Invoke surface for the bundled SQLite 3 x64 Windows library.
    /// String APIs use SQLite's UTF-16 entry points so Chinese database paths and values work
    /// without depending on the process ANSI code page.
    /// </summary>
    internal static class SqliteNative
    {
        public const int SQLITE_OK = 0;
        public const int SQLITE_ROW = 100;
        public const int SQLITE_DONE = 101;

        public const int SQLITE_OPEN_READONLY = 0x00000001;
        public const int SQLITE_OPEN_READWRITE = 0x00000002;
        public const int SQLITE_OPEN_CREATE = 0x00000004;
        public const int SQLITE_OPEN_FULLMUTEX = 0x00010000;

        public const int SQLITE_INTEGER = 1;
        public const int SQLITE_FLOAT = 2;
        public const int SQLITE_TEXT = 3;
        public const int SQLITE_BLOB = 4;
        public const int SQLITE_NULL = 5;

        public static readonly IntPtr SQLITE_TRANSIENT = new IntPtr(-1);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_initialize")]
        internal static extern int Initialize();

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_open16")]
        internal static extern int Open16(
            [MarshalAs(UnmanagedType.LPWStr)] string filename,
            out IntPtr db);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_close_v2")]
        internal static extern int CloseV2(IntPtr db);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_errmsg16")]
        internal static extern IntPtr ErrMsg16(IntPtr db);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_prepare16_v2")]
        internal static extern int Prepare16V2(
            IntPtr db,
            [MarshalAs(UnmanagedType.LPWStr)] string sql,
            int nByte,
            out IntPtr statement,
            out IntPtr tail);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_finalize")]
        internal static extern int Finalize(IntPtr statement);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_step")]
        internal static extern int Step(IntPtr statement);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_bind_parameter_count")]
        internal static extern int BindParameterCount(IntPtr statement);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_bind_null")]
        internal static extern int BindNull(IntPtr statement, int index);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_bind_int64")]
        internal static extern int BindInt64(IntPtr statement, int index, long value);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_bind_double")]
        internal static extern int BindDouble(IntPtr statement, int index, double value);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_bind_text16")]
        internal static extern int BindText16(
            IntPtr statement,
            int index,
            [MarshalAs(UnmanagedType.LPWStr)] string value,
            int nBytes,
            IntPtr destructor);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_bind_blob")]
        internal static extern int BindBlob(
            IntPtr statement,
            int index,
            byte[] value,
            int nBytes,
            IntPtr destructor);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_count")]
        internal static extern int ColumnCount(IntPtr statement);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_name16")]
        internal static extern IntPtr ColumnName16(IntPtr statement, int index);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_type")]
        internal static extern int ColumnType(IntPtr statement, int index);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_int64")]
        internal static extern long ColumnInt64(IntPtr statement, int index);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_double")]
        internal static extern double ColumnDouble(IntPtr statement, int index);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_text16")]
        internal static extern IntPtr ColumnText16(IntPtr statement, int index);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_blob")]
        internal static extern IntPtr ColumnBlob(IntPtr statement, int index);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_bytes")]
        internal static extern int ColumnBytes(IntPtr statement, int index);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_changes")]
        internal static extern int Changes(IntPtr db);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_last_insert_rowid")]
        internal static extern long LastInsertRowId(IntPtr db);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_busy_timeout")]
        internal static extern int BusyTimeout(IntPtr db, int milliseconds);

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_libversion")]
        internal static extern IntPtr LibVersion();

        [DllImport("sqlite3", CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_libversion_number")]
        internal static extern int LibVersionNumber();
    }
}
