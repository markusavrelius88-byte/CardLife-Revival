using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Formatters.Binary;
using HarmonyLib;
using SQL;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Networking.NetworkSystem;

namespace CardLife.Revival
{
    /// <summary>
    /// Данные мира для гостя с другой машины.
    ///
    /// Офлайн-клиент сам читает из своей OffLineDB два вида данных (Requests.Offline.Client):
    ///   OfflineLoadTerrainInBoundingBoxRequest — изменённые ячейки ландшафта (таблица terrain);
    ///   OfflineLoadStructuresInCellRequest     — постройки в ячейке (таблица buildings).
    /// В онлайне те же интерфейсы реализовывали HTTP-запросы к сервису сохранений
    /// (Requests.ClientSaving.LoadTerrainInBoundingBoxRequest / LoadStructuresInCellRequest).
    /// У гостя локальной базы хоста нет, поэтому оба запроса уходят по уже открытому
    /// UNet-соединению к серверу хоста:
    ///   1101 (клиент → сервер) StringMessage "id|T|gameId|minX|maxX|minY|maxY|minZ|maxZ|minMod|maxMod"
    ///                                    или "id|S|gameId|cellId" — только числа;
    ///   1102 (сервер → клиент) ChunkMessage: части сериализованного результата.
    /// Сервер выполняет тот же SELECT, что и оригинальный клиентский запрос, своим SQLiteAsync.
    /// Ответ разбирает оригинальный OnComplete(IDataReader) — формат данных не меняется.
    /// </summary>
    internal static class WorldDataProxy
    {
        public const short RequestMsgType = 1101;
        public const short ChunkMsgType = 1102;
        private const int ChunkSize = 16000;      // NetworkWriter.WriteBytesAndSize: длина ushort
        private const int ChunksPerFrame = 8;

        private const string TerrainType = "Requests.Offline.Client.OfflineLoadTerrainInBoundingBoxRequest";
        private const string StructuresType = "Requests.Offline.Client.OfflineLoadStructuresInCellRequest";

        // Те же запросы, что в оригинальных классах (DoRequest).
        private const string TerrainQuery = "SELECT selectedCells.cellId, binaryData, size, version, modifications FROM (SELECT cellId, gameId FROM terrain WHERE gameId={0} AND posX>={1} AND posX<={2} AND posY>={3} AND posY<={4} AND posZ>={5} AND posZ<={6} AND modifications>={7} AND modifications<{8}) selectedCells LEFT JOIN terrain t ON t.cellId = selectedCells.cellId AND t.gameId = selectedCells.gameId";
        private const string StructuresQuery = "SELECT structureId, itemHashId, resourcesUsedHashId, placedByPublicID, outlineData, outlineDataSize, exclusionZoneId FROM buildings WHERE gameId={0} AND cellId={1}";

        public static bool Enabled => Lan.Enabled && Lan.IsJoining && Plugin.LanRemoteWorldData.Value;

        // ---------------- клиент ----------------

        private sealed class PendingRequest
        {
            public object Instance;
            public string Payload;
            public bool Sent;
            public float SentAt;
            public MemoryStream Buffer;
            public int NextIndex;
        }

        private static readonly Dictionary<int, PendingRequest> Pending = new Dictionary<int, PendingRequest>();
        private static int _nextId = 1;
        private static NetworkClient _client;

        public static void ApplyClient(Harmony h)
        {
            if (!Enabled) return;
            Patches.Prefix(h, TerrainType, "DoRequest", typeof(WorldDataProxy), nameof(TerrainDoRequestPrefix));
            Patches.Prefix(h, StructuresType, "DoRequest", typeof(WorldDataProxy), nameof(StructuresDoRequestPrefix));
            Plugin.Log.LogInfo("LAN client: world data (terrain, structures) is read from the host");
        }

        /// <summary>Из конструктора ClientConnectionUNet.</summary>
        public static void OnClientCreated(NetworkClient client)
        {
            if (!Enabled) return;
            _client = client;
            foreach (var p in Pending.Values) { p.Sent = false; p.Buffer = null; p.NextIndex = 0; }
            client.RegisterHandler(ChunkMsgType, OnChunk);
        }

