using System;
using OfflineSinglePlayer;
using User.Server;

namespace CardLife.Revival
{
    /// <summary>
    /// Офлайн-режим игры требует файл %persistentDataPath%\data, который раньше создавался
    /// только после успешного онлайн-входа (Requests.Client.ValidatePlayerRequestSteamClient).
    /// Создаём его штатным кодом игры (OfflineSinglePlayer.OfflineDataStore): тот же формат,
    /// тот же шифр (RijndaelManaged из Mono), тот же ключ (SystemInfo.deviceUniqueIdentifier).
    /// Если файл уже есть (был онлайн-вход), его publicId сохраняется, чтобы старые сохранения
    /// OffLineDB_&lt;publicId&gt;.db остались доступны.
    /// </summary>
    internal static class OfflineIdentity
    {
        public static void Ensure()
        {
            try
            {
                var store = new OfflineDataStore();
                store.Load();

                string existingId = store.GetLastLoggedInPlayerId();
                Guid id = ResolvePlayerId(existingId);

                // Отдельная папка данных (-revival-datadir): своё имя по имени папки, общий конфиг не трогаем.
                string name = DataDir.Active ? System.IO.Path.GetFileName(DataDir.Override.TrimEnd('/'))
                    : string.IsNullOrEmpty(Plugin.DisplayName.Value) ? "Player" : Plugin.DisplayName.Value;
                var flags = (UserFlags)Plugin.UserFlagsValue.Value;
                var purchases = (Purchases)Plugin.PurchasesValue.Value;

                bool changed =
                    !string.Equals(existingId, id.ToString(), StringComparison.OrdinalIgnoreCase) ||
                    store.GetLastLoggedDisplayName() != name ||
                    store.GetLastLoggedUserFlags() != flags ||
                    store.GetLastLoggedPurchases() != purchases ||
                    store.GetIsDemo();

                if (!changed)
                {
                    Plugin.Log.LogInfo($"Offline identity OK: {id} '{name}' flags={flags} purchases={purchases}");
                    return;
                }

                store.SetLastLoggedInPlayerId(id.ToString());
                store.SetLastLoggedDisplayName(name);
                store.SetLastLoggedUserFlags(flags);
                store.SetLastLoggedPurchases(purchases);
                store.SetIsDemo(false);
                store.Save();
                Plugin.Log.LogInfo($"Offline identity written: {id} '{name}' flags={flags} purchases={purchases}" +
                                   (existingId == null ? " (new file)" : $" (was {existingId})"));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Failed to prepare offline identity: " + e);
            }
        }

        private static Guid ResolvePlayerId(string existingId)
        {
            if (DataDir.Active)
                return TryParseGuid(existingId, out var own) ? own : Guid.NewGuid(); // личность папки, не конфига

            if (TryParseGuid(Plugin.PlayerId.Value, out var fromConfig))
                return fromConfig;

            if (!TryParseGuid(existingId, out var id))
                id = Guid.NewGuid();

            // Запоминаем в конфиге, чтобы личность не менялась между запусками.
            Plugin.PlayerId.Value = id.ToString();
            return id;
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
