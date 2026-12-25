using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DolphinAutoPause
{
    public class ShortcutLinkStatus
    {
        public int TotalFound { get; set; }
        public int LinkedCount { get; set; }
        public int UnlinkedCount { get; set; }
        public List<string> LinkedPaths { get; set; }
        public List<string> UnlinkedPaths { get; set; }

        public ShortcutLinkStatus()
        {
            LinkedPaths = new List<string>();
            UnlinkedPaths = new List<string>();
        }
    }

    public static class ShortcutLinker
    {
        public const string LaunchDolphinArg = "--launch-dolphin";

        private static List<string> DiscoverCandidateShortcuts()
        {
            List<string> dirs = new List<string>();
            AddDirIfExists(dirs, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            AddDirIfExists(dirs, Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
            AddDirIfExists(dirs, Environment.GetFolderPath(Environment.SpecialFolder.Programs));
            AddDirIfExists(dirs, Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (!string.IsNullOrEmpty(appData))
            {
                AddDirIfExists(dirs, Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"));
            }

            List<string> files = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < dirs.Count; i++)
            {
                string dir = dirs[i];
                bool isPrograms =
                    string.Equals(dir, Environment.GetFolderPath(Environment.SpecialFolder.Programs), StringComparison.OrdinalIgnoreCase)
                    || string.Equals(dir, Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), StringComparison.OrdinalIgnoreCase);

                AddMatchingLnks(dir, files, seen);
                if (isPrograms)
                {
                    string sub = Path.Combine(dir, "海豚加速器");
                    if (Directory.Exists(sub))
                    {
                        AddMatchingLnks(sub, files, seen);
                    }
                }
            }
            return files;
        }

        private static void AddDirIfExists(List<string> list, string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], dir, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
            list.Add(dir);
        }

        private static void AddMatchingLnks(string dir, List<string> output, HashSet<string> seen)
        {
            try
            {
                string[] lnks = Directory.GetFiles(dir, "*.lnk");
                for (int i = 0; i < lnks.Length; i++)
                {
                    string full = lnks[i];
                    if (seen.Contains(full))
                    {
                        continue;
                    }
                    seen.Add(full);
                    output.Add(full);
                }
            }
            catch
            {
            }
        }

        public static ShortcutLinkStatus GetStatus(string ourExePath, string dolphinExePath)
        {
            ShortcutLinkStatus status = new ShortcutLinkStatus();
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
            {
                return status;
            }

            object shell = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                List<string> candidates = DiscoverCandidateShortcuts();
                for (int i = 0; i < candidates.Count; i++)
                {
                    string lnkPath = candidates[i];
                    object shortcut = null;
                    try
                    {
                        shortcut = shellType.InvokeMember(
                            "CreateShortcut",
                            BindingFlags.InvokeMethod,
                            null,
                            shell,
                            new object[] { lnkPath });
                        if (shortcut == null)
                        {
                            continue;
                        }

                        string target = GetStringProp(shortcut, "TargetPath");
                        string args = GetStringProp(shortcut, "Arguments");

                        if (IsUninstallTarget(target))
                        {
                            continue;
                        }

                        bool pointsToDolphin = IsSameOrNamedExe(target, dolphinExePath, "DolphinQ.exe");
                        bool pointsToUs = !string.IsNullOrEmpty(ourExePath)
                            && string.Equals(NormalizePath(target), NormalizePath(ourExePath), StringComparison.OrdinalIgnoreCase);

                        if (pointsToUs && args.IndexOf(LaunchDolphinArg, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            status.TotalFound++;
                            status.LinkedCount++;
                            status.LinkedPaths.Add(lnkPath);
                        }
                        else if (pointsToDolphin)
                        {
                            status.TotalFound++;
                            status.UnlinkedCount++;
                            status.UnlinkedPaths.Add(lnkPath);
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        if (shortcut != null)
                        {
                            try { Marshal.ReleaseComObject(shortcut); } catch { }
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (shell != null)
                {
                    try { Marshal.ReleaseComObject(shell); } catch { }
                }
            }

            return status;
        }

        public static bool BindAll(string ourExePath, string dolphinExePath, out string summary)
        {
            if (string.IsNullOrEmpty(ourExePath) || !File.Exists(ourExePath))
            {
                summary = "未找到海豚自动暂停程序路径";
                return false;
            }
            if (string.IsNullOrEmpty(dolphinExePath) || !File.Exists(dolphinExePath))
            {
                summary = "未找到海豚加速器 (DolphinQ.exe)";
                return false;
            }

            ShortcutLinkStatus status = GetStatus(ourExePath, dolphinExePath);
            if (status.TotalFound == 0)
            {
                summary = "未在桌面/开始菜单/任务栏找到海豚加速器快捷方式";
                return false;
            }

            List<string> all = new List<string>();
            all.AddRange(status.UnlinkedPaths);
            all.AddRange(status.LinkedPaths);

            string dolphinDir = Path.GetDirectoryName(dolphinExePath);
            string iconLoc = dolphinExePath + ",0";

            int updated = 0;
            List<string> errors = new List<string>();
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                for (int i = 0; i < all.Count; i++)
                {
                    string lnkPath = all[i];
                    object shortcut = null;
                    try
                    {
                        shortcut = shellType.InvokeMember(
                            "CreateShortcut",
                            BindingFlags.InvokeMethod,
                            null,
                            shell,
                            new object[] { lnkPath });
                        SetStringProp(shortcut, "TargetPath", ourExePath);
                        SetStringProp(shortcut, "Arguments", LaunchDolphinArg);
                        SetStringProp(shortcut, "WorkingDirectory", dolphinDir);
                        SetStringProp(shortcut, "IconLocation", iconLoc);
                        shortcut.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                        updated++;
                    }
                    catch (Exception ex)
                    {
                        errors.Add(Path.GetFileName(lnkPath) + ": " + ex.Message);
                    }
                    finally
                    {
                        if (shortcut != null)
                        {
                            try { Marshal.ReleaseComObject(shortcut); } catch { }
                        }
                    }
                }
            }
            finally
            {
                if (shell != null)
                {
                    try { Marshal.ReleaseComObject(shell); } catch { }
                }
            }

            if (errors.Count > 0)
            {
                summary = string.Format("已绑定 {0}/{1} 个快捷方式，失败: {2}", updated, all.Count, string.Join("; ", errors.ToArray()));
                return updated > 0 && errors.Count == 0;
            }
            summary = string.Format("已成功绑定 {0} 个海豚快捷方式（保持原图标）", updated);
            return true;
        }

        public static bool UnbindAll(string ourExePath, string dolphinExePath, out string summary)
        {
            if (string.IsNullOrEmpty(dolphinExePath) || !File.Exists(dolphinExePath))
            {
                summary = "未找到海豚加速器 (DolphinQ.exe)";
                return false;
            }

            ShortcutLinkStatus status = GetStatus(ourExePath, dolphinExePath);
            if (status.LinkedCount == 0)
            {
                summary = "当前没有已绑定的海豚快捷方式";
                return true;
            }

            string dolphinDir = Path.GetDirectoryName(dolphinExePath);
            int restored = 0;
            List<string> errors = new List<string>();
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                for (int i = 0; i < status.LinkedPaths.Count; i++)
                {
                    string lnkPath = status.LinkedPaths[i];
                    object shortcut = null;
                    try
                    {
                        shortcut = shellType.InvokeMember(
                            "CreateShortcut",
                            BindingFlags.InvokeMethod,
                            null,
                            shell,
                            new object[] { lnkPath });
                        SetStringProp(shortcut, "TargetPath", dolphinExePath);
                        SetStringProp(shortcut, "Arguments", string.Empty);
                        SetStringProp(shortcut, "WorkingDirectory", dolphinDir);
                        SetStringProp(shortcut, "IconLocation", ",0");
                        shortcut.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                        restored++;
                    }
                    catch (Exception ex)
                    {
                        errors.Add(Path.GetFileName(lnkPath) + ": " + ex.Message);
                    }
                    finally
                    {
                        if (shortcut != null)
                        {
                            try { Marshal.ReleaseComObject(shortcut); } catch { }
                        }
                    }
                }
            }
            finally
            {
                if (shell != null)
                {
                    try { Marshal.ReleaseComObject(shell); } catch { }
                }
            }

            if (errors.Count > 0)
            {
                summary = string.Format("已还原 {0}/{1} 个快捷方式，失败: {2}", restored, status.LinkedPaths.Count, string.Join("; ", errors.ToArray()));
                return false;
            }
            summary = string.Format("已还原 {0} 个海豚快捷方式为原始直连", restored);
            return true;
        }

        private static bool IsUninstallTarget(string targetPath)
        {
            if (string.IsNullOrEmpty(targetPath))
            {
                return false;
            }
            string file = Path.GetFileName(targetPath);
            return file.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsSameOrNamedExe(string targetPath, string expectedExePath, string fallbackFileName)
        {
            if (string.IsNullOrEmpty(targetPath))
            {
                return false;
            }
            string normTarget = NormalizePath(targetPath);
            if (!string.IsNullOrEmpty(expectedExePath)
                && string.Equals(normTarget, NormalizePath(expectedExePath), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            string name = Path.GetFileName(normTarget);
            return string.Equals(name, fallbackFileName, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return string.Empty;
            }
            try
            {
                return Path.GetFullPath(path.Trim().Trim('"'));
            }
            catch
            {
                return path.Trim().Trim('"');
            }
        }

        private static string GetStringProp(object comObj, string name)
        {
            object val = comObj.GetType().InvokeMember(name, BindingFlags.GetProperty, null, comObj, null);
            return val != null ? val.ToString() : string.Empty;
        }

        private static void SetStringProp(object comObj, string name, string value)
        {
            comObj.GetType().InvokeMember(name, BindingFlags.SetProperty, null, comObj, new object[] { value ?? string.Empty });
        }
    }
}
