using System.Diagnostics;
using System.Windows;

namespace FixCursor
{
    internal static class AppLinks
    {
        public const string AppVersion = "v1.1.0";
        public const string BlogHomeUrl = "https://app-craft.blogspot.com/";
        public const string FixCursorPostUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html";
        public const string BlogFromAppUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor&utm_medium=app&utm_campaign=hub";
        public const string BlogUpdateFromAppUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html?utm_source=fixcursor&utm_medium=app&utm_campaign=update_check";
        public const string BlogFromTrayUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor&utm_medium=tray&utm_campaign=menu";
        public const string BlogUpdateFromTrayUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html?utm_source=fixcursor&utm_medium=tray&utm_campaign=update_check";
        public const string BlogFromMilestoneUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor&utm_medium=app&utm_campaign=milestone";
        public const string KSecRemoverBlogUrl = "https://app-craft.blogspot.com/2026/12/k-secremover.html?utm_source=fixcursor&utm_medium=app&utm_campaign=cross_promo";
        public const string KSecRemoverFromTrayUrl = "https://app-craft.blogspot.com/2026/12/k-secremover.html?utm_source=fixcursor&utm_medium=tray&utm_campaign=cross_promo";

        public const string ShareText =
            "Windows 사용 중 마우스 커서가 갑자기 사라질 때 Ctrl+Alt+M이나 마우스 흔들기로 바로 복구해 주는 무료 도구입니다. (FixCursor)\r\n" +
            "다운로드 및 안내: https://app-craft.blogspot.com/2026/12/blog-post_23.html";

        public static void OpenUrl(string url)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(url);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch
            {
                // Ignore browser launch errors cleanly.
            }
        }

        public static bool CopyShareMessage()
        {
            try
            {
                Clipboard.SetText(ShareText);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
