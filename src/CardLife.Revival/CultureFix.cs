using System.Globalization;
using System.Threading;

namespace CardLife.Revival
{
    /// <summary>
    /// Игра разбирает числа из JSON через float.TryParse/Parse с текущей культурой
    /// (например, Game.DataLoader.RecipeData.PostInjectionProcessing). На ru-RU "1.0" не
    /// разбирается. Ставим инвариантную культуру для форматирования чисел. UI-культуру
    /// (язык интерфейса) не трогаем.
    /// </summary>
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
