using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Game.Persistence
{
    internal static class RunSaveStore
    {
        private const string Library = "sqlite3";
        private const int Version = 1;
        private const int Ok = 0;
        private const int Row = 100;
        private const int Done = 101;
        private const int ReadOnly = 0x00000001;
        private const int ReadWrite = 0x00000002;
        private const int Create = 0x00000004;
        private static readonly IntPtr Transient = new IntPtr(-1);

        private static string DatabasePath =>
            Path.Combine(Application.persistentDataPath, "arena_run.db");

        public static void Save(RunSnapshot snapshot)
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            using var db = new Database(DatabasePath, ReadWrite | Create);
            db.Execute("CREATE TABLE IF NOT EXISTS run_save ("
                + "slot INTEGER PRIMARY KEY CHECK (slot = 1), "
                + "version INTEGER NOT NULL, run_id TEXT NOT NULL, payload TEXT NOT NULL);");

            // 单条语句替换整个对局，背包和地面数据属于同一个提交。
            IntPtr statement = db.Prepare(
                "INSERT INTO run_save (slot, version, run_id, payload) VALUES (1, ?1, ?2, ?3) "
                + "ON CONFLICT(slot) DO UPDATE SET version=excluded.version, "
                + "run_id=excluded.run_id, payload=excluded.payload;");
            try
            {
                db.Require(sqlite3_bind_int(statement, 1, Version), Ok, "绑定存档版本");
                BindText(db, statement, 2, snapshot.runId);
                BindText(db, statement, 3, JsonUtility.ToJson(snapshot));
                db.Require(sqlite3_step(statement), Done, "提交单局存档");
            }
            finally
            {
                sqlite3_finalize(statement);
            }
        }

        public static RunSnapshot Load()
        {
            string path = DatabasePath;
            if (!File.Exists(path))
                return null;

            using var db = new Database(path, ReadOnly);
            IntPtr statement = db.Prepare("SELECT version, run_id, payload FROM run_save WHERE slot = 1;");
            try
            {
                int result = sqlite3_step(statement);
                if (result == Done)
                    return null;

                db.Require(result, Row, "读取单局存档");
                if (sqlite3_column_int(statement, 0) != Version)
                    throw new InvalidDataException("对局存档版本与当前客户端不兼容。");

                var runId = ColumnText(statement, 1);
                var snapshot = JsonUtility.FromJson<RunSnapshot>(ColumnText(statement, 2));
                if (snapshot == null || string.IsNullOrEmpty(runId) || snapshot.runId != runId ||
                    string.IsNullOrEmpty(snapshot.sceneName) || snapshot.player.slots == null ||
                    snapshot.wave == null || snapshot.wave.enemies == null ||
                    snapshot.supply == null || snapshot.supply.pickups == null)
                {
                    throw new InvalidDataException("对局存档的快照数据不完整。");
                }

                return snapshot;
            }
            finally
            {
                sqlite3_finalize(statement);
            }
        }

        public static void Clear(string runId)
        {
            string path = DatabasePath;
            if (!File.Exists(path))
                return;

            using var db = new Database(path, ReadWrite);
            IntPtr statement = db.Prepare("DELETE FROM run_save WHERE slot = 1 AND run_id = ?1;");
            try
            {
                BindText(db, statement, 1, runId);
                db.Require(sqlite3_step(statement), Done, "结束已保存的对局");
            }
            finally
            {
                sqlite3_finalize(statement);
            }
        }

        private static void BindText(Database db, IntPtr statement, int index, string text)
        {
            byte[] bytes = Utf8(text);
            db.Require(sqlite3_bind_text(statement, index, bytes, bytes.Length - 1, Transient),
                Ok, "绑定存档文本");
        }

        private static string ColumnText(IntPtr statement, int column) =>
            Marshal.PtrToStringUTF8(sqlite3_column_text(statement, column));

        private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text + "\0");

        private sealed class Database : IDisposable
        {
            private IntPtr handle;

            public Database(string path, int flags)
            {
                int result = sqlite3_open_v2(Utf8(path), out handle, flags, IntPtr.Zero);
                try
                {
                    Require(result, Ok, "打开单局数据库");
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public void Execute(string sql)
            {
                Require(sqlite3_exec(handle, Utf8(sql), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero),
                    Ok, "初始化存档表");
            }

            public IntPtr Prepare(string sql)
            {
                Require(sqlite3_prepare_v2(handle, Utf8(sql), -1, out var statement, IntPtr.Zero),
                    Ok, "准备存档语句");
                return statement;
            }

            public void Require(int actual, int expected, string operation)
            {
                if (actual == expected)
                    return;

                string message = handle == IntPtr.Zero
                    ? ""
                    : Marshal.PtrToStringUTF8(sqlite3_errmsg(handle));
                throw new IOException($"{operation}失败，SQLite {actual}。{message}");
            }

            public void Dispose()
            {
                if (handle == IntPtr.Zero)
                    return;

                sqlite3_close(handle);
                handle = IntPtr.Zero;
            }
        }

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_close(IntPtr db);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_errmsg(IntPtr db);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr context, IntPtr error);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int length, out IntPtr statement, IntPtr tail);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_bind_int(IntPtr statement, int index, int value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_bind_text(IntPtr statement, int index, byte[] value, int length, IntPtr destructor);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_step(IntPtr statement);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_column_int(IntPtr statement, int column);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_column_text(IntPtr statement, int column);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_finalize(IntPtr statement);
    }
}