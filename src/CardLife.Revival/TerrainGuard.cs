using System.Collections;
using HarmonyLib;

namespace CardLife.Revival
{
    /// <summary>
    /// Защита от вылета в voxelfarm.dll (cell_ray_test, чтение по нулевому указателю).
    /// Game.Env.TerrainCollisionChecker пускает 74 луча по ландшафту каждый кадр, как только есть
    /// камера и узел дня/ночи. Гость, подключившийся к уже работающему серверу, получает
    /// сообщения о времени суток до инициализации Voxelfarm (TerrainModelClient.Initialise),
    /// и нативный код падает. В одиночной игре такого окна нет, потому что сервер стартует
    /// вместе с клиентом. До окончания инициализации ландшафта лучи пропускаем.
    /// </summary>
    internal static class TerrainGuard
    {
        private static volatile bool _terrainReady;

        public static bool Ready => _terrainReady;

        public static void Apply(Harmony h)
        {
            Patches.Postfix(h, "VoxelFarm.Client.TerrainModelClient", "Initialise", typeof(TerrainGuard), nameof(InitialisePostfix));
            Patches.Prefix(h, "VoxelFarm.Client.TerrainModelClient", "Shutdown", typeof(TerrainGuard), nameof(ShutdownPrefix));
            Patches.Prefix(h, "Game.Env.TerrainCollisionChecker+RayTest", "WorkerThread_Update", typeof(TerrainGuard), nameof(RayPrefix));
        }

        private static void InitialisePostfix(ref IEnumerator __result)
        {
            _terrainReady = false;
            __result = Wrap(__result);
        }

        private static IEnumerator Wrap(IEnumerator inner)
        {
            while (inner.MoveNext())
                yield return inner.Current;
            _terrainReady = true;
            Plugin.Log.LogInfo("Terrain ready: terrain ray tests enabled");
        }

        private static void ShutdownPrefix() => _terrainReady = false;

        private static bool RayPrefix() => _terrainReady;
    }
}
