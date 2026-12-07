using System.Globalization;
using System.Threading;

namespace CardLife.Revival
{
    internal static class CultureFix
    {
        public static void Apply()
        {
            var before = Thread.CurrentThread.CurrentCulture.Name;
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Plugin.Log.LogInfo($"Culture: '{before}' -> InvariantCulture (UI culture unchanged)");
        }
    }
}
