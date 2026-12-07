using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using HarmonyLib;
using Multiplayer.NetworkImplementation;
using NetworkFramework.Shared;
using OfflineSinglePlayer;
using Requests.Server;
using Svelto.ServiceLayer;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Networking.NetworkSystem;
using User.Server;

namespace CardLife.Revival
{
    /// <summary>
    /// Серверная часть LAN (CardlifeGameServer.exe -offline). Офлайн-транспорт UNet в игре
    /// однопользовательский. Исправляем ровно те места, где это зашито
    /// (docs/ARCHITECTURE.md §4, docs/NOTES.md):
    ///  1. ServerConnectionUNet.StartServer: HostTopology(maxDefaultConnections = 1), порт 5055;
    ///  2. NetworkServerEventListenerUNet.OnMessageReceived: отправитель всегда playerId 0;
    ///  3. NetworkEventDispatcherServerUNet.RaiseEvent*: всё уходит только игроку 0, targetIds игнорируются;
    ///  4. PlayerConnectedCallbackUNet.OnSpawnPlayer: персонаж создаётся для последнего подключившегося;
    ///  5. RemoteCharacterInstantiationUNet: photonViewId всегда 1 (= connectionId первого клиента);
    ///  6. OfflineValidatePlayerRequestServer: всем выдаётся личность хоста из файла data.
    /// Для одного игрока поведение совпадает с оригиналом: connectionId 1 → playerId 0.
    /// </summary>
    internal static class LanServer
    {
        internal static IPlayerIdMap<int> PlayerIdMap;

        /// <summary>connectionId клиента, для которого сейчас создаётся персонаж (Awake идёт внутри Instantiate).</summary>
        internal static int SpawningConnectionId = 1;

        private static readonly Dictionary<uint, int> OwnerByNetId = new Dictionary<uint, int>();

        private static readonly AccessTools.FieldRef<NetworkServerEventListenerUNet, Dictionary<byte, Action<int, object>>> ListenerHandlers =
            AccessTools.FieldRefAccess<NetworkServerEventListenerUNet, Dictionary<byte, Action<int, object>>>("_eventHandlerFunctions");
        private static readonly AccessTools.FieldRef<NetworkServerEventListenerUNet, BinaryFormatter> ListenerFormatter =
            AccessTools.FieldRefAccess<NetworkServerEventListenerUNet, BinaryFormatter>("_binForm");
        private static readonly AccessTools.FieldRef<NetworkEventDispatcherServerUNet, BinaryFormatter> DispatcherFormatter =
            AccessTools.FieldRefAccess<NetworkEventDispatcherServerUNet, BinaryFormatter>("_binaryFormatter");

        private static readonly byte[] EmptyContent = new byte[0];
        private static int _droppedSends;

        public static void Apply(Harmony h)
        {
            const string ns = "Multiplayer.NetworkImplementation.";
            Patches.Prefix(h, ns + "ServerConnectionUNet", "StartServer", typeof(LanServer), nameof(StartServerPrefix));

            var dispatcherCtor = AccessTools.Constructor(typeof(NetworkEventDispatcherServerUNet), new[] { typeof(IPlayerIdMap<int>) });
            h.Patch(dispatcherCtor, postfix: new HarmonyMethod(typeof(LanServer), nameof(CaptureMapPostfix)));
            Patches.Prefix(h, ns + "NetworkEventDispatcherServerUNet", "RaiseEventOthers", typeof(LanServer), nameof(RaiseEventOthersPrefix));
            Patches.Prefix(h, ns + "NetworkEventDispatcherServerUNet", "RaiseEventOnClient", typeof(LanServer), nameof(RaiseEventOnClientPrefix));

            Patches.Prefix(h, ns + "NetworkServerEventListenerUNet", "OnMessageReceived", typeof(LanServer), nameof(OnMessageReceivedPrefix));

            Patches.Prefix(h, ns + "PlayerConnectedCallbackUNet", "OnSpawnPlayer", typeof(LanServer), nameof(OnSpawnPlayerPrefix));
            Patches.Postfix(h, ns + "PlayerConnectedCallbackUNet", "OnPlayerConnectedInternal", typeof(LanServer), nameof(OnPlayerConnectedPostfix));
            Patches.Postfix(h, ns + "PlayerConnectedCallbackUNet", "OnPlayerDisconnectedInternal", typeof(LanServer), nameof(OnPlayerDisconnectedPostfix));

            Patches.Prefix(h, "Requests.Server.OfflineValidatePlayerRequestServer", "Execute", typeof(LanServer), nameof(ValidatePrefix));
            WorldDataProxy.ApplyServer(h);
        }

