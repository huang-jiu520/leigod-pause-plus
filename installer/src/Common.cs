using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace LeigodPauseSetup
{
    internal static class Paths
    {
        public const string AppName = "雷神自动暂停";
        public const string StartMenuFolderName = "雷神自动暂停工具";
        public const string AppExeName = "leigod-pause.exe";
        public const string LauncherExeName = "leigod-pause-launcher.exe";
        public const string UninstallerExeName = "Uninstall.exe";
        public const string WatcherFileName = "leigod-pause-watcher.vbs";
        public const string GuideFileName = "使用说明.html";
        public const string ConfigFileName = "config.ini";
        public const string PackageVersion = "3.6.0";

        public static string TestRoot
        {
            get { return Environment.GetEnvironmentVariable("LEIGODPAUSE_TESTROOT"); }
        }

        public static bool IsTest
        {
            get { return !string.IsNullOrEmpty(TestRoot); }
        }

        public static string DefaultInstallDir
        {
            get
            {
                if (IsTest)
                {
                    return Path.Combine(Path.Combine(TestRoot, "Programs"), "leigod-pause");
                }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "leigod-pause");
            }
        }

        public static string DesktopDir
        {
            get
            {
                if (IsTest) return Path.Combine(TestRoot, "Desktop");
                return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            }
        }

        public static string ProgramsDir
        {
            get
            {
                if (IsTest) return Path.Combine(Path.Combine(TestRoot, "StartMenu"), "Programs");
                return Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            }
        }

        public static string StartupDir
        {
            get
            {
                if (IsTest) return Path.Combine(TestRoot, "Startup");
                return Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            }
        }

        public static string StartMenuFolder
        {
            get { return Path.Combine(ProgramsDir, StartMenuFolderName); }
        }

        public static string SetupLogPath
        {
            get
            {
                if (IsTest) return Path.Combine(TestRoot, "leigod-pause-setup.log");
                return Path.Combine(Path.GetTempPath(), "leigod-pause-setup.log");
            }
        }

        public static string UninstallLogPath
        {
            get
            {
                if (IsTest) return Path.Combine(TestRoot, "leigod-pause-uninstall.log");
                return Path.Combine(Path.GetTempPath(), "leigod-pause-uninstall.log");
            }
        }

        public static string NormalizeDir(string raw)
        {
            string value = (raw ?? string.Empty).Trim().Trim('"');
            if (value.Length == 0)
            {
                throw new ArgumentException("安装位置不能为空。");
            }
            if (!Path.IsPathRooted(value))
            {
                throw new ArgumentException("请填写完整的安装路径，例如 C:\\Users\\你的用户名\\AppData\\Local\\Programs\\leigod-pause。");
            }
            string full = Path.GetFullPath(value);
            if (full.Length > 3)
            {
                full = full.TrimEnd('\\', '/');
            }
            return full;
        }

        public static bool IsUnderDirectory(string path, string directory)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(directory)) return false;
            try
            {
                string fullPath = Path.GetFullPath(path);
                string fullDir = Path.GetFullPath(directory).TrimEnd('\\', '/');
                return fullPath.StartsWith(fullDir + "\\", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    internal static class Logger
    {
        private static readonly object Gate = new object();
        private static string logPath = Path.Combine(Path.GetTempPath(), "leigod-pause-setup.log");

        public static void Init(string path)
        {
            if (!string.IsNullOrEmpty(path)) logPath = path;
        }

        public static void Log(string message)
        {
            try
            {
                string dir = Path.GetDirectoryName(logPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine;
                lock (Gate)
                {
                    File.AppendAllText(logPath, line, new UTF8Encoding(false));
                }
            }
            catch
            {
            }
        }
    }

    internal static class ShortcutUtil
    {
        public static bool Create(string shortcutPath, string targetPath, string arguments, string workingDirectory, string iconPath, int iconIndex, string description)
        {
            object shellObj = null;
            object linkObj = null;
            try
            {
                string parent = Path.GetDirectoryName(shortcutPath);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) throw new InvalidOperationException("找不到 WScript.Shell。");
                shellObj = Activator.CreateInstance(shellType);

                dynamic shell = shellObj;
                linkObj = shell.CreateShortcut(shortcutPath);
                dynamic link = linkObj;
                link.TargetPath = targetPath;
                link.Arguments = arguments ?? string.Empty;
                link.WorkingDirectory = workingDirectory ?? string.Empty;
                link.WindowStyle = 1;
                link.Description = description ?? string.Empty;
                if (!string.IsNullOrEmpty(iconPath))
                {
                    link.IconLocation = iconPath + "," + iconIndex.ToString();
                }
                link.Save();
                return true;
            }
            catch (Exception ex)
            {
                Logger.Log("创建快捷方式失败 " + shortcutPath + " : " + ex.Message);
                return false;
            }
            finally
            {
                if (linkObj != null)
                {
                    try { Marshal.FinalReleaseComObject(linkObj); } catch { }
                }
                if (shellObj != null)
                {
                    try { Marshal.FinalReleaseComObject(shellObj); } catch { }
                }
            }
        }

        public static string GetTargetPath(string shortcutPath)
        {
            if (!File.Exists(shortcutPath)) return string.Empty;
            object shellObj = null;
            object linkObj = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return string.Empty;
                shellObj = Activator.CreateInstance(shellType);
                dynamic shell = shellObj;
                linkObj = shell.CreateShortcut(shortcutPath);
                dynamic link = linkObj;
                return Convert.ToString(link.TargetPath);
            }
            catch
            {
                return string.Empty;
            }
            finally
            {
                if (linkObj != null)
                {
                    try { Marshal.FinalReleaseComObject(linkObj); } catch { }
                }
                if (shellObj != null)
                {
                    try { Marshal.FinalReleaseComObject(shellObj); } catch { }
                }
            }
        }

        public static string GetArguments(string shortcutPath)
        {
            if (!File.Exists(shortcutPath)) return string.Empty;
            object shellObj = null;
            object linkObj = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return string.Empty;
                shellObj = Activator.CreateInstance(shellType);
                dynamic shell = shellObj;
                linkObj = shell.CreateShortcut(shortcutPath);
                dynamic link = linkObj;
                return Convert.ToString(link.Arguments);
            }
            catch
            {
                return string.Empty;
            }
            finally
            {
                if (linkObj != null)
                {
                    try { Marshal.FinalReleaseComObject(linkObj); } catch { }
                }
                if (shellObj != null)
                {
                    try { Marshal.FinalReleaseComObject(shellObj); } catch { }
                }
            }
        }

        public static bool DeleteIfTargetUnder(string shortcutPath, string directory)
        {
            try
            {
                if (!File.Exists(shortcutPath)) return false;
                string target = GetTargetPath(shortcutPath);
                if (Paths.IsUnderDirectory(target, directory))
                {
                    File.Delete(shortcutPath);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Logger.Log("删除快捷方式失败 " + shortcutPath + " : " + ex.Message);
            }
            return false;
        }

        public static bool DeleteIfArgumentsContain(string shortcutPath, string needle)
        {
            try
            {
                if (!File.Exists(shortcutPath)) return false;
                string arguments = GetArguments(shortcutPath);
                if (!string.IsNullOrEmpty(arguments) && arguments.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    File.Delete(shortcutPath);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Logger.Log("删除快捷方式失败 " + shortcutPath + " : " + ex.Message);
            }
            return false;
        }
    }

    internal static class ProcessUtil
    {
        public static int KillOwnedProcesses(string installDir)
        {
            int killed = 0;
            string[] names = new string[] { "leigod-pause", "leigod-pause-launcher" };
            foreach (string name in names)
            {
                Process[] processes = Process.GetProcessesByName(name);
                foreach (Process process in processes)
                {
                    try
                    {
                        string exe = string.Empty;
                        try { exe = process.MainModule.FileName; } catch { }
                        if (!string.IsNullOrEmpty(exe) && Paths.IsUnderDirectory(exe, installDir))
                        {
                            try
                            {
                                process.Kill();
                                process.WaitForExit(2000);
                                killed++;
                                Logger.Log("已停止进程 " + name + " PID=" + process.Id);
                            }
                            catch (Exception ex)
                            {
                                Logger.Log("停止进程失败 " + name + " PID=" + process.Id + " : " + ex.Message);
                            }
                        }
                    }
                    finally
                    {
                        process.Dispose();
                    }
                }
            }

            try
            {
                string watcherPath = Path.Combine(installDir, Paths.WatcherFileName);
                string query = "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'wscript.exe' OR Name = 'cscript.exe'";
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
                {
                    foreach (ManagementObject item in searcher.Get())
                    {
                        try
                        {
                            string commandLine = Convert.ToString(item["CommandLine"]);
                            if (!string.IsNullOrEmpty(commandLine) && commandLine.IndexOf(watcherPath, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                int pid = Convert.ToInt32(item["ProcessId"]);
                                try
                                {
                                    using (Process watcher = Process.GetProcessById(pid))
                                    {
                                        watcher.Kill();
                                        watcher.WaitForExit(2000);
                                        killed++;
                                        Logger.Log("已停止后台监听 PID=" + pid);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    Logger.Log("停止后台监听失败 PID=" + pid + " : " + ex.Message);
                                }
                            }
                        }
                        finally
                        {
                            item.Dispose();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Log("查询后台监听进程失败: " + ex.Message);
            }

            if (killed > 0)
            {
                try { System.Threading.Thread.Sleep(400); } catch { }
            }
            return killed;
        }
    }

    internal static class RegistryUtil
    {
        private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LeigodPause";

        public static void WriteUninstallEntry(string installDir, long estimatedKb)
        {
            if (Paths.IsTest) return;
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath))
            {
                if (key == null) throw new InvalidOperationException("无法创建卸载登记项。");
                string appExe = Path.Combine(installDir, Paths.AppExeName);
                string uninstaller = Path.Combine(installDir, Paths.UninstallerExeName);
                key.SetValue("DisplayName", Paths.AppName);
                key.SetValue("DisplayVersion", Paths.PackageVersion);
                key.SetValue("Publisher", "FXSCZXCJ (leigod-pause) · 个人打包");
                key.SetValue("DisplayIcon", appExe + ",0");
                key.SetValue("InstallLocation", installDir);
                key.SetValue("UninstallString", "\"" + uninstaller + "\"");
                key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" /S");
                key.SetValue("URLInfoAbout", "https://github.com/FXSCZXCJ/leigod-pause");
                key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                key.SetValue("EstimatedSize", (int)Math.Min(estimatedKb, int.MaxValue), RegistryValueKind.DWord);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        public static void RemoveUninstallEntryIfMatches(string installDir)
        {
            if (Paths.IsTest) return;
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKeyPath, false))
            {
                if (key == null) return;
                string location = Convert.ToString(key.GetValue("InstallLocation"));
                if (!string.Equals((location ?? string.Empty).TrimEnd('\\', '/'), installDir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, false);
        }

        public static void RemoveRunIfOurs(string installDir)
        {
            if (Paths.IsTest) return;
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key == null) return;
                string value = Convert.ToString(key.GetValue("LeigodPause"));
                string appExe = Path.Combine(installDir, Paths.AppExeName);
                if (!string.IsNullOrEmpty(value) && value.IndexOf(appExe, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    key.DeleteValue("LeigodPause", false);
                }
            }
        }
    }

    internal sealed class UninstallResult
    {
        public List<string> Errors = new List<string>();
        public List<string> Warnings = new List<string>();
        public bool ConfigKept = false;
        public bool Success { get { return Errors.Count == 0; } }
    }

    internal static class UninstallEngine
    {
        public static UninstallResult Uninstall(string rawInstallDir, bool keepConfig)
        {
            UninstallResult result = new UninstallResult();
            string installDir;
            try
            {
                installDir = Paths.NormalizeDir(rawInstallDir);
            }
            catch (Exception ex)
            {
                result.Errors.Add("安装路径无效: " + ex.Message);
                return result;
            }

            Logger.Log("卸载开始: " + installDir + " keepConfig=" + keepConfig);
            try
            {
                ProcessUtil.KillOwnedProcesses(installDir);
            }
            catch (Exception ex)
            {
                result.Errors.Add("停止程序失败: " + ex.Message);
            }

            string desktopShortcut = Path.Combine(Paths.DesktopDir, "雷神自动暂停.lnk");
            if (File.Exists(desktopShortcut) && !ShortcutUtil.DeleteIfTargetUnder(desktopShortcut, installDir))
            {
                result.Warnings.Add("未能删除桌面快捷方式: " + desktopShortcut);
            }

            string menuFolder = Paths.StartMenuFolder;
            string[] menuNames = new string[] { "打开雷神自动暂停.lnk", "使用说明.lnk", "卸载雷神自动暂停.lnk" };
            for (int i = 0; i < menuNames.Length; i++)
            {
                TryDeleteFile(Path.Combine(menuFolder, menuNames[i]), result, false);
            }
            TryDeleteEmptyDirectory(menuFolder, result);

            string programsDir = Paths.ProgramsDir;
            string appShortcut = Path.Combine(programsDir, "雷神自动暂停.lnk");
            if (File.Exists(appShortcut) && !ShortcutUtil.DeleteIfTargetUnder(appShortcut, installDir))
            {
                result.Warnings.Add("未能删除开始菜单中的程序快捷方式。");
            }
            TryDeleteFile(Path.Combine(programsDir, "雷神自动暂停.VisualElementsManifest.xml"), result, false);
            TryDeleteDirectory(Path.Combine(programsDir, "LeigodPauseToast"), result);

            string startupDir = Paths.StartupDir;
            string watcherShortcut = Path.Combine(startupDir, "leigod-pause-watcher.lnk");
            string watcherPath = Path.Combine(installDir, Paths.WatcherFileName);
            if (File.Exists(watcherShortcut))
            {
                bool removed = ShortcutUtil.DeleteIfArgumentsContain(watcherShortcut, watcherPath);
                if (!removed) removed = ShortcutUtil.DeleteIfTargetUnder(watcherShortcut, installDir);
                if (!removed)
                {
                    result.Warnings.Add("未能删除开机后台监听快捷方式: " + watcherShortcut);
                }
            }
            string appStartupShortcut = Path.Combine(startupDir, "leigod-pause.lnk");
            if (File.Exists(appStartupShortcut) && !ShortcutUtil.DeleteIfTargetUnder(appStartupShortcut, installDir))
            {
                result.Warnings.Add("未能删除程序自身的开机启动快捷方式。");
            }

            try
            {
                RegistryUtil.RemoveUninstallEntryIfMatches(installDir);
            }
            catch (Exception ex)
            {
                result.Warnings.Add("移除卸载登记失败: " + ex.Message);
            }
            try
            {
                RegistryUtil.RemoveRunIfOurs(installDir);
            }
            catch (Exception ex)
            {
                result.Warnings.Add("移除开机启动登记失败: " + ex.Message);
            }

            string[] files = new string[]
            {
                "leigod-pause.exe",
                "leigod-pause-launcher.exe",
                "leigod-pause-watcher.vbs",
                "使用说明.html",
                "LICENSE.txt",
                "watcher.log",
                "leigod_rs.log",
                "window_pos.txt",
                "guide.seen",
                "config.ini"
            };
            for (int i = 0; i < files.Length; i++)
            {
                string name = files[i];
                if (string.Equals(name, "config.ini", StringComparison.OrdinalIgnoreCase) && keepConfig)
                {
                    continue;
                }
                TryDeleteFile(Path.Combine(installDir, name), result, false);
            }
            TryRemoveSogouDebugLog(installDir, result);
            if (keepConfig && File.Exists(Path.Combine(installDir, "config.ini")))
            {
                result.ConfigKept = true;
            }

            Logger.Log("卸载结束: errors=" + result.Errors.Count + " warnings=" + result.Warnings.Count);
            return result;
        }

        private static void TryDeleteFile(string path, UninstallResult result, bool addMissingWarning)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                else if (addMissingWarning)
                {
                    result.Warnings.Add("文件不存在: " + path);
                }
            }
            catch (Exception ex)
            {
                result.Errors.Add("删除失败 " + path + " : " + ex.Message);
            }
        }

        private static void TryRemoveSogouDebugLog(string installDir, UninstallResult result)
        {
            string path = Path.Combine(installDir, "debug.log");
            try
            {
                if (!File.Exists(path))
                {
                    return;
                }
                bool isSogou = false;
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    byte[] buffer = new byte[4096];
                    int read = stream.Read(buffer, 0, buffer.Length);
                    if (read > 0)
                    {
                        string head = Encoding.UTF8.GetString(buffer, 0, read);
                        isSogou = head.IndexOf("SGRenderLog", StringComparison.OrdinalIgnoreCase) >= 0
                            || head.IndexOf("sogouime", StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
                if (!isSogou)
                {
                    return;
                }
                File.Delete(path);
                Logger.Log("已删除搜狗输入法残留日志 debug.log");
            }
            catch (Exception ex)
            {
                result.Warnings.Add("清理搜狗输入法日志失败: " + ex.Message);
            }
        }

        private static void TryDeleteEmptyDirectory(string path, UninstallResult result)
        {
            try
            {
                if (Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0)
                {
                    Directory.Delete(path, false);
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("删除目录失败 " + path + " : " + ex.Message);
            }
        }

        private static void TryDeleteDirectory(string path, UninstallResult result)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("删除目录失败 " + path + " : " + ex.Message);
            }
        }
    }
}
