using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Input;
using Microsoft.Win32;
#if STORE_BUILD
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;
#endif

namespace FixCursor
{
    internal enum StartupToggleStatus
    {
        Succeeded,
        DisabledByUser,
        DisabledByPolicy,
        NotPackaged,
        Failed
    }

    internal sealed class AppSettings
    {
        private const string StartupRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "FixCursor";
#if STORE_BUILD
        private const string StoreStartupTaskId = "FixCursorStartupTask";
#endif

        public uint HotkeyModifiers { get; set; }
        public uint HotkeyVk { get; set; }
        public bool CenterOnPrimaryMonitor { get; set; }
        public bool ShowPingOverlay { get; set; }
        public bool DeepHardwareReset { get; set; }
        public bool ShakeToRecover { get; set; }
        public bool AutoRecoverWhenHidden { get; set; }
        public bool IgnoreFullscreenApps { get; set; }
        public bool ShowTrayMinimizeHint { get; set; }
        public bool PromoDismissed { get; set; }
        public int TotalRecoveries { get; set; }

        public AppSettings()
        {
            HotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
            HotkeyVk = 0x4D; // 'M'
            CenterOnPrimaryMonitor = true;
            ShowPingOverlay = true;
            DeepHardwareReset = true;
            ShakeToRecover = true;
            AutoRecoverWhenHidden = false;
            IgnoreFullscreenApps = true;
            ShowTrayMinimizeHint = true;
            PromoDismissed = false;
            TotalRecoveries = 0;
        }

        public static string SettingsFilePath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "FixCursor");
                return Path.Combine(dir, "settings.ini");
            }
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                string path = SettingsFilePath;
                if (!File.Exists(path))
                {
                    return s;
                }

                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string rawLine in lines)
                {
                    if (string.IsNullOrWhiteSpace(rawLine)) continue;
                    int eq = rawLine.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = rawLine.Substring(0, eq).Trim();
                    string val = rawLine.Substring(eq + 1).Trim();

                    uint uVal;
                    bool bVal;
                    int iVal;

                    if (key == "HotkeyModifiers" && uint.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out uVal))
                        s.HotkeyModifiers = uVal;
                    else if (key == "HotkeyVk" && uint.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out uVal) && uVal > 0)
                        s.HotkeyVk = uVal;
                    else if (key == "CenterOnPrimaryMonitor" && bool.TryParse(val, out bVal))
                        s.CenterOnPrimaryMonitor = bVal;
                    else if (key == "ShowPingOverlay" && bool.TryParse(val, out bVal))
                        s.ShowPingOverlay = bVal;
                    else if (key == "DeepHardwareReset" && bool.TryParse(val, out bVal))
                        s.DeepHardwareReset = bVal;
                    else if (key == "ShakeToRecover" && bool.TryParse(val, out bVal))
                        s.ShakeToRecover = bVal;
                    else if (key == "AutoRecoverWhenHidden" && bool.TryParse(val, out bVal))
                        s.AutoRecoverWhenHidden = bVal;
                    else if (key == "IgnoreFullscreenApps" && bool.TryParse(val, out bVal))
                        s.IgnoreFullscreenApps = bVal;
                    else if (key == "ShowTrayMinimizeHint" && bool.TryParse(val, out bVal))
                        s.ShowTrayMinimizeHint = bVal;
                    else if (key == "PromoDismissed" && bool.TryParse(val, out bVal))
                        s.PromoDismissed = bVal;
                    else if (key == "TotalRecoveries" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal) && iVal >= 0)
                        s.TotalRecoveries = iVal;
                }
            }
            catch
            {
                // Keep defaults on read failure.
            }
            return s;
        }

        public void Save()
        {
            try
            {
                string path = SettingsFilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("HotkeyModifiers=" + HotkeyModifiers.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("HotkeyVk=" + HotkeyVk.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CenterOnPrimaryMonitor=" + CenterOnPrimaryMonitor.ToString());
                sb.AppendLine("ShowPingOverlay=" + ShowPingOverlay.ToString());
                sb.AppendLine("DeepHardwareReset=" + DeepHardwareReset.ToString());
                sb.AppendLine("ShakeToRecover=" + ShakeToRecover.ToString());
                sb.AppendLine("AutoRecoverWhenHidden=" + AutoRecoverWhenHidden.ToString());
                sb.AppendLine("IgnoreFullscreenApps=" + IgnoreFullscreenApps.ToString());
                sb.AppendLine("ShowTrayMinimizeHint=" + ShowTrayMinimizeHint.ToString());
                sb.AppendLine("PromoDismissed=" + PromoDismissed.ToString());
                sb.AppendLine("TotalRecoveries=" + TotalRecoveries.ToString(CultureInfo.InvariantCulture));

                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // Ignore save error cleanly.
            }
        }

#if STORE_BUILD
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder packageFullName);

        public static bool IsPackagedApp()
        {
            try
            {
                int len = 0;
                int res = GetCurrentPackageFullName(ref len, null);
                // ERROR_INSUFFICIENT_BUFFER (122) or ERROR_SUCCESS (0) means running inside MSIX package
                return res == 122 || res == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsLaunchedByStartupTask()
        {
            if (!IsPackagedApp()) return false;
            try
            {
                IActivatedEventArgs args = AppInstance.GetActivatedEventArgs();
                return args != null && args.Kind == ActivationKind.StartupTask;
            }
            catch
            {
                return false;
            }
        }

        private static T WaitWinRt<T>(IAsyncOperation<T> op, int timeoutMs)
        {
            using (ManualResetEventSlim done = new ManualResetEventSlim(false))
            {
                op.Completed = delegate { done.Set(); };
                if (op.Status == AsyncStatus.Started)
                {
                    done.Wait(timeoutMs);
                }
                if (op.Status == AsyncStatus.Completed)
                {
                    return op.GetResults();
                }
                return default(T);
            }
        }

        public static bool IsRunAtStartupEnabled()
        {
            if (!IsPackagedApp()) return false;
            try
            {
                StartupTask task = WaitWinRt(StartupTask.GetAsync(StoreStartupTaskId), 2500);
                if (task == null) return false;
                return task.State == StartupTaskState.Enabled || task.State == StartupTaskState.EnabledByPolicy;
            }
            catch
            {
                return false;
            }
        }

        public static StartupToggleStatus SetRunAtStartupDetailed(bool enable)
        {
            if (!IsPackagedApp()) return StartupToggleStatus.NotPackaged;
            try
            {
                StartupTask task = WaitWinRt(StartupTask.GetAsync(StoreStartupTaskId), 2500);
                if (task == null) return StartupToggleStatus.Failed;

                if (enable)
                {
                    StartupTaskState newState = WaitWinRt(task.RequestEnableAsync(), 3500);
                    if (newState == StartupTaskState.Enabled || newState == StartupTaskState.EnabledByPolicy)
                        return StartupToggleStatus.Succeeded;
                    if (newState == StartupTaskState.DisabledByUser)
                        return StartupToggleStatus.DisabledByUser;
                    if (newState == StartupTaskState.DisabledByPolicy)
                        return StartupToggleStatus.DisabledByPolicy;
                    return StartupToggleStatus.Failed;
                }
                else
                {
                    task.Disable();
                    return StartupToggleStatus.Succeeded;
                }
            }
            catch
            {
                return StartupToggleStatus.Failed;
            }
        }

        public static bool SetRunAtStartup(bool enable)
        {
            return SetRunAtStartupDetailed(enable) == StartupToggleStatus.Succeeded;
        }
#else
        public static bool IsRunAtStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(StartupValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static StartupToggleStatus SetRunAtStartupDetailed(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, true))
                {
                    if (key == null) return StartupToggleStatus.Failed;
                    if (enable)
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(StartupValueName, string.Format("\"{0}\" --tray", exePath));
                    }
                    else
                    {
                        if (key.GetValue(StartupValueName) != null)
                        {
                            key.DeleteValue(StartupValueName, false);
                        }
                    }
                    return StartupToggleStatus.Succeeded;
                }
            }
            catch
            {
                return StartupToggleStatus.Failed;
            }
        }

        public static bool SetRunAtStartup(bool enable)
        {
            return SetRunAtStartupDetailed(enable) == StartupToggleStatus.Succeeded;
        }