        // 1. Порт и число подключений
        private static bool StartServerPrefix(ServerConnectionUNet __instance)
        {
            var cc = new ConnectionConfig();
            cc.AddChannel(QosType.ReliableFragmented);
            cc.AddChannel(QosType.UnreliableFragmented);
            bool listening = false;
            if (NetworkServer.Configure(new HostTopology(cc, Lan.MaxPlayers)))
            {
                listening = NetworkServer.Listen(Lan.Port);
                if (listening)
                {
                    NetworkServer.dontListen = true; // как в оригинале
                    WorldDataProxy.RegisterServerHandler();
                    Plugin.Log.LogInfo($"LAN server listening on UDP {Lan.Port} (all interfaces), max {Lan.MaxPlayers} players");
                }
                else Plugin.Log.LogError($"LAN server: cannot listen on port {Lan.Port}");
            }
            else Plugin.Log.LogError("LAN server: NetworkServer.Configure failed");
            Traverse.Create(__instance).Field("_listening").SetValue(listening);
            return false;
        }

        private static void CaptureMapPostfix(IPlayerIdMap<int> playerIdMap) => PlayerIdMap = playerIdMap;

        // 2. Отправитель сообщения — игрок этого соединения
        private static bool OnMessageReceivedPrefix(NetworkServerEventListenerUNet __instance, NetworkMessage netMessage)
        {
            var message = netMessage.ReadMessage<NetworkMessageUNet>();
            if (!ListenerHandlers(__instance).TryGetValue(message.eventCode, out var handler) || handler == null)
            {
                Plugin.Log.LogWarning("LAN server: no handler for message " + message.eventCode);
                return false;
            }
            int connId = netMessage.conn.connectionId;
            if (PlayerIdMap == null || !PlayerIdMap.TryGetPlayerId(connId, out int playerId))
            {
                Plugin.Log.LogWarning($"LAN server: message {message.eventCode} from unknown connection {connId} dropped");
                return false;
            }
            object content;
            using (var ms = new MemoryStream(message.content, 0, message.content.Length, writable: false))
                content = ListenerFormatter(__instance).Deserialize(ms);
            handler(playerId, content);
            return false;
        }

        // 3. Адресная рассылка
        private static bool RaiseEventOthersPrefix(NetworkEventDispatcherServerUNet __instance, byte eventCode, object content)
        {
            var msg = BuildMessage(__instance, eventCode, content);
            foreach (var conn in NetworkServer.connections)
                if (conn != null) conn.Send(NetworkMessageUNet.MESSAGE_ID, msg);
            return false;
        }

        private static bool RaiseEventOnClientPrefix(NetworkEventDispatcherServerUNet __instance, byte eventCode, object content, int[] targetIds)
        {
            var msg = BuildMessage(__instance, eventCode, content);
            if (targetIds == null) return false;
            foreach (int connId in targetIds)
            {
                var conn = FindConnection(connId);
                if (conn != null) conn.Send(NetworkMessageUNet.MESSAGE_ID, msg);
                else if (_droppedSends++ % 100 == 0)
                    Plugin.Log.LogWarning($"LAN server: no connection {connId} for message {eventCode} (x{_droppedSends})");
            }
            return false;
        }

        private static NetworkMessageUNet BuildMessage(NetworkEventDispatcherServerUNet dispatcher, byte eventCode, object content)
        {
            var msg = new NetworkMessageUNet { eventCode = eventCode, content = EmptyContent };
            if (content != null)
            {
                using (var ms = new MemoryStream())
                {
                    DispatcherFormatter(dispatcher).Serialize(ms, content);
                    msg.content = ms.ToArray();
                }
            }
            return msg;
        }

        private static NetworkConnection FindConnection(int connId)
        {
            var conns = NetworkServer.connections;
            return connId >= 0 && connId < conns.Count ? conns[connId] : null;
        }

