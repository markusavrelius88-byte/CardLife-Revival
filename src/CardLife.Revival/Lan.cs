using System;
using System.Security.Cryptography;
using System.Text;

namespace CardLife.Revival
{
    /// <summary>
    /// Настройки LAN-кооператива. Источники: конфиг [LAN] и аргументы командной строки
    /// (аргументы важнее: два клиента на одной машине читают один и тот же конфиг).
    ///   -revival-join &lt;host[:port]&gt;  подключиться к хосту вместо запуска своего сервера
    ///   -revival-profile &lt;имя&gt;       отдельная личность (для второго клиента на той же машине)
    /// </summary>
    internal static class Lan
    {
        /// <summary>Наш UNet-тип сообщения сервер → клиент: владельцы объектов персонажей.</summary>
        public const short OwnerMapMsgType = 1100;

        /// <summary>Префикс в SerializedUserInfo.securityToken: офлайн-токен игрой не используется,
        /// передаём в нём имя игрока для сервера.</summary>
        public const string NameTokenPrefix = "revival-name:";

        public static bool Enabled;
        public static int MaxPlayers;
        public static int Port;
        public static string JoinHost;
        public static string ProfileName;
        public static Guid ProfileId;

        public static bool IsJoining => !string.IsNullOrEmpty(JoinHost);
        public static bool HasProfile => !string.IsNullOrEmpty(ProfileName);

        public static void Init()
        {
            Enabled = Plugin.LanEnabled.Value;
            MaxPlayers = Math.Max(1, Math.Min(32, Plugin.LanMaxPlayers.Value));
            Port = Plugin.LanPort.Value;
            JoinHost = Plugin.LanJoinHost.Value?.Trim();

            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-revival-join", StringComparison.OrdinalIgnoreCase))
                    JoinHost = args[i + 1].Trim();
                else if (string.Equals(args[i], "-revival-profile", StringComparison.OrdinalIgnoreCase))
                    ProfileName = args[i + 1].Trim();
            }

            if (IsJoining)
            {
                int colon = JoinHost.LastIndexOf(':');
                if (colon > 0 && int.TryParse(JoinHost.Substring(colon + 1), out int p))
                {
                    Port = p;
                    JoinHost = JoinHost.Substring(0, colon);
                }
            }

            if (HasProfile)
                ProfileId = GuidFromName(ProfileName);

            if (!Enabled) return;
            Plugin.Log.LogInfo(IsJoining
                ? $"LAN: join {JoinHost}:{Port}" + (HasProfile ? $", profile '{ProfileName}' ({ProfileId})" : "")
                : $"LAN: host mode, port {Port}, max players {MaxPlayers}");
        }

        /// <summary>Стабильный GUID из имени профиля (одно имя — одна личность и одни сохранения).</summary>
        private static Guid GuidFromName(string name)
        {
            using (var md5 = MD5.Create())
            {
                var hash = md5.ComputeHash(Encoding.UTF8.GetBytes("cardlife-revival-profile:" + name.ToLowerInvariant()));
                hash[6] = (byte)((hash[6] & 0x0F) | 0x30); // версия 3 (name-based, MD5)
                hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
                return new Guid(hash);
            }
        }
    }
}
