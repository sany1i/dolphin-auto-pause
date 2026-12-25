using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace DolphinAutoPause
{
    public class DolphinWindowInfo
    {
        public IntPtr MainHwnd { get; set; }
        public string BlockingPopupTitle { get; set; }

        public DolphinWindowInfo()
        {
            MainHwnd = IntPtr.Zero;
            BlockingPopupTitle = string.Empty;
        }
    }

    public class StopButtonDetectionResult
    {
        public bool Found { get; set; }
        public int ClientX { get; set; }
        public int ClientY { get; set; }
        public double Confidence { get; set; }
        public string Reason { get; set; }

        public StopButtonDetectionResult()
        {
            Reason = string.Empty;
        }
    }

    public enum StopStatus
    {
        Success,
        NotAccelerating,
        DolphinNotRunning,
        DesktopLocked,
        BlockedByPopup,
        WindowNotFound,
        ButtonNotFound,
        ClickNotEffective,
        Error
    }

    public class StopResult
    {
        public bool Success { get; set; }
        public StopStatus Status { get; set; }
        public string Message { get; set; }

        public StopResult(bool success, StopStatus status, string message)
        {
            Success = success;
            Status = status;
            Message = message ?? string.Empty;
        }
    }

    internal static class Win32
    {
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        public const int SW_RESTORE = 9;
        public const int SW_SHOW = 5;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int SW_MINIMIZE = 6;
        public const int SW_SHOWMINNOACTIVE = 7;
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint WM_ACTIVATE = 0x0006;
        public const int WA_ACTIVE = 1;
        public const uint WM_SETCURSOR = 0x0020;
        public const uint WM_MOUSEACTIVATE = 0x0021;
        public const uint WM_NCHITTEST = 0x0084;
        public const int HTCLIENT = 1;
        public const uint WM_COMMAND = 0x0111;
        public const int DOLPHIN_TRAY_CMD_EXIT = 1002;
        public const uint SMTO_ABORTIFHUNG = 0x0002;
        public const int VK_LBUTTON = 0x01;
        public const int VK_RBUTTON = 0x02;
        public const uint WM_MOUSEMOVE = 0x0200;
        public const uint WM_LBUTTONDOWN = 0x0201;
        public const uint WM_LBUTTONUP = 0x0202;
        public const int MK_LBUTTON = 0x0001;
        public const uint PW_RENDERFULLCONTENT = 2;
        public const uint INPUT_MOUSE = 0;
        public const uint MOUSEEVENTF_MOVE = 0x0001;
        public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        public const uint MOUSEEVENTF_LEFTUP = 0x0004;
        public const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
        public const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;
        public const int SM_XVIRTUALSCREEN = 76;
        public const int SM_YVIRTUALSCREEN = 77;
        public const int SM_CXVIRTUALSCREEN = 78;
        public const int SM_CYVIRTUALSCREEN = 79;
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public const uint DESKTOP_READOBJECTS = 0x0001;
        public const uint DESKTOP_SWITCHDESKTOP = 0x0100;
        public const uint STILL_ACTIVE = 259;
        public const uint TH32CS_SNAPPROCESS = 0x00000002;
        public static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        public struct FastProcessEntry
        {
            public int Pid;
            public string NameWithoutExt;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PROCESSENTRY32W
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit, Size = 40)]
        public struct INPUT
        {
            [FieldOffset(0)]
            public uint type;
            [FieldOffset(8)]
            public MOUSEINPUT mi;
        }

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowEnabled(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr OpenInputDesktop(uint dwFlags, bool fInherit, uint dwDesiredAccess);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool CloseDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        public static uint GetUserIdleMs()
        {
            LASTINPUTINFO info = new LASTINPUTINFO();
            info.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (!GetLastInputInfo(ref info))
            {
                return 0;
            }
            return unchecked((uint)Environment.TickCount - info.dwTime);
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static IntPtr MakeLParam(int x, int y)
        {
            return new IntPtr(((y & 0xFFFF) << 16) | (x & 0xFFFF));
        }

        public static void EnableDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }
            try
            {
                int useDark = 1;
                int hr = DwmSetWindowAttribute(hwnd, 20, ref useDark, sizeof(int));
                if (hr != 0)
                {
                    DwmSetWindowAttribute(hwnd, 19, ref useDark, sizeof(int));
                }
            }
            catch
            {
            }
        }

        public static float GetSystemDpiScale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float s = g.DpiX / 96.0f;
                    if (s >= 1.0f && s <= 3.0f)
                    {
                        return s;
                    }
                }
            }
            catch
            {
            }
            return 1.0f;
        }

        public static bool IsProcessAlive(int pid)
        {
            if (pid <= 0)
            {
                return false;
            }
            IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero)
            {
                return false;
            }
            try
            {
                uint exitCode;
                if (!GetExitCodeProcess(hProc, out exitCode))
                {
                    return false;
                }
                return exitCode == STILL_ACTIVE;
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        public static List<FastProcessEntry> EnumerateProcessesFast()
        {
            List<FastProcessEntry> list = new List<FastProcessEntry>(160);
            IntPtr hSnap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (hSnap == IntPtr.Zero || hSnap == INVALID_HANDLE_VALUE)
            {
                return list;
            }
            try
            {
                PROCESSENTRY32W pe = new PROCESSENTRY32W();
                pe.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W));
                if (!Process32FirstW(hSnap, ref pe))
                {
                    return list;
                }
                do
                {
                    string exe = pe.szExeFile;
                    if (!string.IsNullOrEmpty(exe))
                    {
                        if (exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            exe = exe.Substring(0, exe.Length - 4);
                        }
                        FastProcessEntry entry = new FastProcessEntry();
                        entry.Pid = unchecked((int)pe.th32ProcessID);
                        entry.NameWithoutExt = exe;
                        list.Add(entry);
                    }
                }
                while (Process32NextW(hSnap, ref pe));
            }
            finally
            {
                CloseHandle(hSnap);
            }
            return list;
        }

        public static void TrimWorkingSet()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch
            {
            }
        }

        public static double GetWindowDpiScale(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return 1.0;
            }
            try
            {
                uint dpi = GetDpiForWindow(hwnd);
                if (dpi >= 72 && dpi <= 480)
                {
                    return dpi / 96.0;
                }
            }
            catch
            {
            }
            return 1.0;
        }

        public static string QueryProcessImagePath(int pid)
        {
            IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero)
            {
                return string.Empty;
            }
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int size = sb.Capacity;
                if (QueryFullProcessImageName(hProc, 0, sb, ref size))
                {
                    return sb.ToString();
                }
                return string.Empty;
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        public static bool IsInputDesktopAccessible()
        {
            IntPtr hDesk = OpenInputDesktop(0, false, DESKTOP_READOBJECTS | DESKTOP_SWITCHDESKTOP);
            if (hDesk == IntPtr.Zero)
            {
                return false;
            }
            CloseDesktop(hDesk);
            return true;
        }
    }

    public static class StopIconDetector
    {
        public static StopButtonDetectionResult FindStopButton(Bitmap bmp, double dpiScale, Bitmap secondFrameOptional)
        {
            StopButtonDetectionResult res = new StopButtonDetectionResult();
            if (bmp == null || bmp.Width < 100 || bmp.Height < 100)
            {
                res.Reason = "截图无效或尺寸过小";
                return res;
            }
            if (dpiScale <= 0.5 || dpiScale > 5.0)
            {
                dpiScale = 1.0;
            }

            int width = bmp.Width;
            int height = bmp.Height;
            double logicalHeight = height / dpiScale;

            int roiX0 = Math.Max(0, (int)Math.Floor(350.0 * dpiScale));
            int roiX1 = Math.Min(width - 1, (int)Math.Ceiling(670.0 * dpiScale));
            int roiY0 = Math.Max(0, (int)Math.Floor(210.0 * dpiScale));
            int roiY1 = Math.Min(height - 1, (int)Math.Ceiling((logicalHeight - 60.0) * dpiScale));

            if (roiX1 <= roiX0 + 10 || roiY1 <= roiY0 + 10)
            {
                res.Reason = "ROI 越界";
                return res;
            }

            int rw = roiX1 - roiX0 + 1;
            int rh = roiY1 - roiY0 + 1;
            byte[] roiBytes = ExtractRgbBytes(bmp, roiX0, roiY0, rw, rh);
            byte[] frame2Bytes = null;
            if (secondFrameOptional != null && secondFrameOptional.Width == width && secondFrameOptional.Height == height)
            {
                frame2Bytes = ExtractRgbBytes(secondFrameOptional, roiX0, roiY0, rw, rh);
            }

            // Primary path: detect the rotating stopRingImage + white square core inside dark glass pill.
            if (frame2Bytes != null)
            {
                StopButtonDetectionResult motionRes = FindByMotionRing(roiBytes, frame2Bytes, rw, rh, roiX0, roiY0, dpiScale);
                if (motionRes.Found)
                {
                    return motionRes;
                }
                res.Reason = motionRes.Reason;
            }

            // Fallback path: static white stop square inside dark glass pill near exact QML columns.
            StopButtonDetectionResult staticRes = FindByStaticWhiteCore(roiBytes, rw, rh, roiX0, roiY0, dpiScale);
            if (staticRes.Found)
            {
                return staticRes;
            }

            if (string.IsNullOrEmpty(res.Reason))
            {
                res.Reason = staticRes.Reason;
            }
            return res;
        }

        private static StopButtonDetectionResult FindByMotionRing(
            byte[] roiBytes, byte[] frame2Bytes, int rw, int rh, int roiX0, int roiY0, double dpiScale)
        {
            StopButtonDetectionResult res = new StopButtonDetectionResult();
            res.Reason = "未检测到旋转停止环";

            bool[] motionMask = new bool[rw * rh];
            int totalMotion = 0;
            for (int y = 0; y < rh; y++)
            {
                int rowOff = y * rw;
                for (int x = 0; x < rw; x++)
                {
                    int p = rowOff + x;
                    int idx = p * 3;
                    int diff = Math.Abs(roiBytes[idx] - frame2Bytes[idx])
                             + Math.Abs(roiBytes[idx + 1] - frame2Bytes[idx + 1])
                             + Math.Abs(roiBytes[idx + 2] - frame2Bytes[idx + 2]);
                    if (diff > 24) // avg abs RGB diff > 8.0
                    {
                        motionMask[p] = true;
                        totalMotion++;
                    }
                }
            }

            if (totalMotion < (int)(12 * dpiScale * dpiScale))
            {
                return res;
            }

            int[] visited = new int[rw * rh];
            int compId = 0;
            int mergeRad = Math.Max(4, (int)Math.Round(6.0 * dpiScale));
            int minPixels = Math.Max(12, (int)(18 * dpiScale * dpiScale));
            Queue<int> queue = new Queue<int>();

            double bestScore = -1.0;
            int bestCx = -1;
            int bestCy = -1;
            string bestReason = "未检测到旋转停止环";

            for (int y = 0; y < rh; y++)
            {
                int rowOff = y * rw;
                for (int x = 0; x < rw; x++)
                {
                    int p = rowOff + x;
                    if (!motionMask[p] || visited[p] != 0)
                    {
                        continue;
                    }

                    compId++;
                    visited[p] = compId;
                    queue.Clear();
                    queue.Enqueue(p);

                    int minX = x;
                    int maxX = x;
                    int minY = y;
                    int maxY = y;
                    int count = 0;

                    while (queue.Count > 0)
                    {
                        int cur = queue.Dequeue();
                        int cx = cur % rw;
                        int cy = cur / rw;
                        count++;
                        if (cx < minX) minX = cx;
                        if (cx > maxX) maxX = cx;
                        if (cy < minY) minY = cy;
                        if (cy > maxY) maxY = cy;

                        int ny0 = Math.Max(0, cy - mergeRad);
                        int ny1 = Math.Min(rh - 1, cy + mergeRad);
                        int nx0 = Math.Max(0, cx - mergeRad);
                        int nx1 = Math.Min(rw - 1, cx + mergeRad);
                        for (int ny = ny0; ny <= ny1; ny++)
                        {
                            int nRow = ny * rw;
                            for (int nx = nx0; nx <= nx1; nx++)
                            {
                                int np = nRow + nx;
                                if (motionMask[np] && visited[np] == 0)
                                {
                                    visited[np] = compId;
                                    queue.Enqueue(np);
                                }
                            }
                        }
                    }

                    if (count < minPixels)
                    {
                        continue;
                    }

                    double boxW = (maxX - minX + 1) / dpiScale;
                    double boxH = (maxY - minY + 1) / dpiScale;
                    if (boxW < 12.0 || boxW > 44.0 || boxH < 12.0 || boxH > 44.0)
                    {
                        continue;
                    }

                    double centerX = (minX + maxX) * 0.5;
                    double centerY = (minY + maxY) * 0.5;

                    int whiteCoreCount;
                    int coreTotal;
                    double whiteCx;
                    double whiteCy;
                    double pillDarkRatio;
                    double pillMeanLum;

                    InspectWhiteCoreAndPill(
                        roiBytes, frame2Bytes, rw, rh, centerX, centerY, dpiScale,
                        out whiteCoreCount, out coreTotal, out whiteCx, out whiteCy,
                        out pillDarkRatio, out pillMeanLum);

                    int minWhite = Math.Max(6, (int)(10 * dpiScale * dpiScale));
                    if (whiteCoreCount < minWhite)
                    {
                        continue;
                    }
                    if (pillDarkRatio < 0.65 || pillMeanLum > 125.0)
                    {
                        continue;
                    }

                    double logicalAbsX = (roiX0 + whiteCx) / dpiScale;
                    double dist413 = Math.Abs(logicalAbsX - 413.0);
                    double dist599 = Math.Abs(logicalAbsX - 599.0);
                    double minLayoutDist = Math.Min(dist413, dist599);
                    double layoutBonus = Math.Max(0.0, 1.0 - minLayoutDist / 60.0) * 20.0;

                    double whiteRatio = Math.Min(1.0, (double)whiteCoreCount / Math.Max(1.0, coreTotal * 0.35));
                    double motionStrength = Math.Min(1.0, (double)count / Math.Max(1.0, 90.0 * dpiScale * dpiScale));
                    double score = whiteRatio * 35.0 + pillDarkRatio * 25.0 + motionStrength * 20.0 + layoutBonus;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestCx = roiX0 + (int)Math.Round(whiteCx);
                        bestCy = roiY0 + (int)Math.Round(whiteCy);
                        bestReason = string.Format(
                            "motion={0} white={1} pillDark={2:P0} pillLum={3:F0} box={4:F1}x{5:F1} xLog={6:F1}",
                            count, whiteCoreCount, pillDarkRatio, pillMeanLum, boxW, boxH, logicalAbsX);
                    }
                }
            }

            if (bestScore >= 55.0 && bestCx >= 0 && bestCy >= 0)
            {
                res.Found = true;
                res.ClientX = bestCx;
                res.ClientY = bestCy;
                res.Confidence = Math.Min(1.0, bestScore / 100.0);
                res.Reason = bestReason;
            }
            return res;
        }

        private static StopButtonDetectionResult FindByStaticWhiteCore(
            byte[] roiBytes, int rw, int rh, int roiX0, int roiY0, double dpiScale)
        {
            StopButtonDetectionResult res = new StopButtonDetectionResult();
            res.Reason = "未检测到停止按钮图标";

            bool[] whiteMask = new bool[rw * rh];
            for (int y = 0; y < rh; y++)
            {
                int rowOff = y * rw;
                for (int x = 0; x < rw; x++)
                {
                    int p = rowOff + x;
                    int idx = p * 3;
                    int b = roiBytes[idx];
                    int g = roiBytes[idx + 1];
                    int r = roiBytes[idx + 2];
                    if (IsNeutralWhite(r, g, b, 185, 35))
                    {
                        whiteMask[p] = true;
                    }
                }
            }

            int[] visited = new int[rw * rh];
            int compId = 0;
            int minPixels = Math.Max(6, (int)(8 * dpiScale * dpiScale));
            Queue<int> queue = new Queue<int>();

            double bestScore = -1.0;
            int bestCx = -1;
            int bestCy = -1;
            string bestReason = "未检测到停止按钮图标";

            for (int y = 0; y < rh; y++)
            {
                int rowOff = y * rw;
                for (int x = 0; x < rw; x++)
                {
                    int p = rowOff + x;
                    if (!whiteMask[p] || visited[p] != 0)
                    {
                        continue;
                    }

                    compId++;
                    visited[p] = compId;
                    queue.Clear();
                    queue.Enqueue(p);

                    int minX = x;
                    int maxX = x;
                    int minY = y;
                    int maxY = y;
                    int count = 0;

                    while (queue.Count > 0)
                    {
                        int cur = queue.Dequeue();
                        int cx = cur % rw;
                        int cy = cur / rw;
                        count++;
                        if (cx < minX) minX = cx;
                        if (cx > maxX) maxX = cx;
                        if (cy < minY) minY = cy;
                        if (cy > maxY) maxY = cy;

                        int ny0 = Math.Max(0, cy - 1);
                        int ny1 = Math.Min(rh - 1, cy + 1);
                        int nx0 = Math.Max(0, cx - 1);
                        int nx1 = Math.Min(rw - 1, cx + 1);
                        for (int ny = ny0; ny <= ny1; ny++)
                        {
                            int nRow = ny * rw;
                            for (int nx = nx0; nx <= nx1; nx++)
                            {
                                int np = nRow + nx;
                                if (whiteMask[np] && visited[np] == 0)
                                {
                                    visited[np] = compId;
                                    queue.Enqueue(np);
                                }
                            }
                        }
                    }

                    if (count < minPixels)
                    {
                        continue;
                    }

                    double boxW = (maxX - minX + 1) / dpiScale;
                    double boxH = (maxY - minY + 1) / dpiScale;
                    if (boxW < 3.5 || boxW > 12.0 || boxH < 3.5 || boxH > 12.0)
                    {
                        continue;
                    }
                    double aspect = boxW / Math.Max(0.01, boxH);
                    if (aspect < 0.65 || aspect > 1.55)
                    {
                        continue;
                    }

                    double centerX = (minX + maxX) * 0.5;
                    double centerY = (minY + maxY) * 0.5;
                    double logicalAbsX = (roiX0 + centerX) / dpiScale;
                    double minLayoutDist = Math.Min(Math.Abs(logicalAbsX - 413.0), Math.Abs(logicalAbsX - 599.0));
                    if (minLayoutDist > 45.0)
                    {
                        continue;
                    }

                    double gapWhiteRatio;
                    double pillDarkRatio;
                    double pillMeanLum;
                    InspectStaticGapAndPill(roiBytes, rw, rh, centerX, centerY, dpiScale, out gapWhiteRatio, out pillDarkRatio, out pillMeanLum);
                    if (gapWhiteRatio >= 0.25 || pillDarkRatio < 0.75 || pillMeanLum > 115.0)
                    {
                        continue;
                    }

                    double score = (1.0 - gapWhiteRatio) * 35.0 + pillDarkRatio * 35.0 + Math.Max(0.0, 1.0 - minLayoutDist / 45.0) * 30.0;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestCx = roiX0 + (int)Math.Round(centerX);
                        bestCy = roiY0 + (int)Math.Round(centerY);
                        bestReason = string.Format("staticWhite={0} gapWhite={1:P0} pillDark={2:P0} pillLum={3:F0} xLog={4:F1}",
                            count, gapWhiteRatio, pillDarkRatio, pillMeanLum, logicalAbsX);
                    }
                }
            }

            if (bestScore >= 65.0 && bestCx >= 0 && bestCy >= 0)
            {
                res.Found = true;
                res.ClientX = bestCx;
                res.ClientY = bestCy;
                res.Confidence = Math.Min(1.0, bestScore / 100.0);
                res.Reason = bestReason;
            }
            return res;
        }

        private static void InspectWhiteCoreAndPill(
            byte[] roiBytes, byte[] frame2Bytes, int rw, int rh, double cx, double cy, double dpiScale,
            out int whiteCoreCount, out int coreTotal, out double whiteCx, out double whiteCy,
            out double pillDarkRatio, out double pillMeanLum)
        {
            whiteCoreCount = 0;
            coreTotal = 0;
            whiteCx = cx;
            whiteCy = cy;
            pillDarkRatio = 0.0;
            pillMeanLum = 255.0;

            // Step 1: Find STATIONARY neutral-white pixels inside r<=14 logical px of motion centroid,
            // then lock onto the solid square core using a local density score so thin overlapping
            // arc segments from the rotating stopRingImage never pull the centroid off center.
            List<Point> stationaryPts = new List<Point>(128);
            int coreRad = (int)Math.Ceiling(14.5 * dpiScale);
            int cx0 = Math.Max(0, (int)Math.Floor(cx - coreRad));
            int cx1 = Math.Min(rw - 1, (int)Math.Ceiling(cx + coreRad));
            int cy0 = Math.Max(0, (int)Math.Floor(cy - coreRad));
            int cy1 = Math.Min(rh - 1, (int)Math.Ceiling(cy + coreRad));

            int gridW = cx1 - cx0 + 1;
            int gridH = cy1 - cy0 + 1;
            bool[] statMask = new bool[gridW * gridH];

            for (int y = cy0; y <= cy1; y++)
            {
                double dy = (y - cy) / dpiScale;
                int rowOff = y * rw;
                int gRow = (y - cy0) * gridW;
                for (int x = cx0; x <= cx1; x++)
                {
                    double dx = (x - cx) / dpiScale;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist > 14.0)
                    {
                        continue;
                    }

                    int idx = (rowOff + x) * 3;
                    int b1 = roiBytes[idx];
                    int g1 = roiBytes[idx + 1];
                    int r1 = roiBytes[idx + 2];

                    if (dist <= 7.0)
                    {
                        coreTotal++;
                    }

                    if (!IsNeutralWhite(r1, g1, b1, 165, 45))
                    {
                        continue;
                    }

                    if (frame2Bytes != null)
                    {
                        int b2 = frame2Bytes[idx];
                        int g2 = frame2Bytes[idx + 1];
                        int r2 = frame2Bytes[idx + 2];
                        int diff = Math.Abs(r1 - r2) + Math.Abs(g1 - g2) + Math.Abs(b1 - b2);
                        if (!IsNeutralWhite(r2, g2, b2, 165, 45) || diff > 36)
                        {
                            continue;
                        }
                    }

                    statMask[gRow + (x - cx0)] = true;
                    stationaryPts.Add(new Point(x, y));
                }
            }

            if (stationaryPts.Count > 0)
            {
                // Pick the stationary white pixel with maximum neighbor density inside r<=3.5 logical px.
                int nbrRad = Math.Max(2, (int)Math.Round(3.5 * dpiScale));
                int bestDensity = -1;
                int peakX = stationaryPts[0].X;
                int peakY = stationaryPts[0].Y;

                for (int i = 0; i < stationaryPts.Count; i++)
                {
                    int gx = stationaryPts[i].X - cx0;
                    int gy = stationaryPts[i].Y - cy0;
                    int ny0 = Math.Max(0, gy - nbrRad);
                    int ny1 = Math.Min(gridH - 1, gy + nbrRad);
                    int nx0 = Math.Max(0, gx - nbrRad);
                    int nx1 = Math.Min(gridW - 1, gx + nbrRad);
                    int d = 0;
                    for (int ny = ny0; ny <= ny1; ny++)
                    {
                        int nr = ny * gridW;
                        for (int nx = nx0; nx <= nx1; nx++)
                        {
                            if (statMask[nr + nx]) d++;
                        }
                    }
                    if (d > bestDensity)
                    {
                        bestDensity = d;
                        peakX = stationaryPts[i].X;
                        peakY = stationaryPts[i].Y;
                    }
                }

                // Average stationary white pixels within r<=5.0 logical px of the densest core peak.
                double sumX = 0.0;
                double sumY = 0.0;
                double keepRad = 5.0 * dpiScale;
                double keepRadSq = keepRad * keepRad;
                for (int i = 0; i < stationaryPts.Count; i++)
                {
                    double dx = stationaryPts[i].X - peakX;
                    double dy = stationaryPts[i].Y - peakY;
                    if (dx * dx + dy * dy <= keepRadSq)
                    {
                        whiteCoreCount++;
                        sumX += stationaryPts[i].X;
                        sumY += stationaryPts[i].Y;
                    }
                }
                if (whiteCoreCount > 0)
                {
                    whiteCx = sumX / whiteCoreCount;
                    whiteCy = sumY / whiteCoreCount;
                }
            }

            // Step 2: Measure dark glass pill annulus centered at the refined stationary white core.
            int pillTotal = 0;
            int pillDark = 0;
            double pillLumSum = 0.0;
            int pillRad = (int)Math.Ceiling(28.5 * dpiScale);
            int px0 = Math.Max(0, (int)Math.Floor(whiteCx - pillRad));
            int px1 = Math.Min(rw - 1, (int)Math.Ceiling(whiteCx + pillRad));
            int py0 = Math.Max(0, (int)Math.Floor(whiteCy - pillRad));
            int py1 = Math.Min(rh - 1, (int)Math.Ceiling(whiteCy + pillRad));

            for (int y = py0; y <= py1; y++)
            {
                double dy = (y - whiteCy) / dpiScale;
                int rowOff = y * rw;
                for (int x = px0; x <= px1; x++)
                {
                    double dx = (x - whiteCx) / dpiScale;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist < 16.0 || dist > 28.0)
                    {
                        continue;
                    }

                    int idx = (rowOff + x) * 3;
                    int b = roiBytes[idx];
                    int g = roiBytes[idx + 1];
                    int r = roiBytes[idx + 2];
                    int lum = (r * 299 + g * 587 + b * 114) / 1000;
                    pillTotal++;
                    pillLumSum += lum;
                    if (lum <= 135)
                    {
                        pillDark++;
                    }
                }
            }

            if (pillTotal > 0)
            {
                pillDarkRatio = (double)pillDark / pillTotal;
                pillMeanLum = pillLumSum / pillTotal;
            }
        }

        private static void InspectStaticGapAndPill(
            byte[] roiBytes, int rw, int rh, double cx, double cy, double dpiScale,
            out double gapWhiteRatio, out double pillDarkRatio, out double pillMeanLum)
        {
            gapWhiteRatio = 1.0;
            pillDarkRatio = 0.0;
            pillMeanLum = 255.0;

            int gapTotal = 0;
            int gapWhite = 0;
            int pillTotal = 0;
            int pillDark = 0;
            double pillLumSum = 0.0;

            int scanRad = (int)Math.Ceiling(28.5 * dpiScale);
            int x0 = Math.Max(0, (int)Math.Floor(cx - scanRad));
            int x1 = Math.Min(rw - 1, (int)Math.Ceiling(cx + scanRad));
            int y0 = Math.Max(0, (int)Math.Floor(cy - scanRad));
            int y1 = Math.Min(rh - 1, (int)Math.Ceiling(cy + scanRad));

            for (int y = y0; y <= y1; y++)
            {
                double dy = (y - cy) / dpiScale;
                int rowOff = y * rw;
                for (int x = x0; x <= x1; x++)
                {
                    double dx = (x - cx) / dpiScale;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist > 28.0)
                    {
                        continue;
                    }

                    int idx = (rowOff + x) * 3;
                    int b = roiBytes[idx];
                    int g = roiBytes[idx + 1];
                    int r = roiBytes[idx + 2];

                    if (dist >= 5.0 && dist <= 9.0)
                    {
                        gapTotal++;
                        if (IsNeutralWhite(r, g, b, 175, 40))
                        {
                            gapWhite++;
                        }
                    }
                    else if (dist >= 15.0 && dist <= 28.0)
                    {
                        int lum = (r * 299 + g * 587 + b * 114) / 1000;
                        pillTotal++;
                        pillLumSum += lum;
                        if (lum <= 135)
                        {
                            pillDark++;
                        }
                    }
                }
            }

            if (gapTotal > 0)
            {
                gapWhiteRatio = (double)gapWhite / gapTotal;
            }
            if (pillTotal > 0)
            {
                pillDarkRatio = (double)pillDark / pillTotal;
                pillMeanLum = pillLumSum / pillTotal;
            }
        }

        private static bool IsNeutralWhite(int r, int g, int b, int minChannel, int maxSpread)
        {
            if (r < minChannel || g < minChannel || b < minChannel)
            {
                return false;
            }
            int max = Math.Max(r, Math.Max(g, b));
            int min = Math.Min(r, Math.Min(g, b));
            return (max - min) <= maxSpread;
        }

        private static byte[] ExtractRgbBytes(Bitmap bmp, int x0, int y0, int w, int h)
        {
            Rectangle rect = new Rectangle(x0, y0, w, h);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                byte[] output = new byte[w * h * 3];
                int stride = data.Stride;
                byte[] row = new byte[Math.Abs(stride)];
                IntPtr scan0 = data.Scan0;
                for (int y = 0; y < h; y++)
                {
                    IntPtr rowPtr = new IntPtr(scan0.ToInt64() + (long)y * stride);
                    Marshal.Copy(rowPtr, row, 0, w * 3);
                    Buffer.BlockCopy(row, 0, output, y * w * 3, w * 3);
                }
                return output;
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }
    }

    public static class DolphinStopper
    {
        public static DolphinWindowInfo FindDolphinWindows(int pid)
        {
            DolphinWindowInfo info = new DolphinWindowInfo();
            if (pid <= 0)
            {
                return info;
            }

            List<string> popupTitles = new List<string>();
            IntPtr foundMain = IntPtr.Zero;

            Win32.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                uint winPid;
                Win32.GetWindowThreadProcessId(hWnd, out winPid);
                if (winPid != (uint)pid)
                {
                    return true;
                }

                StringBuilder clsBuf = new StringBuilder(256);
                Win32.GetClassName(hWnd, clsBuf, clsBuf.Capacity);
                string cls = clsBuf.ToString();

                StringBuilder titleBuf = new StringBuilder(256);
                Win32.GetWindowText(hWnd, titleBuf, titleBuf.Capacity);
                string title = titleBuf.ToString();

                bool isQt = cls.StartsWith("Qt5", StringComparison.OrdinalIgnoreCase);
                if (isQt && title.Contains("海豚加速器"))
                {
                    foundMain = hWnd;
                }
                else if (isQt && Win32.IsWindowVisible(hWnd) && !string.IsNullOrEmpty(title))
                {
                    Win32.RECT r;
                    if (Win32.GetWindowRect(hWnd, out r) && (r.Right - r.Left) > 80 && (r.Bottom - r.Top) > 60)
                    {
                        popupTitles.Add(title);
                    }
                }
                return true;
            }, IntPtr.Zero);

            info.MainHwnd = foundMain;
            if (foundMain != IntPtr.Zero && !Win32.IsWindowEnabled(foundMain))
            {
                if (popupTitles.Count > 0)
                {
                    info.BlockingPopupTitle = string.Join(", ", popupTitles.ToArray());
                }
                else
                {
                    info.BlockingPopupTitle = "模态弹窗";
                }
            }
            else if (popupTitles.Count > 0)
            {
                for (int i = 0; i < popupTitles.Count; i++)
                {
                    if (popupTitles[i].Contains("充值") || popupTitles[i].Contains("登录") || popupTitles[i].Contains("关闭提示") || popupTitles[i].Contains("提示"))
                    {
                        info.BlockingPopupTitle = popupTitles[i];
                        break;
                    }
                }
            }
            return info;
        }

        public static Bitmap CaptureWindowBitmap(IntPtr hwnd, out string methodUsed)
        {
            methodUsed = "none";
            if (hwnd == IntPtr.Zero)
            {
                return null;
            }

            Win32.RECT rect;
            if (!Win32.GetWindowRect(hwnd, out rect))
            {
                return null;
            }
            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            if (w <= 10 || h <= 10)
            {
                return null;
            }

            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            bool printOk = false;
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IntPtr hdc = g.GetHdc();
                try
                {
                    printOk = Win32.PrintWindow(hwnd, hdc, Win32.PW_RENDERFULLCONTENT);
                }
                finally
                {
                    g.ReleaseHdc(hdc);
                }
            }

            if (printOk && !IsMostlyUniform(bmp))
            {
                methodUsed = "PrintWindow";
                return bmp;
            }

            if (printOk)
            {
                methodUsed = "PrintWindow(blank?)";
                return bmp;
            }

            bmp.Dispose();
            return null;
        }

        public static bool IsMostlyUniform(Bitmap bmp)
        {
            if (bmp == null || bmp.Width <= 4 || bmp.Height <= 4)
            {
                return true;
            }
            Color first = bmp.GetPixel(bmp.Width / 2, bmp.Height / 2);
            int diffs = 0;
            int stepX = Math.Max(1, bmp.Width / 24);
            int stepY = Math.Max(1, bmp.Height / 24);
            for (int y = 0; y < bmp.Height; y += stepY)
            {
                for (int x = 0; x < bmp.Width; x += stepX)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (Math.Abs(c.R - first.R) + Math.Abs(c.G - first.G) + Math.Abs(c.B - first.B) > 12)
                    {
                        diffs++;
                        if (diffs >= 5)
                        {
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        public static IntPtr FindDolphinTrayWindow(int pid)
        {
            if (pid <= 0)
            {
                return IntPtr.Zero;
            }

            IntPtr found = IntPtr.Zero;
            Win32.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                uint winPid;
                Win32.GetWindowThreadProcessId(hWnd, out winPid);
                if (winPid != (uint)pid)
                {
                    return true;
                }

                StringBuilder clsBuf = new StringBuilder(256);
                Win32.GetClassName(hWnd, clsBuf, clsBuf.Capacity);
                if (string.Equals(clsBuf.ToString(), "DolphinTrayMsgWnd", StringComparison.OrdinalIgnoreCase))
                {
                    found = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            return found;
        }

        public static StopResult StopAcceleration(DolphinStateMonitor monitor, bool restoreWindowAfter)
        {
            return StopAcceleration(monitor, restoreWindowAfter, AppConfig.StopModeSilentExit, 0);
        }

        public static StopResult StopAcceleration(DolphinStateMonitor monitor, bool restoreWindowAfter, string stopMode, int waitIdleSeconds)
        {
            DolphinSnapshot snap = monitor.Refresh(true);
            if (!snap.IsRunning)
            {
                return new StopResult(false, StopStatus.DolphinNotRunning, "海豚加速器未运行");
            }
            if (snap.State == DolphinState.Idle)
            {
                return new StopResult(true, StopStatus.NotAccelerating, "海豚加速器当前已是暂停/待机状态");
            }
            if (snap.State == DolphinState.Stopping)
            {
                return WaitForStopConfirmation(monitor, 6000);
            }

            if (string.Equals(stopMode, AppConfig.StopModeSilentExit, StringComparison.OrdinalIgnoreCase))
            {
                return StopBySilentTrayExit(monitor, snap);
            }

            // KeepWindowClick mode: optionally wait for brief user input idle before touching focus/cursor.
            if (waitIdleSeconds > 0)
            {
                bool proceed = WaitForUserIdle(monitor, waitIdleSeconds, 15000);
                if (!proceed)
                {
                    DolphinSnapshot check = monitor.Refresh(false);
                    if (!check.IsRunning)
                    {
                        return new StopResult(true, StopStatus.Success, "海豚加速器已退出，加速已停止");
                    }
                    if (check.State == DolphinState.Idle)
                    {
                        return new StopResult(true, StopStatus.NotAccelerating, "海豚加速器当前已是暂停/待机状态");
                    }
                    if (check.State == DolphinState.Stopping)
                    {
                        return WaitForStopConfirmation(monitor, 6000);
                    }
                }
            }

            DolphinWindowInfo winInfo = FindDolphinWindows(snap.ProcessId);
            if (!string.IsNullOrEmpty(winInfo.BlockingPopupTitle))
            {
                return new StopResult(false, StopStatus.BlockedByPopup,
                    string.Format("检测到海豚弹窗「{0}」，请先关闭弹窗后重试", winInfo.BlockingPopupTitle));
            }

            IntPtr hwnd = winInfo.MainHwnd;
            bool wasVisible = hwnd != IntPtr.Zero && Win32.IsWindowVisible(hwnd);
            bool wasMinimized = hwnd != IntPtr.Zero && Win32.IsIconic(hwnd);

            // Silent wake without stealing focus or hijacking mouse.
            if (hwnd != IntPtr.Zero && (!wasVisible || wasMinimized))
            {
                Win32.ShowWindow(hwnd, Win32.SW_SHOWNOACTIVATE);
                Win32.SetWindowPos(hwnd, Win32.HWND_BOTTOM, 0, 0, 0, 0,
                    Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
                Thread.Sleep(450);
            }
            else if (hwnd == IntPtr.Zero)
            {
                hwnd = WakeHiddenDolphinWindow(snap, hwnd);
                if (hwnd != IntPtr.Zero)
                {
                    Win32.SetWindowPos(hwnd, Win32.HWND_BOTTOM, 0, 0, 0, 0,
                        Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
                    Thread.Sleep(450);
                }
            }

            if (hwnd == IntPtr.Zero)
            {
                return new StopResult(false, StopStatus.WindowNotFound, "未能找到海豚加速器主窗口");
            }

            winInfo = FindDolphinWindows(snap.ProcessId);
            if (!string.IsNullOrEmpty(winInfo.BlockingPopupTitle))
            {
                if (restoreWindowAfter && (wasMinimized || !wasVisible))
                {
                    Win32.ShowWindow(hwnd, Win32.SW_SHOWMINNOACTIVE);
                }
                return new StopResult(false, StopStatus.BlockedByPopup,
                    string.Format("检测到海豚弹窗「{0}」，请先关闭弹窗后重试", winInfo.BlockingPopupTitle));
            }

            StopResult lastAttempt = new StopResult(false, StopStatus.ButtonNotFound, "未找到停止加速按钮");

            double dpiScale = Win32.GetWindowDpiScale(hwnd);
            StopButtonDetectionResult det = DetectStopButtonLive(hwnd, dpiScale);

            if (!det.Found)
            {
                int sideX = (int)Math.Round(45.0 * dpiScale);
                int sideY = (int)Math.Round(154.0 * dpiScale);
                Logger.Info(string.Format("初次扫描未见停止按钮 ({0})，Stage 1 静默点击侧边栏第 1 项", det.Reason));
                SendSilentClick(hwnd, sideX, sideY);
                Thread.Sleep(500);
                det = DetectStopButtonLive(hwnd, dpiScale);

                if (!det.Found)
                {
                    Logger.Info("静默切换侧边栏后仍未见停止按钮，Stage 2 极速无感点击侧边栏第 1 项");
                    AtomicStealthClick(hwnd, sideX, sideY, wasVisible, wasMinimized, restoreWindowAfter);
                    // Re-show silently in bottom for capture if it was minimized.
                    if (wasMinimized || !wasVisible)
                    {
                        Win32.ShowWindow(hwnd, Win32.SW_SHOWNOACTIVATE);
                        Win32.SetWindowPos(hwnd, Win32.HWND_BOTTOM, 0, 0, 0, 0,
                            Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
                    }
                    Thread.Sleep(500);
                    det = DetectStopButtonLive(hwnd, dpiScale);
                }
            }

            if (!det.Found)
            {
                lastAttempt = new StopResult(false, StopStatus.ButtonNotFound,
                    string.Format("未检测到停止按钮图标 ({0})", det.Reason));
                if (restoreWindowAfter && (wasMinimized || !wasVisible))
                {
                    Win32.ShowWindow(hwnd, Win32.SW_SHOWMINNOACTIVE);
                }
                return lastAttempt;
            }

            Logger.Info(string.Format("定位到停止按钮 ({0},{1}) 置信度={2:P0} [{3}]",
                det.ClientX, det.ClientY, det.Confidence, det.Reason));

            // Stage 1: Pure silent synchronous messages (0ms mouse move, 0ms focus steal).
            SendSilentClick(hwnd, det.ClientX, det.ClientY);
            StopResult confirm1 = WaitForStopConfirmation(monitor, 2500);
            if (confirm1.Success)
            {
                Logger.Info("Stage 1 纯静默消息停止成功");
                if (restoreWindowAfter && (wasMinimized || !wasVisible))
                {
                    Win32.ShowWindow(hwnd, Win32.SW_SHOWMINNOACTIVE);
                }
                return confirm1;
            }

            // Stage 2: Atomic ~35ms click-and-restore fallback (immediately returns cursor and focus).
            Logger.Info("Stage 1 未触发停止，切换 Stage 2 极速无感点击 (点击后立即归还焦点与鼠标)");
            AtomicStealthClick(hwnd, det.ClientX, det.ClientY, wasVisible, wasMinimized, restoreWindowAfter);
            StopResult confirm2 = WaitForStopConfirmation(monitor, 5000);
            if (confirm2.Success)
            {
                Logger.Info("Stage 2 极速无感点击停止成功 (已归还焦点与鼠标)");
                return confirm2;
            }

            if (restoreWindowAfter && (wasMinimized || !wasVisible))
            {
                Win32.ShowWindow(hwnd, Win32.SW_SHOWMINNOACTIVE);
            }
            return confirm2;
        }

        private static StopResult StopBySilentTrayExit(DolphinStateMonitor monitor, DolphinSnapshot snap)
        {
            IntPtr trayHwnd = FindDolphinTrayWindow(snap.ProcessId);
            if (trayHwnd == IntPtr.Zero)
            {
                return new StopResult(false, StopStatus.WindowNotFound, "未找到海豚托盘消息窗口 (DolphinTrayMsgWnd)");
            }

            Logger.Info(string.Format("无感退出模式: 向 DolphinTrayMsgWnd (0x{0:X}) 发送原生退出指令 WM_COMMAND({1})",
                trayHwnd.ToInt64(), Win32.DOLPHIN_TRAY_CMD_EXIT));
            Win32.PostMessage(trayHwnd, Win32.WM_COMMAND, new IntPtr(Win32.DOLPHIN_TRAY_CMD_EXIT), IntPtr.Zero);

            int elapsed = 0;
            bool sawIdle = false;
            int idleWaitElapsed = 0;
            while (elapsed < 10000)
            {
                Thread.Sleep(250);
                elapsed += 250;

                if (!Win32.IsProcessAlive(snap.ProcessId))
                {
                    monitor.Refresh(false);
                    return new StopResult(true, StopStatus.Success, "已无感退出海豚加速器，加速已自动停止");
                }

                DolphinSnapshot cur = monitor.Refresh(false);
                if (!cur.IsRunning)
                {
                    return new StopResult(true, StopStatus.Success, "已无感退出海豚加速器，加速已自动停止");
                }

                if (cur.State == DolphinState.Idle)
                {
                    sawIdle = true;
                }
                if (sawIdle)
                {
                    idleWaitElapsed += 250;
                    if (idleWaitElapsed >= 2500)
                    {
                        return new StopResult(true, StopStatus.Success, "日志已确认停止加速并退出海豚");
                    }
                }
            }

            DolphinWindowInfo popupInfo = FindDolphinWindows(snap.ProcessId);
            if (!string.IsNullOrEmpty(popupInfo.BlockingPopupTitle))
            {
                return new StopResult(false, StopStatus.ClickNotEffective,
                    string.Format("海豚未能自动退出（检测到弹窗「{0}」），可在面板切换为「保留海豚窗口」模式", popupInfo.BlockingPopupTitle));
            }
            return new StopResult(false, StopStatus.ClickNotEffective,
                "海豚未能自动退出（可能正在下载游戏或存在弹窗），可在面板切换为「保留海豚窗口」模式");
        }

        private static bool WaitForUserIdle(DolphinStateMonitor monitor, int waitIdleSeconds, int maxWaitMs)
        {
            if (waitIdleSeconds <= 0)
            {
                return true;
            }
            uint targetMs = (uint)(waitIdleSeconds * 1000);
            int waited = 0;
            int sinceRefresh = 0;

            Logger.Info(string.Format("保留窗口模式: 等待键鼠静止 {0}s 后再执行极速点击 (最长等待 {1}s)",
                waitIdleSeconds, maxWaitMs / 1000));

            while (waited < maxWaitMs)
            {
                uint idleMs = Win32.GetUserIdleMs();
                if (idleMs >= targetMs)
                {
                    Logger.Info(string.Format("键鼠已静止 {0:F1}s，开始执行停止点击", idleMs / 1000.0));
                    return true;
                }

                Thread.Sleep(200);
                waited += 200;
                sinceRefresh += 200;

                if (sinceRefresh >= 1000)
                {
                    sinceRefresh = 0;
                    DolphinSnapshot s = monitor.Refresh(false);
                    if (!s.IsRunning || s.State == DolphinState.Idle || s.State == DolphinState.Stopping)
                    {
                        return false;
                    }
                }
            }

            Logger.Info(string.Format("等待键鼠静止已达上限 ({0}s)，继续执行停止点击", maxWaitMs / 1000));
            return true;
        }

        private static void SendSilentClick(IntPtr hwnd, int winRelX, int winRelY)
        {
            Win32.RECT rect;
            if (!Win32.GetWindowRect(hwnd, out rect))
            {
                return;
            }
            int screenX = rect.Left + winRelX;
            int screenY = rect.Top + winRelY;
            Win32.POINT pt;
            pt.X = screenX;
            pt.Y = screenY;
            Win32.ScreenToClient(hwnd, ref pt);

            IntPtr screenLp = Win32.MakeLParam(screenX, screenY);
            IntPtr clientLp = Win32.MakeLParam(pt.X, pt.Y);
            IntPtr dummy;

            Win32.SendMessageTimeout(hwnd, Win32.WM_NCHITTEST, IntPtr.Zero, screenLp, Win32.SMTO_ABORTIFHUNG, 500, out dummy);
            Win32.SendMessageTimeout(hwnd, Win32.WM_MOUSEACTIVATE, hwnd, Win32.MakeLParam(Win32.HTCLIENT, (int)Win32.WM_LBUTTONDOWN), Win32.SMTO_ABORTIFHUNG, 500, out dummy);
            Win32.SendMessageTimeout(hwnd, Win32.WM_ACTIVATE, new IntPtr(Win32.WA_ACTIVE), IntPtr.Zero, Win32.SMTO_ABORTIFHUNG, 500, out dummy);
            Win32.SendMessageTimeout(hwnd, Win32.WM_SETCURSOR, hwnd, Win32.MakeLParam(Win32.HTCLIENT, (int)Win32.WM_MOUSEMOVE), Win32.SMTO_ABORTIFHUNG, 500, out dummy);
            Win32.SendMessageTimeout(hwnd, Win32.WM_MOUSEMOVE, IntPtr.Zero, clientLp, Win32.SMTO_ABORTIFHUNG, 500, out dummy);
            Thread.Sleep(80);
            Win32.SendMessageTimeout(hwnd, Win32.WM_LBUTTONDOWN, new IntPtr(Win32.MK_LBUTTON), clientLp, Win32.SMTO_ABORTIFHUNG, 500, out dummy);
            Thread.Sleep(40);
            Win32.SendMessageTimeout(hwnd, Win32.WM_LBUTTONUP, IntPtr.Zero, clientLp, Win32.SMTO_ABORTIFHUNG, 500, out dummy);
        }

        private static void AtomicStealthClick(IntPtr hwnd, int winRelX, int winRelY, bool wasVisible, bool wasMinimized, bool restoreWindowAfter)
        {
            if (!Win32.IsInputDesktopAccessible())
            {
                Logger.Warn("桌面已锁定或不可交互，跳过 Stage 2 极速点击");
                return;
            }

            // Wait briefly if the user is actively holding a mouse button (avoid breaking drags/clicks).
            int waited = 0;
            while (waited < 2000)
            {
                bool lDown = (Win32.GetAsyncKeyState(Win32.VK_LBUTTON) & 0x8000) != 0;
                bool rDown = (Win32.GetAsyncKeyState(Win32.VK_RBUTTON) & 0x8000) != 0;
                if (!lDown && !rDown)
                {
                    break;
                }
                Thread.Sleep(50);
                waited += 50;
            }

            IntPtr prevFg = Win32.GetForegroundWindow();
            Win32.POINT prevCur;
            Win32.GetCursorPos(out prevCur);

            Win32.RECT rect;
            if (!Win32.GetWindowRect(hwnd, out rect))
            {
                return;
            }
            int screenX = rect.Left + winRelX;
            int screenY = rect.Top + winRelY;

            // Brief foreground activation -> instant unhovered click -> immediate restore of cursor & focus.
            BringToFrontBrief(hwnd);
            MoveMouseTo(screenX, screenY);
            SendLeftClickFast();
            Win32.SetCursorPos(prevCur.X, prevCur.Y);

            if (restoreWindowAfter && (wasMinimized || !wasVisible))
            {
                Win32.ShowWindow(hwnd, Win32.SW_SHOWMINNOACTIVE);
            }
            else
            {
                Win32.SetWindowPos(hwnd, Win32.HWND_BOTTOM, 0, 0, 0, 0,
                    Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            }

            if (prevFg != IntPtr.Zero && prevFg != hwnd)
            {
                BringToFrontBrief(prevFg);
            }
        }

        private static void BringToFrontBrief(IntPtr hwnd)
        {
            IntPtr fg = Win32.GetForegroundWindow();
            uint dummyPid;
            uint fgThread = fg != IntPtr.Zero ? Win32.GetWindowThreadProcessId(fg, out dummyPid) : 0;
            uint curThread = Win32.GetCurrentThreadId();
            bool attached = false;
            try
            {
                if (fgThread != 0 && fgThread != curThread)
                {
                    attached = Win32.AttachThreadInput(curThread, fgThread, true);
                }
                Win32.SetForegroundWindow(hwnd);
            }
            finally
            {
                if (attached)
                {
                    Win32.AttachThreadInput(curThread, fgThread, false);
                }
            }
        }

        private static void MoveMouseTo(int screenX, int screenY)
        {
            Win32.SetCursorPos(screenX, screenY);
            int vx = Win32.GetSystemMetrics(Win32.SM_XVIRTUALSCREEN);
            int vy = Win32.GetSystemMetrics(Win32.SM_YVIRTUALSCREEN);
            int vw = Win32.GetSystemMetrics(Win32.SM_CXVIRTUALSCREEN);
            int vh = Win32.GetSystemMetrics(Win32.SM_CYVIRTUALSCREEN);
            if (vw <= 0 || vh <= 0)
            {
                return;
            }
            int normX = (int)Math.Round((screenX - vx) * 65535.0 / Math.Max(1, vw - 1));
            int normY = (int)Math.Round((screenY - vy) * 65535.0 / Math.Max(1, vh - 1));
            Win32.INPUT[] inputs = new Win32.INPUT[1];
            inputs[0].type = Win32.INPUT_MOUSE;
            inputs[0].mi.dx = normX;
            inputs[0].mi.dy = normY;
            inputs[0].mi.dwFlags = Win32.MOUSEEVENTF_MOVE | Win32.MOUSEEVENTF_ABSOLUTE | Win32.MOUSEEVENTF_VIRTUALDESK;
            Win32.SendInput(1, inputs, Marshal.SizeOf(typeof(Win32.INPUT)));
        }

        private static void SendLeftClickFast()
        {
            Win32.INPUT[] down = new Win32.INPUT[1];
            down[0].type = Win32.INPUT_MOUSE;
            down[0].mi.dwFlags = Win32.MOUSEEVENTF_LEFTDOWN;
            Win32.SendInput(1, down, Marshal.SizeOf(typeof(Win32.INPUT)));

            Thread.Sleep(20);

            Win32.INPUT[] up = new Win32.INPUT[1];
            up[0].type = Win32.INPUT_MOUSE;
            up[0].mi.dwFlags = Win32.MOUSEEVENTF_LEFTUP;
            Win32.SendInput(1, up, Marshal.SizeOf(typeof(Win32.INPUT)));
        }

        private static StopButtonDetectionResult DetectStopButtonLive(IntPtr hwnd, double dpiScale)
        {
            string m1;
            using (Bitmap frame1 = CaptureWindowBitmap(hwnd, out m1))
            {
                if (frame1 == null)
                {
                    StopButtonDetectionResult fail = new StopButtonDetectionResult();
                    fail.Reason = "窗口截图失败";
                    return fail;
                }
                Thread.Sleep(220);
                string m2;
                using (Bitmap frame2 = CaptureWindowBitmap(hwnd, out m2))
                {
                    return StopIconDetector.FindStopButton(frame1, dpiScale, frame2);
                }
            }
        }

        private static StopResult WaitForStopConfirmation(DolphinStateMonitor monitor, int timeoutMs)
        {
            int elapsed = 0;
            bool sawStopping = false;
            while (elapsed < timeoutMs)
            {
                Thread.Sleep(250);
                elapsed += 250;
                DolphinSnapshot s = monitor.Refresh(false);
                if (!s.IsRunning)
                {
                    return new StopResult(true, StopStatus.Success, "海豚加速器已退出，加速已停止");
                }
                if (s.State == DolphinState.Idle)
                {
                    return new StopResult(true, StopStatus.Success, "日志已确认停止加速 (暂停中)");
                }
                if (s.State == DolphinState.Stopping)
                {
                    sawStopping = true;
                }
            }
            if (sawStopping)
            {
                return new StopResult(true, StopStatus.Success, "已收到海豚停止指令 (正在断开)");
            }
            return new StopResult(false, StopStatus.ClickNotEffective, "静默点击后未在日志中检测到停止信号");
        }

        private static IntPtr WakeHiddenDolphinWindow(DolphinSnapshot snap, IntPtr existingHwnd)
        {
            if (existingHwnd != IntPtr.Zero)
            {
                Win32.ShowWindow(existingHwnd, Win32.SW_SHOWNOACTIVATE);
                Thread.Sleep(250);
                if (Win32.IsWindowVisible(existingHwnd))
                {
                    return existingHwnd;
                }
            }

            string exe = DolphinStateMonitor.FindInstalledDolphinExe(snap.InstallDir);
            if (!string.IsNullOrEmpty(exe))
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = exe;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch (Exception ex)
                {
                    Logger.Warn("尝试唤醒海豚主窗口失败: " + ex.Message);
                }

                for (int i = 0; i < 6; i++)
                {
                    Thread.Sleep(250);
                    DolphinWindowInfo wi = FindDolphinWindows(snap.ProcessId);
                    if (wi.MainHwnd != IntPtr.Zero && Win32.IsWindowVisible(wi.MainHwnd))
                    {
                        return wi.MainHwnd;
                    }
                }
            }

            DolphinWindowInfo finalInfo = FindDolphinWindows(snap.ProcessId);
            return finalInfo.MainHwnd;
        }
    }
}
