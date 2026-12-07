using System;
using System.Collections.Generic;
using System.Reflection;
using Game.EngineUtilities;
using HarmonyLib;
using Multiplayer.NetworkImplementation;
using OfflineSinglePlayer;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Networking.NetworkSystem;
using User.Server;

namespace CardLife.Revival
{
    /// <summary>
    /// Клиентская часть LAN и общий патч RemoteCharacterInstantiationUNet.
    ///  - ClientConnectionUNet.Connect: адрес хоста вместо зашитого "localhost:5055";
    ///  - режим присоединения: не запускать свой CardlifeGameServer.exe;
    ///  - SerializedUserInfo.securityToken: имя игрока (офлайн-токен игрой не используется);
    ///  - персонажи: владелец и "свой/чужой" по сообщению сервера OwnerMap, а не по photonViewId = 1;
    ///  - профиль (-revival-profile): своя личность в памяти, файл data не трогаем, мир читаем из
    ///    OffLineDB хоста (на той же машине).
    /// </summary>
    internal static class LanClient
    {
        private static NetworkClient _client;
        private static int _myConnId = -1;
        private static readonly Dictionary<uint, int> Owners = new Dictionary<uint, int>();
        private static readonly List<GameObject> Pending = new List<GameObject>();
        private static float _pendingSince = -1f;
        private static string _hostDataId;

        private static readonly MethodInfo RegisterRemoteObject =
            AccessTools.Method("Game.EngineUtilities.RemoteObjectInstantiatedFactory:RegisterPhontonObjectInstantiated");

        private static readonly AccessTools.FieldRef<ClientConnectionUNet, NetworkClient> ConnectionClient =
            AccessTools.FieldRefAccess<ClientConnectionUNet, NetworkClient>("_client");

        /// <summary>Общий для клиента и сервера патч появления персонажа.</summary>
        public static void ApplyShared(Harmony h)
        {
            Patches.Prefix(h, "Game.EngineUtilities.RemoteCharacterInstantiationUNet", "Awake", typeof(LanClient), nameof(CharacterAwakePrefix));
            CharacterOwnership.Apply(h);
        }

        public static void Apply(Harmony h)
        {
            var ctor = AccessTools.Constructor(typeof(ClientConnectionUNet), new[] { typeof(NetworkClient) });
            h.Patch(ctor, postfix: new HarmonyMethod(typeof(LanClient), nameof(ConnectionCtorPostfix)));
            Patches.Prefix(h, "Multiplayer.NetworkImplementation.ClientConnectionUNet", "Connect", typeof(LanClient), nameof(ConnectPrefix));

            var userInfoCtor = AccessTools.Constructor(AccessTools.TypeByName("User.SerializedUserInfo"),
                new[] { typeof(string), typeof(string), typeof(string), typeof(string) });
            if (userInfoCtor != null)
                h.Patch(userInfoCtor, prefix: new HarmonyMethod(typeof(LanClient), nameof(UserInfoPrefix)));
            else Plugin.Log.LogError("SerializedUserInfo constructor not found");

            TerrainGuard.Apply(h);
            WorldDataProxy.ApplyClient(h);

            if (Lan.IsJoining)
                Patches.Prefix(h, "FrontEnd.StartGameServerCommand", "Execute", typeof(LanClient), nameof(SkipServerStartPrefix));

            if (Lan.HasProfile)
            {
                Patches.Postfix(h, "OfflineSinglePlayer.OfflineDataStore", "Load", typeof(LanClient), nameof(ProfileLoadPostfix));
                Patches.Prefix(h, "OfflineSinglePlayer.OfflineDataStore", "Save", typeof(LanClient), nameof(ProfileSavePrefix));
            }
            if (Lan.IsJoining)
                Patches.Prefix(h, "SQL.SQLite.SQLiteUtility", "GetOfflineDataDbPath", typeof(LanClient), nameof(OfflineDbPathPrefix));
        }

        // --- соединение ---

        private static void ConnectionCtorPostfix(NetworkClient client)
        {
            _client = client;
            _myConnId = -1;
            Owners.Clear();
            Pending.Clear();
            client.RegisterHandler(Lan.OwnerMapMsgType, OnOwnerMap);
            WorldDataProxy.OnClientCreated(client);
        }

        private static bool ConnectPrefix(ClientConnectionUNet __instance)
        {
            string host = Lan.IsJoining ? Lan.JoinHost : "localhost";
            Plugin.Log.LogInfo($"LAN client: connecting to {host}:{Lan.Port}");
            ConnectionClient(__instance).Connect(host, Lan.Port);
            return false;
        }

        private static bool SkipServerStartPrefix()
        {
            Plugin.Log.LogInfo($"LAN client: join mode, local game server is not started (host {Lan.JoinHost}:{Lan.Port})");
            return false;
        }