        private static bool TerrainDoRequestPrefix(object __instance)
        {
            var d = Traverse.Create(__instance).Field("_dependency");
            string payload = string.Join("|", new[]
            {
                "T",
                Num(d.Field("GameId").GetValue()),
                Num(d.Field("MinX").GetValue()), Num(d.Field("MaxX").GetValue()),
                Num(d.Field("MinY").GetValue()), Num(d.Field("MaxY").GetValue()),
                Num(d.Field("MinZ").GetValue()), Num(d.Field("MaxZ").GetValue()),
                Num(d.Field("MinModifications").GetValue()), Num(d.Field("MaxModifications").GetValue()),
            });
            Enqueue(__instance, payload);
            return false;
        }

        private static bool StructuresDoRequestPrefix(object __instance)
        {
            var d = Traverse.Create(__instance).Field("_dependency");
            Enqueue(__instance, "S|" + Num(d.Field("GameId").GetValue()) + "|" + Num(d.Field("CellId").GetValue()));
            return false;
        }

        private static string Num(object v) => Convert.ToInt64(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);

        private static void Enqueue(object instance, string payload)
        {
            int id = _nextId++;
            Pending[id] = new PendingRequest { Instance = instance, Payload = id.ToString(CultureInfo.InvariantCulture) + "|" + payload };
            TrySend(Pending[id]);
        }

        private static void TrySend(PendingRequest p)
        {
            if (p.Sent || _client == null || !_client.isConnected) return;
            if (_client.Send(RequestMsgType, new StringMessage(p.Payload)))
            {
                p.Sent = true;
                p.SentAt = Time.realtimeSinceStartup;
            }
        }

        /// <summary>Из Plugin.Update (клиент): отправить то, что накопилось до подключения.</summary>
        public static void TickClient()
        {
            if (!Enabled || Pending.Count == 0) return;
            foreach (var p in Pending.Values)
            {
                if (!p.Sent) TrySend(p);
                else if (Time.realtimeSinceStartup - p.SentAt > 30f)
                {
                    Plugin.Log.LogWarning("LAN client: world data request timed out, resending: " + p.Payload);
                    p.Sent = false; p.Buffer = null; p.NextIndex = 0;
                    TrySend(p);
                }
            }
        }

        private static void OnChunk(NetworkMessage msg)
        {
            var chunk = msg.ReadMessage<ChunkMessage>();
            if (!Pending.TryGetValue(chunk.RequestId, out var p)) return;
            if (chunk.Index != p.NextIndex)
            {
                Plugin.Log.LogWarning($"LAN client: world data chunk {chunk.Index} out of order (expected {p.NextIndex})");
                return;
            }
            if (p.Buffer == null) p.Buffer = new MemoryStream();
            p.Buffer.Write(chunk.Data, 0, chunk.Data.Length);
            p.NextIndex++;
            if (p.NextIndex < chunk.Total) return;

            Pending.Remove(chunk.RequestId);
            p.Buffer.Position = 0;
            object[] result;
            try { result = (object[])new BinaryFormatter().Deserialize(p.Buffer); }
            catch (Exception e) { Fail(p, e); return; }

            if (result[0] is string error) { Fail(p, new Exception("host: " + error)); return; }
            var rows = (List<object[]>)result[1];
            if (Plugin.DebugLog.Value)
                Plugin.Log.LogInfo($"LAN client: world data {p.Payload} -> {rows?.Count ?? 0} rows, {p.Buffer.Length} bytes");
            var onComplete = AccessTools.Method(p.Instance.GetType(), "OnComplete", new[] { typeof(IDataReader) });
            try { onComplete.Invoke(p.Instance, new object[] { new RowsReader(rows) }); }
            catch (TargetInvocationException e) { Fail(p, e.InnerException ?? e); }
        }

        private static void Fail(PendingRequest p, Exception e)
        {
            Plugin.Log.LogError("LAN client: world data request failed: " + p.Payload + ": " + e.Message);
            AccessTools.Method(p.Instance.GetType(), "OnError", new[] { typeof(Exception) })?.Invoke(p.Instance, new object[] { e });
        }

        // ---------------- сервер ----------------

