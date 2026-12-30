using System.Diagnostics;
using System.Windows;

namespace FixCursor
{
    internal static class AppLinks
    {
        public const string AppVersion = "v1.1.1";
        public const string BlogHomeUrl = "https://app-craft.blogspot.com/";
        public const string FixCursorPostUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html";

#if STORE_BUILD
        public const string StoreGuideFromAppUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html?utm_source=fixcursor_store&utm_medium=app&utm_campaign=guide";
        public const string StoreBlogFromAppUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor_store&utm_medium=app&utm_campaign=home";
        public const string StoreGuideFromTrayUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html?utm_source=fixcursor_store&utm_medium=tray&utm_campaign=guide";
        public const string StoreBlogFromTrayUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor_store&utm_medium=tray&utm_campaign=home";
        public const string BlogFromMilestoneUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor_store&utm_medium=app&utm_campaign=milestone";

        public static string ShareText
        {
            get
            {
                return Strings.T(
                    "Windows 사용 중 마우스 커서가 갑자기 사라질 때 Ctrl+Alt+M이나 마우스 흔들기로 바로 복구해 주는 유틸리티입니다. (FixCursor)\r\n사용 안내: https://app-craft.blogspot.com/2026/12/blog-post_23.html",
                    "FixCursor instantly recovers a vanished or invisible Windows mouse cursor with Ctrl+Alt+M or a quick mouse shake.\r\nGuide: https://app-craft.blogspot.com/2026/12/blog-post_23.html");
            }
        }
#else
        public const string BlogFromAppUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor&utm_medium=app&utm_campaign=hub";
        public const string BlogUpdateFromAppUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html?utm_source=fixcursor&utm_medium=app&utm_campaign=update_check";
        public const string BlogFromTrayUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor&utm_medium=tray&utm_campaign=menu";
        public const string BlogUpdateFromTrayUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html?utm_source=fixcursor&utm_medium=tray&utm_campaign=update_check";
        public const string BlogFromMilestoneUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor&utm_medium=app&utm_campaign=milestone";
        public const string KSecRemoverBlogUrl = "https://app-craft.blogspot.com/2026/12/k-secremover.html?utm_source=fixcursor&utm_medium=app&utm_campaign=cross_promo";
        public const string KSecRemoverFromTrayUrl = "https://app-craft.blogspot.com/2026/12/k-secremover.html?utm_source=fixcursor&utm_medium=tray&utm_campaign=cross_promo";

        public static string ShareText
        {
            get
            {
                return Strings.T(
                    "Windows 사용 중 마우스 커서가 갑자기 사라질 때 Ctrl+Alt+M이나 마우스 흔들기로 바로 복구해 주는 무료 도구입니다. (FixCursor)\r\n다운로드 및 안내: https://app-craft.blogspot.com/2026/12/blog-post_23.html",
                    "FixCursor is a free Windows utility that recovers a vanished or invisible mouse cursor with Ctrl+Alt+M or a quick mouse shake.\r\nDownload & guide: https://app-craft.blogspot.com/2026/12/blog-post_23.html");
            }
        }
#endif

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