        // 4–5. Персонаж для нужного соединения, владелец сообщается клиентам
        private static bool OnSpawnPlayerPrefix(object __instance, int playerid, ref SerialisedVector3 pos)
        {
            if (PlayerIdMap == null || !PlayerIdMap.TryGetPlayer(playerid, out int connId))
            {
                Plugin.Log.LogWarning($"LAN server: spawn for unknown player {playerid}, using original code");
                return true;
            }
            var conn = FindConnection(connId);
            if (conn == null)
            {
                Plugin.Log.LogWarning($"LAN server: spawn for player {playerid}: connection {connId} is gone");
                return false;
            }
            var prefab = Traverse.Create(__instance).Field("_playerGO").GetValue<GameObject>();
            Plugin.Log.LogInfo($"LAN server: spawning player {playerid} (connection {connId}) at {pos.vec}");
            GameObject player;
            SpawningConnectionId = connId;
            try { player = UnityEngine.Object.Instantiate(prefab, pos.vec, Quaternion.identity); }
            finally { SpawningConnectionId = 1; }
            NetworkServer.AddPlayerForConnection(conn, player, 0);
            var identity = player.GetComponent<NetworkIdentity>();
            if (identity != null) OwnerByNetId[identity.netId.Value] = connId;
            else Plugin.Log.LogWarning("LAN server: player object has no NetworkIdentity");
            BroadcastOwnerMap();
            return false;
        }

        private static void OnPlayerConnectedPostfix() => BroadcastOwnerMap();

        private static void OnPlayerDisconnectedPostfix(NetworkMessage netMessage)
        {
            int connId = netMessage.conn.connectionId;
            foreach (var netId in OwnerByNetId.Where(p => p.Value == connId).Select(p => p.Key).ToList())
                OwnerByNetId.Remove(netId);
            try
            {
                // Как в Photon (autoCleanUp): объекты ушедшего игрока удаляются у всех.
                NetworkServer.DestroyPlayersForConnection(netMessage.conn);
            }
            catch (Exception e) { Plugin.Log.LogWarning("LAN server: DestroyPlayersForConnection: " + e.Message); }
            BroadcastOwnerMap();
        }

        /// <summary>Каждому клиенту: "me=&lt;его connectionId&gt;;&lt;netId&gt;=&lt;connectionId владельца&gt;;..."</summary>
        private static void BroadcastOwnerMap()
        {
            string owners = string.Join(";", OwnerByNetId.Select(p => p.Key + "=" + p.Value).ToArray());
            foreach (var conn in NetworkServer.connections)
            {
                if (conn == null) continue;
                conn.Send(Lan.OwnerMapMsgType, new StringMessage("me=" + conn.connectionId + (owners.Length > 0 ? ";" + owners : "")));
            }
        }

        // 6. Гость получает собственную личность (publicId из своего клиента)
        private static bool ValidatePrefix(object __instance)
        {
            try
            {
                var t = Traverse.Create(__instance);
                object dependency = t.Field("_dependency").GetValue();
                var dep = Traverse.Create(dependency);
                string publicId = dep.Field("PublicId").GetValue<string>();
                string token = dep.Field("Token").GetValue<string>();
                int sender = dep.Property("senderPlayerId").GetValue<int>();

                var store = new OfflineDataStore();
                store.Load();
                string hostId = store.GetLastLoggedInPlayerId();

                if (!TryParseGuid(publicId, out var guest) || hostId == null ||
                    string.Equals(publicId, hostId, StringComparison.OrdinalIgnoreCase))
                    return true; // хост: оригинальная логика

                string name = token != null && token.StartsWith(Lan.NameTokenPrefix) ? token.Substring(Lan.NameTokenPrefix.Length) : "";
                if (string.IsNullOrEmpty(name)) name = "Guest-" + guest.ToString().Substring(0, 4);

                var answer = new VerificationAnswer
                {
                    senderPlayerId = sender,
                    publicId = guest,
                    token = "",
                    displayName = name,
                    userFlags = UserFlags.None,
                    purchases = Purchases.game,
                };
                Plugin.Log.LogInfo($"LAN server: guest validated: '{name}' {guest} as player {sender}");
                t.Field("_answer").GetValue<IServiceAnswer<VerificationAnswer>>()?.succeed?.Invoke(answer);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("LAN server: guest validation failed, using original code: " + e);
                return true;
            }
        }

        private static bool TryParseGuid(string s, out Guid g)
        {
            g = Guid.Empty;
            if (string.IsNullOrEmpty(s)) return false;
            try { g = new Guid(s); return g != Guid.Empty; }
            catch (FormatException) { return false; }
        }
    }
}
