using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DolphinAutoPause
{
    static class Program
    {
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [STAThread]
        static int Main(string[] args)
        {
            Logger.Initialize(AppDomain.CurrentDomain.BaseDirectory);

            string diagOut = GetArgValue(args, "--diag-out=");
            string selfTestOut = GetArgValue(args, "--self-test-out=");
            string stopNowOut = GetArgValue(args, "--stop-now-out=");
            string outFile = GetArgValue(args, "--out=");
            bool minimized = HasArg(args, "--minimized");
            bool launchDolphin = HasArg(args, ShortcutLinker.LaunchDolphinArg);
            bool bindShortcuts = HasArg(args, "--bind-shortcuts");
            bool unbindShortcuts = HasArg(args, "--unbind-shortcuts");

            if (!string.IsNullOrEmpty(selfTestOut))
            {
                string report;
                bool ok = SelfTest.RunAll(out report);
                WriteReportFile(selfTestOut, report);
                return ok ? 0 : 1;
            }

            if (bindShortcuts || unbindShortcuts)
            {
                try
                {
                    AppConfig scCfg = AppConfig.Load();
                    string dolphinExe = DolphinStateMonitor.FindInstalledDolphinExe(scCfg.DolphinInstallDir);
                    string summary;
                    bool ok = bindShortcuts
                        ? ShortcutLinker.BindAll(Application.ExecutablePath, dolphinExe, out summary)
                        : ShortcutLinker.UnbindAll(Application.ExecutablePath, dolphinExe, out summary);
                    Logger.Info(summary);
                    if (!string.IsNullOrEmpty(outFile))
                    {
                        WriteReportFile(outFile, summary);
                    }
                    else if (!string.IsNullOrEmpty(diagOut))
                    {
                        WriteReportFile(diagOut, summary);
                    }
                    return ok ? 0 : 1;
                }
                catch (Exception ex)
                {
                    string err = "SHORTCUT ERROR: " + ex.Message;
                    Logger.Error(err);
                    if (!string.IsNullOrEmpty(outFile))
                    {
                        WriteReportFile(outFile, err);
                    }
                    return 1;
                }
            }

            if (!string.IsNullOrEmpty(stopNowOut))
            {
                try
                {
                    AppConfig sCfg = AppConfig.Load();
                    string modeArg = GetArgValue(args, "--mode=");
                    string stopMode = string.IsNullOrEmpty(modeArg) ? sCfg.StopMode : modeArg;
                    DolphinStateMonitor sMon = new DolphinStateMonitor(sCfg.DolphinInstallDir);
                    StopResult sr = DolphinStopper.StopAcceleration(sMon, sCfg.RestoreWindowStateAfterStop, stopMode, 0);
                    string text = string.Format("Success={0} Status={1} Mode={2} Message={3}", sr.Success, sr.Status, stopMode, sr.Message);
                    Logger.Info("[CLI stop-now] " + text);
                    WriteReportFile(stopNowOut, text);
                    return sr.Success ? 0 : 1;
                }
                catch (Exception ex)
                {
                    string err = "STOP-NOW ERROR: " + ex.ToString();
                    Logger.Error(err);
                    WriteReportFile(stopNowOut, err);
                    return 1;
                }
            }

            if (!string.IsNullOrEmpty(diagOut))
            {
                try
                {
                    AppConfig diagCfg = AppConfig.Load();
                    DolphinStateMonitor diagMon = new DolphinStateMonitor(diagCfg.DolphinInstallDir);
                    string report = SelfTest.RunLiveDiagnostics(diagCfg, diagMon);
                    WriteReportFile(diagOut, report);
                    return 0;
                }
                catch (Exception ex)
                {
                    WriteReportFile(diagOut, "DIAG ERROR: " + ex.ToString());
                    return 1;
                }
            }

            // Launch DolphinQ FIRST so clicking the shortcut opens Dolphin with zero delay.
            if (launchDolphin)
            {
                LaunchDolphinImmediate(args);
                minimized = true;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\DolphinAutoPause_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    // When invoked via Dolphin shortcut, stay silent without popping up our settings UI.
                    if (!launchDolphin)
                    {
                        Win32.PostMessage(HWND_BROADCAST, TrayApp.WM_SHOWME, IntPtr.Zero, IntPtr.Zero);
                    }
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    Exception ex = e.ExceptionObject as Exception;
                    Logger.Error("未捕获异常", ex);
                };
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    Logger.Error("UI 线程异常", e.Exception);
                };

                AppConfig config = AppConfig.Load();
                if (config.WatchedGames.Count == 0)
                {
                    int added;
                    GameScanner.EnrichAndMergeGames(config, out added);
                    config.Save();
                    Logger.Info(string.Format("首次启动自动扫描游戏完成，已添加 {0} 项", added));
                }
                else
                {
                    int added;
                    bool modified = GameScanner.EnrichAndMergeGames(config, out added);
                    if (modified)
                    {
                        config.Save();
                        Logger.Info(added > 0
                            ? string.Format("启动增量扫描新增 {0} 款游戏并同步中文名与封面", added)
                            : "已同步游戏中文名与本地封面");
                    }
                }

                DolphinStateMonitor monitor = new DolphinStateMonitor(config.DolphinInstallDir);
                AutoPauseEngine engine = new AutoPauseEngine(config, monitor, launchDolphin);
                TrayApp app = new TrayApp(config, monitor, engine, minimized);
                Application.Run(app);
            }
            return 0;
        }

        private static void LaunchDolphinImmediate(string[] args)
        {
            string dolphinExe = DolphinStateMonitor.FindInstalledDolphinExe(string.Empty);
            if (string.IsNullOrEmpty(dolphinExe))
            {
                try
                {
                    AppConfig cfg = AppConfig.Load();
                    dolphinExe = DolphinStateMonitor.FindInstalledDolphinExe(cfg.DolphinInstallDir);
                }
                catch
                {
                }
            }

            if (string.IsNullOrEmpty(dolphinExe) || !File.Exists(dolphinExe))
            {
                Logger.Warn("伴随启动失败：未找到海豚加速器 (DolphinQ.exe)");
                return;
            }

            List<string> forwarded = new List<string>();
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i];
                    if (string.IsNullOrEmpty(a))
                    {
                        continue;
                    }
                    if (string.Equals(a, ShortcutLinker.LaunchDolphinArg, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (a.IndexOf(' ') >= 0 && !a.StartsWith("\""))
                    {
                        forwarded.Add("\"" + a + "\"");
                    }
                    else
                    {
                        forwarded.Add(a);
                    }
                }
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = dolphinExe;
                psi.Arguments = string.Join(" ", forwarded.ToArray());
                psi.WorkingDirectory = Path.GetDirectoryName(dolphinExe);
                psi.UseShellExecute = true;
                Process.Start(psi);
                Logger.Info("已随快捷方式启动海豚加速器: " + dolphinExe);
            }
            catch (Exception ex)
            {
                Logger.Error("启动海豚加速器失败", ex);
            }
        }

        private static bool HasArg(string[] args, string flag)
        {
            if (args == null)
            {
                return false;
            }
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetArgValue(string[] args, string prefix)
        {
            if (args == null)
            {
                return string.Empty;
            }
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != null && args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i].Substring(prefix.Length).Trim('"');
                }
            }
            return string.Empty;
        }

        private static void WriteReportFile(string path, string content)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(path, content ?? string.Empty, new UTF8Encoding(false));
            }
            catch
            {
            }
        }
    }
}
