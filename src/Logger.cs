using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DolphinAutoPause
{
    public static class Logger
    {
        private const int MaxMemoryLines = 200;
        private const long MaxLogBytes = 2L * 1024L * 1024L;

        private static readonly object SyncRoot = new object();
        private static readonly List<string> RecentLines = new List<string>();
        private static string _logPath;

        public static event Action<string> LineAdded;

        public static string LogFilePath
        {
            get
            {
                lock (SyncRoot)
                {
                    if (string.IsNullOrEmpty(_logPath))
                    {
                        _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "auto_pause.log");
                    }
                    return _logPath;
                }
            }
        }

        public static void Initialize(string baseDirectory)
        {
            lock (SyncRoot)
            {
                if (!Directory.Exists(baseDirectory))
                {
                    Directory.CreateDirectory(baseDirectory);
                }
                _logPath = Path.Combine(baseDirectory, "auto_pause.log");
                if (RecentLines.Count == 0 && File.Exists(_logPath))
                {
                    try
                    {
                        using (FileStream fs = new FileStream(_logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        {
                            long startPos = Math.Max(0L, fs.Length - 24576L);
                            fs.Seek(startPos, SeekOrigin.Begin);
                            using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
                            {
                                if (startPos > 0L)
                                {
                                    sr.ReadLine();
                                }
                                string line;
                                while ((line = sr.ReadLine()) != null)
                                {
                                    if (!string.IsNullOrEmpty(line))
                                    {
                                        RecentLines.Add(line);
                                        if (RecentLines.Count > MaxMemoryLines)
                                        {
                                            RecentLines.RemoveAt(0);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }
        }

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Warn(string message)
        {
            Write("WARN", message);
        }

        public static void Error(string message)
        {
            Write("ERROR", message);
        }

        public static void Error(string message, Exception ex)
        {
            if (ex == null)
            {
                Write("ERROR", message);
            }
            else
            {
                Write("ERROR", string.Format("{0}: {1}", message, ex.Message));
            }
        }

        public static string[] GetRecentLines()
        {
            lock (SyncRoot)
            {
                return RecentLines.ToArray();
            }
        }

        private static void Write(string level, string message)
        {
            string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] [{1}] {2}", DateTime.Now, level, message);
            Action<string> handler = null;
            lock (SyncRoot)
            {
                RecentLines.Add(line);
                if (RecentLines.Count > MaxMemoryLines)
                {
                    RecentLines.RemoveAt(0);
                }

                try
                {
                    string path = string.IsNullOrEmpty(_logPath)
                        ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "auto_pause.log")
                        : _logPath;

                    RotateIfNeeded(path);
                    using (FileStream fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                    using (StreamWriter sw = new StreamWriter(fs, new UTF8Encoding(false)))
                    {
                        sw.WriteLine(line);
                    }
                }
                catch
                {
                    // Avoid crashing the tray watcher due to log IO issues.
                }

                handler = LineAdded;
            }

            if (handler != null)
            {
                try
                {
                    handler(line);
                }
                catch
                {
                }
            }
        }

        private static void RotateIfNeeded(string path)
        {
            FileInfo info = new FileInfo(path);
            if (!info.Exists || info.Length < MaxLogBytes)
            {
                return;
            }

            string backup = path + ".old";
            if (File.Exists(backup))
            {
                File.Delete(backup);
            }
            File.Move(path, backup);
        }
    }
}