#endif

        public static List<string> GetHotkeyTokens(uint modifiers, uint vk)
        {
            List<string> tokens = new List<string>();
            if ((modifiers & NativeMethods.MOD_CONTROL) != 0) tokens.Add("Ctrl");
            if ((modifiers & NativeMethods.MOD_ALT) != 0) tokens.Add("Alt");
            if ((modifiers & NativeMethods.MOD_SHIFT) != 0) tokens.Add("Shift");
            if ((modifiers & NativeMethods.MOD_WIN) != 0) tokens.Add("Win");
            tokens.Add(GetVirtualKeyName(vk));
            return tokens;
        }

        public static string FormatHotkey(uint modifiers, uint vk)
        {
            return string.Join(" + ", GetHotkeyTokens(modifiers, vk).ToArray());
        }

        public static string GetVirtualKeyName(uint vk)
        {
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F).ToString(CultureInfo.InvariantCulture);

            switch (vk)
            {
                case 0x20: return "Space";
                case 0x09: return "Tab";
                case 0x0D: return "Enter";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x24: return "Home";
                case 0x23: return "End";
                case 0x21: return "PgUp";
                case 0x22: return "PgDn";
                case 0xC0: return "`";
                case 0xBD: return "-";
                case 0xBB: return "=";
                case 0xDB: return "[";
                case 0xDD: return "]";
                case 0xDC: return "\\";
                case 0xBA: return ";";
                case 0xDE: return "'";
                case 0xBC: return ",";
                case 0xBE: return ".";
                case 0xBF: return "/";
                default:
                    Key wpfKey = KeyInterop.KeyFromVirtualKey((int)vk);
                    return wpfKey.ToString();
            }
        }
    }
}
