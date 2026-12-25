using System.Globalization;

namespace LightsOut
{
    /// <summary>Two languages, side by side at the place of use.</summary>
    internal static class Lang
    {
        public static bool Russian = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";

        public static string T(string en, string ru) { return Russian ? ru : en; }
    }
}
