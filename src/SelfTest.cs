using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace DolphinAutoPause
{
    public static class SelfTest
    {
        public static bool RunAll(out string report)
        {
            StringBuilder sb = new StringBuilder();
            int passed = 0;
            int failed = 0;

            RunCase("StopIconDetector synthetic DPI 1.0x/1.5x/2.0x (x=413 & x=599)", sb, ref passed, ref failed, TestDetectorPositive);
            RunCase("StopIconDetector negative (solid red banner / gradient art)", sb, ref passed, ref failed, TestDetectorNegative);
            RunCase("DolphinStateMonitor log parser & rotation", sb, ref passed, ref failed, TestLogParser);
            RunCase("AutoPauseEngine state machine transitions", sb, ref passed, ref failed, TestStateMachine);
            RunCase("GameScanner exclusions & installed Steam scan", sb, ref passed, ref failed, TestGameScanner);
            RunCase("AutoPauseEngine exit-with-Dolphin lifecycle", sb, ref passed, ref failed, TestExitWithDolphin);
            RunCase("Win32 fast process snapshot & IsProcessAlive", sb, ref passed, ref failed, TestFastProcessApi);
            RunCase("AutoPauseEngine adaptive polling & deltaSeconds", sb, ref passed, ref failed, TestAdaptivePollingAndDelta);
            RunCase("StopMode config normalization & user idle API", sb, ref passed, ref failed, TestStopModeConfigAndIdleApi);
            RunCase("GameScanner Chinese localization & local Steam covers", sb, ref passed, ref failed, TestChineseLocalizationAndCovers);

            sb.AppendLine();
            sb.AppendLine(string.Format("SUMMARY: passed={0}, failed={1} -> {2}",
                passed, failed, failed == 0 ? "ALL PASS" : "FAILED"));
            report = sb.ToString();
            return failed == 0;
        }

        public static string RunLiveDiagnostics(AppConfig config, DolphinStateMonitor monitor)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== 海豚自动暂停 实时诊断报告 ===");
            sb.AppendLine("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

            DolphinSnapshot snap = monitor.Refresh();
            sb.AppendLine(string.Format("DolphinRunning: {0}, PID: {1}", snap.IsRunning, snap.ProcessId));
            sb.AppendLine(string.Format("InstallDir: {0}", snap.InstallDir));
            sb.AppendLine(string.Format("LogPath: {0}, Accessible: {1}, Error: {2}", snap.LogPath, snap.LogAccessible, snap.LogError));
            sb.AppendLine(string.Format("DolphinState: {0} ({1}), ActiveGameId: '{2}'", snap.State, snap.GetStateDisplayText(), snap.ActiveGameId));
            sb.AppendLine(string.Format("LastEventTime: {0}", snap.LastEventTime.HasValue ? snap.LastEventTime.Value.ToString("yyyy-MM-dd HH:mm:ss.fff") : "none"));
            sb.AppendLine(string.Format("MainWindowHandle: 0x{0:X}, BlockingPopupTitle: '{1}'", snap.MainWindowHandle.ToInt64(), snap.BlockingPopupTitle));
            IntPtr trayHwnd = snap.IsRunning ? DolphinStopper.FindDolphinTrayWindow(snap.ProcessId) : IntPtr.Zero;
            sb.AppendLine(string.Format("TrayMsgWindow: 0x{0:X}", trayHwnd.ToInt64()));

            if (snap.MainWindowHandle != IntPtr.Zero)
            {
                double dpi = Win32.GetWindowDpiScale(snap.MainWindowHandle);
                Win32.RECT r;
                Win32.GetWindowRect(snap.MainWindowHandle, out r);
                sb.AppendLine(string.Format("WindowRect: ({0},{1},{2},{3}) DpiScale: {4:F2}", r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, dpi));

                string method;
                using (Bitmap bmp = DolphinStopper.CaptureWindowBitmap(snap.MainWindowHandle, out method))
                {
                    if (bmp == null)
                    {
                        sb.AppendLine("Capture: FAILED (null)");
                    }
                    else
                    {
                        bool uniform = DolphinStopper.IsMostlyUniform(bmp);
                        sb.AppendLine(string.Format("Capture: OK method={0} size={1}x{2} uniform={3}", method, bmp.Width, bmp.Height, uniform));
                        StopButtonDetectionResult det = StopIconDetector.FindStopButton(bmp, dpi, null);
                        sb.AppendLine(string.Format("StopIconScan(current page): Found={0} pos=({1},{2}) conf={3:P0} [{4}]",
                            det.Found, det.ClientX, det.ClientY, det.Confidence, det.Reason));
                    }
                }
            }
            else
            {
                sb.AppendLine("Capture: SKIPPED (no main window handle)");
            }

            List<WatchedGameItem> scanned = GameScanner.ScanAllInstalledGames();
            bool hasWallpaper = false;
            bool hasBf6 = false;
            bool hasCs2 = false;
            for (int i = 0; i < scanned.Count; i++)
            {
                string pn = scanned[i].ProcessName.ToLowerInvariant();
                if (pn.Contains("wallpaper")) hasWallpaper = true;
                if (pn == "bf6") hasBf6 = true;
                if (pn == "cs2") hasCs2 = true;
            }
            sb.AppendLine(string.Format("GameScan count={0}, hasBf6={1}, hasCs2={2}, hasWallpaper(should be False)={3}",
                scanned.Count, hasBf6, hasCs2, hasWallpaper));
            sb.AppendLine(string.Format("Config v{0} WatchedGames={1}, AutoPauseEnabled={2}, StopMode={3}, ClickWaitIdleSeconds={4}, GraceSeconds={5}, PollIntervalSeconds={6}, ExitWithDolphin={7}",
                config.ConfigVersion, config.WatchedGames.Count, config.AutoPauseEnabled, config.StopMode, config.ClickWaitIdleSeconds, config.GracePeriodSeconds, config.PollIntervalSeconds, config.ExitWithDolphin));

            string dolphinExe = DolphinStateMonitor.FindInstalledDolphinExe(config.DolphinInstallDir);
            ShortcutLinkStatus scStatus = ShortcutLinker.GetStatus(System.Windows.Forms.Application.ExecutablePath, dolphinExe);
            sb.AppendLine(string.Format("ShortcutsLinked={0}/{1}", scStatus.LinkedCount, scStatus.TotalFound));
            return sb.ToString();
        }

        private delegate string TestAction();

        private static void RunCase(string name, StringBuilder sb, ref int passed, ref int failed, TestAction action)
        {
            try
            {
                string detail = action();
                passed++;
                sb.AppendLine(string.Format("[PASS] {0}: {1}", name, detail));
            }
            catch (Exception ex)
            {
                failed++;
                sb.AppendLine(string.Format("[FAIL] {0}: {1}", name, ex.Message));
            }
        }

        private static string TestDetectorPositive()
        {
            double[] dpis = new double[] { 1.0, 1.5, 2.0 };
            double[] xs = new double[] { 413.0, 599.0 };
            double logY = 390.0;
            double maxErr = 0.0;

            for (int di = 0; di < dpis.Length; di++)
            {
                double dpi = dpis[di];
                for (int xi = 0; xi < xs.Length; xi++)
                {
                    double logX = xs[xi];
                    using (Bitmap f1 = RenderSyntheticDolphin(dpi, logX, logY, 0f))
                    using (Bitmap f2 = RenderSyntheticDolphin(dpi, logX, logY, 35f))
                    {
                        StopButtonDetectionResult res = StopIconDetector.FindStopButton(f1, dpi, f2);
                        if (!res.Found)
                        {
                            throw new Exception(string.Format("Missed stop icon at dpi={0} x={1}: {2}", dpi, logX, res.Reason));
                        }
                        double expectedX = logX * dpi;
                        double expectedY = logY * dpi;
                        double err = Math.Sqrt(Math.Pow(res.ClientX - expectedX, 2) + Math.Pow(res.ClientY - expectedY, 2));
                        if (err > maxErr) maxErr = err;
                        if (err > 2.5)
                        {
                            throw new Exception(string.Format("Position error too large at dpi={0} x={1}: err={2:F2}px ({3},{4}) vs ({5},{6})",
                                dpi, logX, err, res.ClientX, res.ClientY, expectedX, expectedY));
                        }
                    }
                }
            }
            return string.Format("6/6 detected, maxError={0:F2}px", maxErr);
        }

        private static string TestDetectorNegative()
        {
            using (Bitmap bmp = new Bitmap(2400, 1476, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(20, 22, 32));
                using (LinearGradientBrush br = new LinearGradientBrush(
                    new Rectangle(600, 350, 900, 700),
                    Color.FromArgb(255, 220, 75, 65),
                    Color.FromArgb(255, 110, 30, 45),
                    LinearGradientMode.ForwardDiagonal))
                {
                    g.FillRectangle(br, 600, 350, 900, 700);
                }
                using (SolidBrush red = new SolidBrush(Color.FromArgb(255, 255, 106, 85)))
                {
                    g.FillEllipse(red, 800, 740, 36, 36);
                }
                using (SolidBrush white = new SolidBrush(Color.FromArgb(255, 245, 245, 245)))
                {
                    g.FillRectangle(white, 900, 760, 140, 40);
                }

                StopButtonDetectionResult res = StopIconDetector.FindStopButton(bmp, 2.0, bmp);
                if (res.Found)
                {
                    throw new Exception(string.Format("False positive at ({0},{1}) [{2}]", res.ClientX, res.ClientY, res.Reason));
                }
            }
            return "0 false positives";
        }

        private static Bitmap RenderSyntheticDolphin(double dpi, double stopLogX, double stopLogY, float ringAngle)
        {
            int w = (int)Math.Round(1200 * dpi);
            int h = (int)Math.Round(738 * dpi);
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(24, 24, 38));

                using (SolidBrush art = new SolidBrush(Color.FromArgb(180, 140, 48, 42)))
                {
                    g.FillRectangle(art, (int)(120 * dpi), (int)(120 * dpi), (int)(520 * dpi), (int)(200 * dpi));
                }

                // Dark glass pill button (64x64 logical).
                float cx = (float)(stopLogX * dpi);
                float cy = (float)(stopLogY * dpi);
                float pillR = (float)(32.0 * dpi);
                using (SolidBrush pill = new SolidBrush(Color.FromArgb(255, 52, 54, 62)))
                {
                    g.FillEllipse(pill, cx - pillR, cy - pillR, pillR * 2, pillR * 2);
                }
                using (Pen pillBorder = new Pen(Color.FromArgb(100, 255, 255, 255), (float)(1.0 * dpi)))
                {
                    g.DrawEllipse(pillBorder, cx - pillR, cy - pillR, pillR * 2, pillR * 2);
                }

                // Rotating stopring.png arc (~r=12.5 logical).
                GraphicsState st = g.Save();
                g.TranslateTransform(cx, cy);
                g.RotateTransform(ringAngle);
                using (Pen spin = new Pen(Color.FromArgb(220, 255, 255, 255), (float)(2.0 * dpi)))
                {
                    float sr = (float)(12.5 * dpi);
                    g.DrawArc(spin, -sr, -sr, sr * 2, sr * 2, 0, 130);
                }
                g.Restore(st);

                // Actual live DolphinQ stop_acc_icon.svg: pure white square core (#FFFFFF ~6x6 logical).
                using (SolidBrush sq = new SolidBrush(Color.FromArgb(255, 245, 245, 245)))
                {
                    float half = (float)(3.2 * dpi);
                    g.FillRectangle(sq, cx - half, cy - half, half * 2, half * 2);
                }
            }
            return bmp;
        }

        private static string TestLogParser()
        {
            string[] linesStart = new string[]
            {
                "[2026-12-24 21:34:43.623] [rotating] [info] execute accelerate mode is 6",
                "[2026-12-24 21:34:43.696] [rotating] [info] network log:[2026-12-24 21:34:43.696] [proxy] [info] proxy start, version:2.5.7, http1_pipeline_build:5, mode:6, id:1207",
                "[2026-12-24 21:34:46.218] [rotating] [info] current eventid 2 event ADDROUTED mode 6 add route time 2555"
            };
            DolphinSnapshot s1 = DolphinStateMonitor.ParseLogLinesForTest(linesStart);
            if (s1.State != DolphinState.Accelerating || s1.ActiveGameId != "1207")
            {
                throw new Exception(string.Format("Expected Accelerating/1207, got {0}/{1}", s1.State, s1.ActiveGameId));
            }

            List<string> linesStop = new List<string>(linesStart);
            linesStop.Add("[2026-12-24 22:55:30.513] [rotating] [info] receive user stop action");
            DolphinSnapshot s2 = DolphinStateMonitor.ParseLogLinesForTest(linesStop);
            if (s2.State != DolphinState.Stopping)
            {
                throw new Exception("Expected Stopping, got " + s2.State);
            }

            linesStop.Add("[2026-12-24 22:55:33.290] [rotating] [info] current eventid 2 event ACTIVEDISCONNECTED mode 6");
            linesStop.Add("[2026-12-24 22:55:33.316] [rotating] [info] =======================> ilde 0");
            DolphinSnapshot s3 = DolphinStateMonitor.ParseLogLinesForTest(linesStop);
            if (s3.State != DolphinState.Idle || !string.IsNullOrEmpty(s3.ActiveGameId))
            {
                throw new Exception(string.Format("Expected Idle/empty, got {0}/{1}", s3.State, s3.ActiveGameId));
            }

            // Test rotation / truncation with temp file.
            string tmpDir = Path.Combine(Path.GetTempPath(), "dolphin_autopause_test_" + Guid.NewGuid().ToString("N"));
            string logDir = Path.Combine(tmpDir, "log");
            Directory.CreateDirectory(logDir);
            try
            {
                string logPath = Path.Combine(logDir, "accelerator.log");
                File.WriteAllLines(logPath, linesStart, Encoding.UTF8);
                DolphinStateMonitor mon = new DolphinStateMonitor(tmpDir);
                DolphinSnapshot r1 = mon.Refresh();
                if (!r1.LogAccessible)
                {
                    throw new Exception("Temp log not accessible");
                }
                // Truncate file to simulate rotation.
                File.WriteAllText(logPath, "[2026-12-24 23:00:00.000] [rotating] [info] =======================> ilde 0\r\n", Encoding.UTF8);
                DolphinSnapshot r2 = mon.Refresh();
                if (!r2.LogAccessible)
                {
                    throw new Exception("Truncated temp log not accessible");
                }
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch { }
            }

            return "start->ADDROUTED(1207)->Stopping->Idle + truncation OK";
        }

        private static string TestStateMachine()
        {
            AppConfig cfg = new AppConfig();
            cfg.AutoPauseEnabled = true;
            cfg.GracePeriodSeconds = 3;
            DolphinStateMonitor mon = new DolphinStateMonitor(string.Empty);
            AutoPauseEngine eng = new AutoPauseEngine(cfg, mon);

            DolphinSnapshot idle = new DolphinSnapshot();
            idle.IsRunning = true;
            idle.State = DolphinState.Idle;

            DolphinSnapshot acc = new DolphinSnapshot();
            acc.IsRunning = true;
            acc.State = DolphinState.Accelerating;
            acc.ActiveGameId = "1207";

            List<WatchedGameItem> noGames = new List<WatchedGameItem>();
            List<WatchedGameItem> bf6 = new List<WatchedGameItem>();
            bf6.Add(new WatchedGameItem("bf6", "Battlefield 6", "Steam", true));

            eng.StepStateMachine(idle, noGames, false);
            if (eng.GetSnapshot().State != EngineState.Idle) throw new Exception("Expected Idle");

            eng.StepStateMachine(acc, noGames, false);
            if (eng.GetSnapshot().State != EngineState.WaitingForGame) throw new Exception("Expected WaitingForGame");

            eng.StepStateMachine(acc, bf6, false);
            if (eng.GetSnapshot().State != EngineState.InGame) throw new Exception("Expected InGame");

            eng.StepStateMachine(acc, noGames, false);
            if (eng.GetSnapshot().State != EngineState.Countdown || eng.GetSnapshot().CountdownRemaining != 3)
                throw new Exception("Expected Countdown(3)");

            // Tick down 2 seconds then relaunch game -> should cancel countdown.
            eng.StepStateMachine(acc, noGames, false);
            eng.StepStateMachine(acc, noGames, false);
            eng.StepStateMachine(acc, bf6, false);
            if (eng.GetSnapshot().State != EngineState.InGame) throw new Exception("Expected relaunch cancel -> InGame");

            // Exit game again and wait full countdown.
            bool trigger = eng.StepStateMachine(acc, noGames, false);
            if (trigger) throw new Exception("Should not trigger immediately");
            trigger = eng.StepStateMachine(acc, noGames, false);
            if (trigger) throw new Exception("Should not trigger at 2s");
            trigger = eng.StepStateMachine(acc, noGames, false);
            if (trigger) throw new Exception("Should not trigger at 1s");
            trigger = eng.StepStateMachine(acc, noGames, false);
            if (!trigger || eng.GetSnapshot().State != EngineState.Stopping)
                throw new Exception("Expected trigger at 0s -> Stopping");

            return "Idle->Waiting->InGame->Countdown->RelaunchCancel->InGame->Countdown->Trigger OK";
        }

        private static string TestGameScanner()
        {
            string[] shouldExclude = new string[] { "wallpaper32", "wallpaper64", "EAAntiCheat.GameServiceLauncher", "vconsole2", "unins000" };
            for (int i = 0; i < shouldExclude.Length; i++)
            {
                if (!GameScanner.IsExcludedProcessName(shouldExclude[i]))
                {
                    throw new Exception("Should be excluded: " + shouldExclude[i]);
                }
            }

            string[] shouldAllow = new string[] { "bf6", "cs2", "r5apex", "TslGame" };
            for (int i = 0; i < shouldAllow.Length; i++)
            {
                if (GameScanner.IsExcludedProcessName(shouldAllow[i]))
                {
                    throw new Exception("Should be allowed: " + shouldAllow[i]);
                }
            }

            List<WatchedGameItem> scanned = GameScanner.ScanAllInstalledGames();
            for (int i = 0; i < scanned.Count; i++)
            {
                if (scanned[i].ProcessName.ToLowerInvariant().Contains("wallpaper"))
                {
                    throw new Exception("Wallpaper Engine leaked into scan results: " + scanned[i].ProcessName);
                }
            }
            return string.Format("exclusions OK, scanned={0} games", scanned.Count);
        }

        private static string TestExitWithDolphin()
        {
            AppConfig cfg = new AppConfig();
            cfg.AutoPauseEnabled = true;
            cfg.ExitWithDolphin = true;
            cfg.ExitDelaySeconds = 3;

            DolphinStateMonitor mon = new DolphinStateMonitor(string.Empty);
            AutoPauseEngine eng = new AutoPauseEngine(cfg, mon, false);
            bool exitFired = false;
            eng.AutoExitRequested += delegate() { exitFired = true; };

            DolphinSnapshot notRun = new DolphinSnapshot();
            notRun.IsRunning = false;
            notRun.State = DolphinState.NotRunning;

            DolphinSnapshot runningIdle = new DolphinSnapshot();
            runningIdle.IsRunning = true;
            runningIdle.State = DolphinState.Idle;

            List<WatchedGameItem> noGames = new List<WatchedGameItem>();

            // 1. Opened manually without Dolphin: must stay open.
            for (int i = 0; i < 10; i++)
            {
                eng.StepStateMachine(notRun, noGames, false);
            }
            if (exitFired)
            {
                throw new Exception("Should NOT auto-exit when opened manually without Dolphin");
            }

            // 2. Dolphin runs, closes briefly (2 ticks), then restarts: counter must reset.
            eng.StepStateMachine(runningIdle, noGames, false);
            eng.StepStateMachine(notRun, noGames, false);
            eng.StepStateMachine(notRun, noGames, false);
            if (exitFired)
            {
                throw new Exception("Auto-exited too early before ExitDelaySeconds");
            }
            eng.StepStateMachine(runningIdle, noGames, false);

            // 3. Dolphin exits for ExitDelaySeconds (3 ticks): must fire AutoExitRequested.
            eng.StepStateMachine(notRun, noGames, false);
            eng.StepStateMachine(notRun, noGames, false);
            if (exitFired)
            {
                throw new Exception("Counter did not reset after Dolphin restarted");
            }
            eng.StepStateMachine(notRun, noGames, false);
            if (!exitFired)
            {
                throw new Exception("Expected AutoExitRequested after 3 consecutive not-running ticks");
            }

            return "manual stay-open + restart reset + 3s exit trigger OK";
        }

        private static string TestFastProcessApi()
        {
            int selfPid = System.Diagnostics.Process.GetCurrentProcess().Id;
            if (!Win32.IsProcessAlive(selfPid))
            {
                throw new Exception("IsProcessAlive returned false for current PID " + selfPid);
            }
            if (Win32.IsProcessAlive(999999))
            {
                throw new Exception("IsProcessAlive returned true for bogus PID 999999");
            }

            List<Win32.FastProcessEntry> list = Win32.EnumerateProcessesFast();
            if (list.Count < 10)
            {
                throw new Exception("EnumerateProcessesFast returned suspiciously few processes: " + list.Count);
            }
            bool foundSelf = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Pid == selfPid)
                {
                    foundSelf = true;
                    break;
                }
            }
            if (!foundSelf)
            {
                throw new Exception("EnumerateProcessesFast did not find current PID " + selfPid);
            }
            return string.Format("IsProcessAlive OK, snapshot={0} procs, foundSelf=True", list.Count);
        }

        private static string TestAdaptivePollingAndDelta()
        {
            AppConfig cfg = new AppConfig();
            cfg.AutoPauseEnabled = true;
            cfg.GracePeriodSeconds = 30;
            cfg.PollIntervalSeconds = 10;
            cfg.ExitWithDolphin = true;
            cfg.ExitDelaySeconds = 5;

            DolphinStateMonitor mon = new DolphinStateMonitor(string.Empty);
            AutoPauseEngine eng = new AutoPauseEngine(cfg, mon, false);
            bool exitFired = false;
            eng.AutoExitRequested += delegate() { exitFired = true; };

            DolphinSnapshot idle = new DolphinSnapshot();
            idle.IsRunning = true;
            idle.State = DolphinState.Idle;

            DolphinSnapshot acc = new DolphinSnapshot();
            acc.IsRunning = true;
            acc.State = DolphinState.Accelerating;
            acc.ActiveGameId = "1207";

            DolphinSnapshot notRun = new DolphinSnapshot();
            notRun.IsRunning = false;
            notRun.State = DolphinState.NotRunning;

            List<WatchedGameItem> noGames = new List<WatchedGameItem>();
            List<WatchedGameItem> bf6 = new List<WatchedGameItem>();
            bf6.Add(new WatchedGameItem("bf6", "Battlefield 6", "Steam", true));

            eng.StepStateMachine(idle, noGames, false, 10);
            int idleMs = eng.GetRecommendedPollIntervalMs(false);
            if (idleMs < 15000)
            {
                throw new Exception("Expected Idle poll >= 15000ms, got " + idleMs);
            }

            eng.StepStateMachine(acc, bf6, false, 10);
            int inGameMs = eng.GetRecommendedPollIntervalMs(false);
            if (inGameMs != 10000)
            {
                throw new Exception("Expected InGame poll == 10000ms, got " + inGameMs);
            }

            // Game exits -> enters 30s countdown; 3 ticks of deltaSeconds=10 must trigger stop.
            bool t0 = eng.StepStateMachine(acc, noGames, false, 10);
            int cdMs = eng.GetRecommendedPollIntervalMs(false);
            if (t0 || cdMs != 1000)
            {
                throw new Exception("Expected Countdown poll == 1000ms, got " + cdMs);
            }
            if (eng.StepStateMachine(acc, noGames, false, 10)) throw new Exception("Triggered too early at 20s left");
            if (eng.StepStateMachine(acc, noGames, false, 10)) throw new Exception("Triggered too early at 10s left");
            if (!eng.StepStateMachine(acc, noGames, false, 10)) throw new Exception("Should trigger at 0s");

            // Dolphin exits -> 1 tick of deltaSeconds=5 must trigger AutoExitRequested.
            eng.StepStateMachine(notRun, noGames, false, 5);
            if (!exitFired)
            {
                throw new Exception("Expected AutoExitRequested with deltaSeconds=5");
            }
            return string.Format("intervals(idle={0}ms, game={1}ms, cd={2}ms) + delta OK", idleMs, inGameMs, cdMs);
        }

        private static string TestStopModeConfigAndIdleApi()
        {
            if (AppConfig.CurrentConfigVersion != 5)
            {
                throw new Exception("Expected CurrentConfigVersion == 5, got " + AppConfig.CurrentConfigVersion);
            }

            AppConfig cfg = new AppConfig();
            if (cfg.StopMode != AppConfig.StopModeSilentExit)
            {
                throw new Exception("Expected default StopMode == SilentExit, got " + cfg.StopMode);
            }
            if (cfg.ClickWaitIdleSeconds != 2)
            {
                throw new Exception("Expected default ClickWaitIdleSeconds == 2, got " + cfg.ClickWaitIdleSeconds);
            }

            cfg.StopMode = "BogusValue";
            cfg.ClickWaitIdleSeconds = -5;
            cfg.Normalize();
            if (cfg.StopMode != AppConfig.StopModeSilentExit)
            {
                throw new Exception("Invalid StopMode should normalize to SilentExit, got " + cfg.StopMode);
            }
            if (cfg.ClickWaitIdleSeconds != 0)
            {
                throw new Exception("ClickWaitIdleSeconds -5 should clamp to 0, got " + cfg.ClickWaitIdleSeconds);
            }

            cfg.StopMode = "keepwindowclick";
            cfg.ClickWaitIdleSeconds = 99;
            cfg.Normalize();
            if (cfg.StopMode != AppConfig.StopModeKeepWindowClick)
            {
                throw new Exception("Mixed-case keepwindowclick should normalize to KeepWindowClick, got " + cfg.StopMode);
            }
            if (cfg.ClickWaitIdleSeconds != 30)
            {
                throw new Exception("ClickWaitIdleSeconds 99 should clamp to 30, got " + cfg.ClickWaitIdleSeconds);
            }

            uint idleMs = Win32.GetUserIdleMs();
            return string.Format("v5 defaults + normalize/clamp OK, idleMs={0}", idleMs);
        }

        private static string TestChineseLocalizationAndCovers()
        {
            string bf6 = GameScanner.ResolveChineseDisplayName("2807960", "bf6", "Battlefield™ 6", null);
            if (bf6 != "战地风云 6")
            {
                throw new Exception("Expected '战地风云 6', got '" + bf6 + "'");
            }
            string r6 = GameScanner.ResolveChineseDisplayName(string.Empty, "RainbowSix", "RainbowSix(2002315)", null);
            if (r6 != "彩虹六号：围攻")
            {
                throw new Exception("Expected '彩虹六号：围攻', got '" + r6 + "'");
            }
            string cleaned = GameScanner.CleanGameDisplayName("无畏契约(2001715)");
            if (cleaned != "无畏契约")
            {
                throw new Exception("Expected '无畏契约', got '" + cleaned + "'");
            }

            List<WatchedGameItem> scanned = GameScanner.ScanAllInstalledGames();
            int steamTotal = 0;
            int steamChinese = 0;
            int steamCovers = 0;
            for (int i = 0; i < scanned.Count; i++)
            {
                WatchedGameItem item = scanned[i];
                if (string.Equals(item.Source, "Steam", StringComparison.OrdinalIgnoreCase))
                {
                    steamTotal++;
                    if (GameScanner.ContainsCjk(item.DisplayName))
                    {
                        steamChinese++;
                    }
                    if (!string.IsNullOrEmpty(item.CoverPath) && File.Exists(item.CoverPath))
                    {
                        steamCovers++;
                    }
                }
            }
            if (steamTotal > 0 && steamChinese < steamTotal)
            {
                throw new Exception(string.Format("Some Steam games lack Chinese names: {0}/{1}", steamChinese, steamTotal));
            }
            if (steamTotal > 0 && steamCovers < steamTotal)
            {
                throw new Exception(string.Format("Some Steam games lack local covers: {0}/{1}", steamCovers, steamTotal));
            }
            return string.Format("dict/cleanup OK, Steam Chinese={0}/{1}, Covers={2}/{1}", steamChinese, steamTotal, steamCovers);
        }
    }
}