        private static ISQL _serverSql;
        private static readonly Queue<KeyValuePair<NetworkConnection, ChunkMessage>> Outgoing = new Queue<KeyValuePair<NetworkConnection, ChunkMessage>>();

        public static void ApplyServer(Harmony h)
        {
            var ctor = AccessTools.Constructor(AccessTools.TypeByName("SQL.SQLite.SQLiteAsync"), new[] { typeof(string) });
            if (ctor == null) { Plugin.Log.LogError("SQLiteAsync(string) not found: remote world data disabled"); return; }
            h.Patch(ctor, postfix: new HarmonyMethod(typeof(WorldDataProxy), nameof(SqlCtorPostfix)));
        }

        // MainGameServer: _sqlCaller = new SQLiteAsync(SQLiteUtility.GetOfflineDataDbPath(...))
        private static void SqlCtorPostfix(ISQL __instance, string connectionString)
        {
            if (connectionString != null && connectionString.Contains("/OffLineDB_")) _serverSql = __instance;
        }

        /// <summary>После NetworkServer.Listen.</summary>
        public static void RegisterServerHandler() => NetworkServer.RegisterHandler(RequestMsgType, OnRequest);

        private static void OnRequest(NetworkMessage msg)
        {
            var conn = msg.conn;
            string payload = msg.ReadMessage<StringMessage>().value ?? "";
            string[] f = payload.Split('|');
            int reqId = 0;
            try
            {
                reqId = int.Parse(f[0], CultureInfo.InvariantCulture);
                if (LanServer.PlayerIdMap == null || !LanServer.PlayerIdMap.TryGetPlayerId(conn.connectionId, out _))
                    throw new InvalidOperationException("unknown connection");
                if (_serverSql == null) throw new InvalidOperationException("server database is not open");

                long[] n = new long[f.Length - 2];
                for (int i = 0; i < n.Length; i++) n[i] = long.Parse(f[i + 2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                string query;
                if (f[1] == "T" && n.Length == 9)
                    query = string.Format(CultureInfo.InvariantCulture, TerrainQuery, n[0], n[1], n[2], n[3], n[4], n[5], n[6], n[7], n[8]);
                else if (f[1] == "S" && n.Length == 2)
                    query = string.Format(CultureInfo.InvariantCulture, StructuresQuery, n[0], n[1]);
                else throw new FormatException("bad request");

                int id = reqId;
                _serverSql.ExecuteLoadQuery(query,
                    reader => Reply(conn, id, null, ReadRows(reader)),
                    e => Reply(conn, id, e.Message, null));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"LAN server: world data request '{payload}' from connection {conn.connectionId}: {e.Message}");
                Reply(conn, reqId, e.Message, null);
            }
        }

        private static List<object[]> ReadRows(IDataReader reader)
        {
            var rows = new List<object[]>();
            while (reader.Read())
            {
                var row = new object[reader.FieldCount];
                for (int i = 0; i < row.Length; i++) row[i] = reader.IsDBNull(i) ? DBNull.Value : reader.GetValue(i);
                rows.Add(row);
            }
            return rows;
        }

        private static void Reply(NetworkConnection conn, int reqId, string error, List<object[]> rows)
        {
            byte[] data;
            using (var ms = new MemoryStream())
            {
                new BinaryFormatter().Serialize(ms, new object[] { error, rows });
                data = ms.ToArray();
            }
            int total = Math.Max(1, (data.Length + ChunkSize - 1) / ChunkSize);
            for (int i = 0; i < total; i++)
            {
                int len = Math.Min(ChunkSize, data.Length - i * ChunkSize);
                var part = new byte[Math.Max(0, len)];
                if (len > 0) Buffer.BlockCopy(data, i * ChunkSize, part, 0, len);
                Outgoing.Enqueue(new KeyValuePair<NetworkConnection, ChunkMessage>(conn,
                    new ChunkMessage { RequestId = reqId, Index = i, Total = total, Data = part }));
            }
        }

        /// <summary>Из Plugin.Update (сервер): ограничиваем отправку, чтобы не переполнить очередь UNet.</summary>
        public static void TickServer()
        {
            for (int i = 0; i < ChunksPerFrame && Outgoing.Count > 0; i++)
            {
                var item = Outgoing.Dequeue();
                if (item.Key == null || !item.Key.isConnected) continue;
                item.Key.SendByChannel(ChunkMsgType, item.Value, 0); // канал 0: ReliableFragmented
            }
        }

        // ---------------- общее ----------------

        internal sealed class ChunkMessage : MessageBase
        {
            public int RequestId, Index, Total;
            public byte[] Data;

            public override void Serialize(NetworkWriter writer)
            {
                writer.Write(RequestId); writer.Write(Index); writer.Write(Total);
                writer.WriteBytesAndSize(Data, Data.Length);
            }

            public override void Deserialize(NetworkReader reader)
            {
                RequestId = reader.ReadInt32(); Index = reader.ReadInt32(); Total = reader.ReadInt32();
                Data = reader.ReadBytesAndSize() ?? new byte[0];
            }
        }

        /// <summary>IDataReader по готовым строкам: ровно то, что вызывают оригинальные OnComplete.</summary>
        private sealed class RowsReader : IDataReader
        {
            private readonly List<object[]> _rows;
            private int _pos = -1;

            public RowsReader(List<object[]> rows) { _rows = rows ?? new List<object[]>(); }

            private object[] Row => _rows[_pos];
            public bool Read() => ++_pos < _rows.Count;
            public int FieldCount => _rows.Count > 0 ? _rows[0].Length : 0;
            public object GetValue(int i) => Row[i];
            public bool IsDBNull(int i) => Row[i] == null || Row[i] is DBNull;
            public long GetInt64(int i) => Convert.ToInt64(Row[i], CultureInfo.InvariantCulture);
            public int GetInt32(int i) => Convert.ToInt32(Row[i], CultureInfo.InvariantCulture);
            public short GetInt16(int i) => Convert.ToInt16(Row[i], CultureInfo.InvariantCulture);
            public byte GetByte(int i) => Convert.ToByte(Row[i], CultureInfo.InvariantCulture);
            public bool GetBoolean(int i) => Convert.ToBoolean(Row[i], CultureInfo.InvariantCulture);
            public float GetFloat(int i) => Convert.ToSingle(Row[i], CultureInfo.InvariantCulture);
            public double GetDouble(int i) => Convert.ToDouble(Row[i], CultureInfo.InvariantCulture);
            public decimal GetDecimal(int i) => Convert.ToDecimal(Row[i], CultureInfo.InvariantCulture);
            public string GetString(int i) => Row[i] as string ?? Convert.ToString(Row[i], CultureInfo.InvariantCulture);
            public object this[int i] => Row[i];

            public long GetBytes(int i, long fieldOffset, byte[] buffer, int bufferoffset, int length)
            {
                var src = (byte[])Row[i];
                if (buffer == null) return src.Length;
                int n = (int)Math.Max(0, Math.Min(length, src.Length - fieldOffset));
                Buffer.BlockCopy(src, (int)fieldOffset, buffer, bufferoffset, n);
                return n;
            }

            public int GetValues(object[] values)
            {
                int n = Math.Min(values.Length, Row.Length);
                Array.Copy(Row, values, n);
                return n;
            }

            public void Close() { }
            public void Dispose() { }
            public bool IsClosed => false;
            public int Depth => 0;
            public int RecordsAffected => -1;
            public bool NextResult() => false;

            public object this[string name] => throw new NotSupportedException();
            public int GetOrdinal(string name) => throw new NotSupportedException();
            public string GetName(int i) => throw new NotSupportedException();
            public string GetDataTypeName(int i) => throw new NotSupportedException();
            public Type GetFieldType(int i) => Row[i]?.GetType() ?? typeof(object);
            public DataTable GetSchemaTable() => throw new NotSupportedException();
            public char GetChar(int i) => Convert.ToChar(Row[i], CultureInfo.InvariantCulture);
            public long GetChars(int i, long fieldoffset, char[] buffer, int bufferoffset, int length) => throw new NotSupportedException();
            public Guid GetGuid(int i) => new Guid(GetString(i));
            public DateTime GetDateTime(int i) => Convert.ToDateTime(Row[i], CultureInfo.InvariantCulture);
            public IDataReader GetData(int i) => throw new NotSupportedException();
        }
    }
}
