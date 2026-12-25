using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace DolphinAutoPause
{
    public class WatchedGameItem
    {
        public string ProcessName { get; set; }
        public string DisplayName { get; set; }
        public string Source { get; set; }
        public bool Enabled { get; set; }
        public string SteamAppId { get; set; }
        public string CoverPath { get; set; }

        public WatchedGameItem()
        {
            ProcessName = string.Empty;
            DisplayName = string.Empty;
            Source = "自定义";
            Enabled = true;
            SteamAppId = string.Empty;
            CoverPath = string.Empty;
        }

        public WatchedGameItem(string processName, string displayName, string source, bool enabled)
            : this(processName, displayName, source, enabled, string.Empty, string.Empty)
        {
        }

        public WatchedGameItem(string processName, string displayName, string source, bool enabled, string steamAppId, string coverPath)
        {
            ProcessName = processName ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Source = source ?? "自定义";
            Enabled = enabled;
            SteamAppId = steamAppId ?? string.Empty;
            CoverPath = coverPath ?? string.Empty;
        }
    }

    public class PauseHistoryEntry
    {
        public string Timestamp { get; set; }
        public string GameName { get; set; }
        public string DolphinGameId { get; set; }
        public string TriggerReason { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }

        public PauseHistoryEntry()
        {
            Timestamp = string.Empty;
            GameName = string.Empty;
            DolphinGameId = string.Empty;
            TriggerReason = string.Empty;
            Message = string.Empty;
        }
    }

    public class AppConfig
    {
        public const int MaxHistoryEntries = 50;
        public const int CurrentConfigVersion = 5;
        public const string StopModeSilentExit = "SilentExit";
        public const string StopModeKeepWindowClick = "KeepWindowClick";

        public int ConfigVersion { get; set; }
        public string DolphinInstallDir { get; set; }
        public bool AutoPauseEnabled { get; set; }
        public string StopMode { get; set; }
        public int ClickWaitIdleSeconds { get; set; }
        public int GracePeriodSeconds { get; set; }
        public int PollIntervalSeconds { get; set; }
        public bool ExitWithDolphin { get; set; }
        public int ExitDelaySeconds { get; set; }
        public bool IdleFailsafeEnabled { get; set; }
        public int IdleFailsafeMinutes { get; set; }
        public bool RestoreWindowStateAfterStop { get; set; }
        public bool NotifyOnEvents { get; set; }
        public bool ShownMinimizeTip { get; set; }
        public List<WatchedGameItem> WatchedGames { get; set; }
        public List<string> ExcludedProcesses { get; set; }
        public int TotalAutoPauseCount { get; set; }
        public List<PauseHistoryEntry> History { get; set; }

        public AppConfig()
        {
            ConfigVersion = CurrentConfigVersion;
            DolphinInstallDir = string.Empty;
            AutoPauseEnabled = true;
            StopMode = StopModeSilentExit;
            ClickWaitIdleSeconds = 2;
            GracePeriodSeconds = 5;
            PollIntervalSeconds = 10;
            ExitWithDolphin = true;
            ExitDelaySeconds = 5;
            IdleFailsafeEnabled = false;
            IdleFailsafeMinutes = 15;
            RestoreWindowStateAfterStop = true;
            NotifyOnEvents = true;
            ShownMinimizeTip = false;
            WatchedGames = new List<WatchedGameItem>();
            ExcludedProcesses = new List<string>();
            TotalAutoPauseCount = 0;
            History = new List<PauseHistoryEntry>();
        }

        public void Normalize()
        {
            if (DolphinInstallDir == null)
            {
                DolphinInstallDir = string.Empty;
            }
            if (string.Equals(StopMode, StopModeKeepWindowClick, StringComparison.OrdinalIgnoreCase))
            {
                StopMode = StopModeKeepWindowClick;
            }
            else
            {
                StopMode = StopModeSilentExit;
            }
            if (ClickWaitIdleSeconds < 0)
            {
                ClickWaitIdleSeconds = 0;
            }
            else if (ClickWaitIdleSeconds > 30)
            {
                ClickWaitIdleSeconds = 30;
            }
            if (GracePeriodSeconds < 1)
            {
                GracePeriodSeconds = 1;
            }
            else if (GracePeriodSeconds > 600)
            {
                GracePeriodSeconds = 600;
            }
            if (PollIntervalSeconds < 5)
            {
                PollIntervalSeconds = 5;
            }
            else if (PollIntervalSeconds > 60)
            {
                PollIntervalSeconds = 60;
            }
            if (ExitDelaySeconds < 2)
            {
                ExitDelaySeconds = 2;
            }
            else if (ExitDelaySeconds > 60)
            {
                ExitDelaySeconds = 60;
            }
            if (IdleFailsafeMinutes < 1)
            {
                IdleFailsafeMinutes = 1;
            }
            else if (IdleFailsafeMinutes > 240)
            {
                IdleFailsafeMinutes = 240;
            }
            if (WatchedGames == null)
            {
                WatchedGames = new List<WatchedGameItem>();
            }
            if (ExcludedProcesses == null)
            {
                ExcludedProcesses = new List<string>();
            }
            if (History == null)
            {
                History = new List<PauseHistoryEntry>();
            }
            if (History.Count > MaxHistoryEntries)
            {
                History.RemoveRange(MaxHistoryEntries, History.Count - MaxHistoryEntries);
            }
        }

        public void AddHistory(PauseHistoryEntry entry)
        {
            if (entry == null)
            {
                return;
            }
            if (History == null)
            {
                History = new List<PauseHistoryEntry>();
            }
            History.Insert(0, entry);
            if (History.Count > MaxHistoryEntries)
            {
                History.RemoveRange(MaxHistoryEntries, History.Count - MaxHistoryEntries);
            }
        }

        public static string GetConfigPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");
        }

        public static AppConfig Load()
        {
            string path = GetConfigPath();
            if (!File.Exists(path))
            {
                return new AppConfig();
            }

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 8 * 1024 * 1024;
                AppConfig cfg = serializer.Deserialize<AppConfig>(json);
                if (cfg == null)
                {
                    return new AppConfig();
                }
                bool needsMigration = json.IndexOf("\"ConfigVersion\"", StringComparison.Ordinal) < 0
                    || json.IndexOf("\"PollIntervalSeconds\"", StringComparison.Ordinal) < 0
                    || json.IndexOf("\"StopMode\"", StringComparison.Ordinal) < 0
                    || json.IndexOf("\"ClickWaitIdleSeconds\"", StringComparison.Ordinal) < 0;
                if (needsMigration || cfg.ConfigVersion < CurrentConfigVersion)
                {
                    if (json.IndexOf("\"ExitWithDolphin\"", StringComparison.Ordinal) < 0)
                    {
                        cfg.ExitWithDolphin = true;
                    }
                    if (json.IndexOf("\"ExitDelaySeconds\"", StringComparison.Ordinal) < 0)
                    {
                        cfg.ExitDelaySeconds = 5;
                    }
                    if (json.IndexOf("\"PollIntervalSeconds\"", StringComparison.Ordinal) < 0)
                    {
                        cfg.PollIntervalSeconds = 10;
                    }
                    if (json.IndexOf("\"StopMode\"", StringComparison.Ordinal) < 0)
                    {
                        cfg.StopMode = StopModeSilentExit;
                    }
                    if (json.IndexOf("\"ClickWaitIdleSeconds\"", StringComparison.Ordinal) < 0)
                    {
                        cfg.ClickWaitIdleSeconds = 2;
                    }
                    if (cfg.ConfigVersion < 4)
                    {
                        cfg.GracePeriodSeconds = 5;
                    }
                    cfg.ConfigVersion = CurrentConfigVersion;
                    cfg.Normalize();
                    cfg.Save();
                    return cfg;
                }
                cfg.Normalize();
                return cfg;
            }
            catch (Exception ex)
            {
                Logger.Error("读取 config.json 失败，已使用默认配置", ex);
                return new AppConfig();
            }
        }

        public void Save()
        {
            Normalize();
            string path = GetConfigPath();
            string tempPath = path + ".tmp";
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 8 * 1024 * 1024;
                string rawJson = serializer.Serialize(this);
                string pretty = FormatJson(rawJson);
                File.WriteAllText(tempPath, pretty, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tempPath, path);
            }
            catch (Exception ex)
            {
                Logger.Error("保存 config.json 失败", ex);
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                }
            }
        }

        private static string FormatJson(string json)
        {
            StringBuilder sb = new StringBuilder(json.Length * 2);
            int indent = 0;
            bool inString = false;
            bool escape = false;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (inString)
                {
                    sb.Append(ch);
                    if (escape)
                    {
                        escape = false;
                    }
                    else if (ch == '\\')
                    {
                        escape = true;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    sb.Append(ch);
                }
                else if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    indent++;
                    sb.AppendLine();
                    sb.Append(new string(' ', indent * 2));
                }
                else if (ch == '}' || ch == ']')
                {
                    indent = Math.Max(0, indent - 1);
                    sb.AppendLine();
                    sb.Append(new string(' ', indent * 2));
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    sb.Append(new string(' ', indent * 2));
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
