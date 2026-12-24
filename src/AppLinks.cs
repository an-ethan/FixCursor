using System;
using System.Diagnostics;
using System.Windows;

namespace FixCursor
{
    internal static class AppLinks
    {
        public const string AppVersion = "v1.0.0";
        public const string BlogHomeUrl = "https://app-craft.blogspot.com/";
        public const string FixCursorPostUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html";
        public const string BlogFromAppUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor&utm_medium=app&utm_campaign=hub";
        public const string BlogUpdateFromAppUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html?utm_source=fixcursor&utm_medium=app&utm_campaign=update_check";
        public const string BlogFromTrayUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor&utm_medium=tray&utm_campaign=menu";
        public const string BlogUpdateFromTrayUrl = "https://app-craft.blogspot.com/2026/12/blog-post_23.html?utm_source=fixcursor&utm_medium=tray&utm_campaign=update_check";
        public const string BlogFromMilestoneUrl = "https://app-craft.blogspot.com/?utm_source=fixcursor&utm_medium=app&utm_campaign=milestone";
        public const string KSecRemoverBlogUrl = "https://app-craft.blogspot.com/2026/12/k-secremover.html?utm_source=fixcursor&utm_medium=app&utm_campaign=cross_promo";

        public const string ShareText =
            "마우스 커서가 갑자기 사라질 때 Ctrl+Alt+M 한 번이나 마우스 흔들기로 0.1초 만에 되살려 주는 무료 Windows 앱 FixCursor!\r\n" +
            "무료 다운로드 👉 https://app-craft.blogspot.com/2026/12/blog-post_23.html";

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