        private static void UserInfoPrefix(ref string securityToken)
        {
            // В офлайне токен — заглушка "0" (сервер его не проверяет). Настоящий онлайн-токен
            // длинный: его не трогаем.
            if (!string.IsNullOrEmpty(securityToken) && securityToken != "0") return;
            var store = new OfflineDataStore();
            store.Load();
            securityToken = Lan.NameTokenPrefix + store.GetLastLoggedDisplayName();
        }

        // --- персонажи ---

        private static bool CharacterAwakePrefix(MonoBehaviour __instance)
        {
            if (NetworkServer.active)
            {
                Register(__instance.gameObject, false, LanServer.SpawningConnectionId);
                return false;
            }
            Pending.Add(__instance.gameObject);
            if (_pendingSince < 0) _pendingSince = Time.realtimeSinceStartup;
            return false;
        }

        private static void OnOwnerMap(NetworkMessage msg)
        {
            string value = msg.ReadMessage<StringMessage>().value;
            Owners.Clear();
            foreach (var part in value.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string key = part.Substring(0, eq);
                if (!int.TryParse(part.Substring(eq + 1), out int conn)) continue;
                if (key == "me") _myConnId = conn;
                else if (uint.TryParse(key, out uint netId)) Owners[netId] = conn;
            }
            Tick();
        }

        /// <summary>Вызывается из Plugin.Update.</summary>
        public static void Tick()
        {
            if (Pending.Count == 0) { _pendingSince = -1f; return; }

            // Сервер без нашего плагина не пришлёт OwnerMap: через 5 с ведём себя как оригинал.
            bool legacy = _myConnId < 0 && _pendingSince >= 0 && Time.realtimeSinceStartup - _pendingSince > 5f;

            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                var go = Pending[i];
                if (go == null) { Pending.RemoveAt(i); continue; }
                if (legacy)
                {
                    Plugin.Log.LogWarning("LAN client: no owner map from server, assuming single player");
                    Register(go, true, 1);
                    Pending.RemoveAt(i);
                    continue;
                }
                if (_myConnId < 0) continue;
                var identity = go.GetComponent<NetworkIdentity>();
                uint netId = identity != null ? identity.netId.Value : 0;
                if (netId == 0 || !Owners.TryGetValue(netId, out int owner)) continue;
                bool isLocal = owner == _myConnId;
                // Чужой персонаж до готовности ландшафта роняет voxelfarm.dll
                // (DontFallThroughWorldEngine → does_player_intersect_terrain): ждём.
                if (!isLocal && !TerrainGuard.Ready) continue;
                Register(go, isLocal, owner);
                Pending.RemoveAt(i);
            }
        }

        private static void Register(GameObject go, bool isLocal, int ownerConnId)
        {
            Plugin.Log.LogInfo($"LAN: character object {go.name} owner={ownerConnId} local={isLocal}");
            if (NetworkServer.active)
            {
                // Сервер: в оригинале isLocalPlayer всегда true, оставляем как было; меняем только
                // photonId, чтобы объект достался своему игроку.
                CharacterOwnership.Set(go, true, ownerConnId);
            }
            else
            {
                CharacterOwnership.Set(go, isLocal, ownerConnId);
                // Тег LocalPlayer задан в префабе; по нему срабатывают подбор предметов, точки
                // интереса, барьеры. У чужого персонажа его быть не должно.
                if (!isLocal) go.tag = "Untagged";
            }
            RegisterRemoteObject.Invoke(null, new object[] { go, isLocal, ownerConnId });
        }

        // --- профиль второго клиента на той же машине ---

        private static void ProfileLoadPostfix(OfflineDataStore __instance)
        {
            if (_hostDataId == null) _hostDataId = __instance.GetLastLoggedInPlayerId();
            __instance.SetLastLoggedInPlayerId(Lan.ProfileId.ToString());
            __instance.SetLastLoggedDisplayName(Lan.ProfileName);
            __instance.SetLastLoggedUserFlags(UserFlags.None);
            __instance.SetLastLoggedPurchases(Purchases.game);
            __instance.SetIsDemo(false);
        }

        private static bool ProfileSavePrefix()
        {
            Plugin.Log.LogInfo("LAN client: profile mode, offline data file is not written");
            return false;
        }

        /// <summary>
        /// Клиент читает ландшафт, постройки и туман войны прямо из OffLineDB (без сервера).
        /// Профиль на той же машине: берём базу хоста. Присоединение с другой машины: отдельная
        /// пустая база, чтобы не смешивать с собственным одиночным миром (мир хоста клиенту
        /// пока не виден до правок рядом — ограничение, см. docs/NOTES.md).
        /// </summary>
        private static void OfflineDbPathPrefix(ref string publicId)
        {
            if (Lan.HasProfile)
            {
                if (_hostDataId == null)
                {
                    var store = new OfflineDataStore();
                    store.Load(); // постфикс запомнит id из файла
                }
                if (_hostDataId != null) publicId = _hostDataId;
            }
            else
            {
                publicId = "lan_" + Lan.JoinHost.Replace(':', '_').Replace('/', '_').Replace('\\', '_');
            }
        }
    }
}
