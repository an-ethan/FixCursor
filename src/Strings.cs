using System;
using System.Globalization;

namespace FixCursor
{
    internal static class Strings
    {
        private static bool _isKorean = DetectKorean();

        public static bool IsKorean
        {
            get { return _isKorean; }
        }

        private static bool DetectKorean()
        {
            try
            {
                return string.Equals(
                    CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
                    "ko",
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static void SetLanguageOverride(string lang)
        {
            if (string.IsNullOrWhiteSpace(lang)) return;
            if (lang.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
            {
                _isKorean = true;
            }
            else if (lang.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                _isKorean = false;
            }
        }

        public static string T(string ko, string en)
        {
            return _isKorean ? ko : en;
        }
    }
}
