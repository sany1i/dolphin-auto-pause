using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace DolphinAutoPause
{
    public class RunningGameMatch
    {
        public WatchedGameItem Item { get; set; }
        public int Pid { get; set; }

        public RunningGameMatch(WatchedGameItem item, int pid)
        {
            Item = item;
            Pid = pid;
        }
    }

    public class CandidateProcessInfo
    {
        public string ProcessName { get; set; }
        public string WindowTitle { get; set; }
        public string FilePath { get; set; }

        public CandidateProcessInfo()
        {
            ProcessName = string.Empty;
            WindowTitle = string.Empty;
            FilePath = string.Empty;
        }
    }

    public static class GameScanner
    {
        private static readonly HashSet<string> ExcludedSteamAppIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "431960",  // Wallpaper Engine
            "228980",  // Steamworks Common Redistributables
            "993090",  // Lossless Scaling
            "388080",  // Borderless Gaming
            "250820",  // SteamVR
            "1118310"  // RetroArch/utility placeholder
        };

        private static readonly string[] ExcludedExeSubstrings = new string[]
        {
            "wallpaper",
            "crash",
            "unins",
            "setup",
            "install",
            "redist",
            "vcredist",
            "dxsetup",
            "anticheat",
            "battleye",
            "easyanticheat",
            "eac_",
            "vconsole",
            "cefprocess",
            "webhelper",
            "updater",
            "bootstrap",
            "reporter",
            "bugsplat",
            "unitycrash",
            "ue4prereq",
            "ueprereq",
            "launcher",
            "eadesktop",
            "epicgameslauncher",
            "wegame",
            "deploy-application",
            "overlay",
            "helper",
            "dolphin",
            "steam"
        };

        private static readonly HashSet<string> ExcludedExactNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer",
            "svchost",
            "csrss",
            "wininit",
            "services",
            "lsass",
            "dwm",
            "sihost",
            "taskhostw",
            "ctfmon",
            "conhost",
            "cmd",
            "powershell",
            "pwsh",
            "msedge",
            "chrome",
            "firefox",
            "weixin",
            "wechat",
            "qq",
            "discord",
            "code",
            "antigravity",
            "clash-verge",
            "notepad",
            "textinputhost",
            "applicationframehost",
            "shellexperiencehost",
            "searchhost",
            "startmenuexperiencehost",
            "lockapp",
            "runtimebroker",
            "smartscreen",
            "systemsettings",
            "taskmgr",
            "regedit",
            "mmc",
            "amdow",
            "radeonsoftware",
            "nvcontainer",
            "nvidia share"
        };

        private static readonly Dictionary<string, string> ChineseBySteamAppId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "730", "反恐精英 2 (CS2)" },
            { "246420", "王国保卫战" },
            { "458710", "王国保卫战：前线" },
            { "816340", "王国保卫战：起源" },
            { "1367550", "王国保卫战：复仇" },
            { "1462040", "最终幻想7：重制版" },
            { "2909400", "最终幻想7：重生" },
            { "1948280", "堆叠大陆" },
            { "2050650", "生化危机4：重制版" },
            { "418370", "生化危机7" },
            { "2868840", "杀戮尖塔 2" },
            { "2807960", "战地风云 6" },
            { "570", "刀塔 2" },
            { "578080", "绝地求生" },
            { "1172470", "Apex 英雄" },
            { "271590", "侠盗猎车手 5" },
            { "3240220", "侠盗猎车手 5 增强版" },
            { "1245620", "艾尔登法环" },
            { "1091500", "赛博朋克 2077" },
            { "2358720", "黑神话：悟空" },
            { "1086940", "博德之门 3" },
            { "1623730", "幻兽帕鲁" },
            { "413150", "星露谷物语" },
            { "367520", "空洞骑士" },
            { "1145360", "黑帝斯" },
            { "105600", "泰拉瑞亚" },
            { "550", "求生之路 2" },
            { "1174180", "荒野大镖客 2" },
            { "582010", "怪物猎人：世界" },
            { "1446780", "怪物猎人：崛起" },
            { "1426210", "双人成行" },
            { "2001120", "双影奇境" },
            { "814380", "只狼：影逝二度" },
            { "2379780", "小丑牌" }
        };

        private static readonly Dictionary<string, string> ChineseByProcessName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "bf6", "战地风云 6" },
            { "bf2042", "战地风云 2042" },
            { "bfv", "战地风云 5" },
            { "cs2", "反恐精英 2 (CS2)" },
            { "r5apex", "Apex 英雄" },
            { "tslgame", "绝地求生" },
            { "valorant-win64-shipping", "无畏契约 (国际服)" },
            { "无畏契约登录器", "无畏契约" },
            { "rainbowsix", "彩虹六号：围攻" },
            { "flotsam", "浮木镇" },
            { "dota2", "刀塔 2" },
            { "gta5", "侠盗猎车手 5" },
            { "gta5_enhanced", "侠盗猎车手 5 增强版" },
            { "genshinimpact", "原神 (国际服)" },
            { "ff7remake_", "最终幻想7：重制版" },
            { "ff7rebirth_", "最终幻想7：重生" },
            { "re4", "生化危机4：重制版" },
            { "re7", "生化危机7" },
            { "stacklands", "堆叠大陆" },
            { "slaythespire2", "杀戮尖塔 2" },
            { "inscryption", "邪恶冥刻" },
            { "frostpunk", "冰汽时代" },
            { "frostpunk2-win64-shipping", "冰汽时代 2" },
            { "project_plague-win64-shipping", "明末：渊虚之羽" },
            { "pbz", "影之刃零" },
            { "probably stolen", "深空当铺：可能是偷的" },
            { "kingdom rush", "王国保卫战" },
            { "kingdom rush frontiers", "王国保卫战：前线" },
            { "kingdom rush origins", "王国保卫战：起源" },
            { "kingdom rush vengeance", "王国保卫战：复仇" },
            { "kingdom rush alliance", "王国保卫战 5：联盟" },
            { "kingdom rush genesis", "王国保卫战 6：新启程" }
        };

        private static readonly HashSet<string> OldEnglishPresetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Battlefield 6",
            "Battlefield 2042",
            "Battlefield V",
            "Apex Legends",
            "PUBG",
            "VALORANT",
            "Dota 2",
            "GTA V",
            "GTA V Enhanced",
            "Genshin Impact",
            "Counter-Strike 2"
        };

        private static readonly string[] CoverPreferences = new string[]
        {
            "library_capsule_schinese.jpg",
            "library_600x900_schinese.jpg",
            "library_capsule.jpg",
            "library_600x900.jpg",
            "library_header_schinese.jpg",
            "header_schinese.jpg",
            "library_header.jpg",
            "header.jpg"
        };

        private static readonly KeyValuePair<string, string>[] OnlineGamePresets = new KeyValuePair<string, string>[]
        {
            new KeyValuePair<string, string>("bf6", "战地风云 6"),
            new KeyValuePair<string, string>("bf2042", "战地风云 2042"),
            new KeyValuePair<string, string>("bfv", "战地风云 5"),
            new KeyValuePair<string, string>("cs2", "反恐精英 2 (CS2)"),
            new KeyValuePair<string, string>("r5apex", "Apex 英雄"),
            new KeyValuePair<string, string>("TslGame", "绝地求生"),
            new KeyValuePair<string, string>("VALORANT-Win64-Shipping", "无畏契约 (国际服)"),
            new KeyValuePair<string, string>("League of Legends", "英雄联盟"),
            new KeyValuePair<string, string>("DeltaForceClient-Win64-Shipping", "三角洲行动"),
            new KeyValuePair<string, string>("Overwatch", "守望先锋"),
            new KeyValuePair<string, string>("dota2", "刀塔 2"),
            new KeyValuePair<string, string>("EscapeFromTarkov", "逃离塔科夫"),
            new KeyValuePair<string, string>("NarakaBladepoint", "永劫无间"),
            new KeyValuePair<string, string>("MonsterHunterWilds", "怪物猎人：荒野"),
            new KeyValuePair<string, string>("helldivers2", "绝地潜兵2"),
            new KeyValuePair<string, string>("GTA5", "侠盗猎车手 5"),
            new KeyValuePair<string, string>("GTA5_Enhanced", "侠盗猎车手 5 增强版"),
            new KeyValuePair<string, string>("cod", "使命召唤"),
            new KeyValuePair<string, string>("RainbowSix", "彩虹六号：围攻"),
            new KeyValuePair<string, string>("Marvel-Win64-Shipping", "漫威争锋"),
            new KeyValuePair<string, string>("Destiny2", "命运2"),
            new KeyValuePair<string, string>("ForzaHorizon5", "极限竞速：地平线5"),
            new KeyValuePair<string, string>("PathOfExileSteam", "流放之路"),
            new KeyValuePair<string, string>("PathOfExile_x64Steam", "流放之路"),
            new KeyValuePair<string, string>("OnceHuman", "七日世界"),
            new KeyValuePair<string, string>("YuanShen", "原神"),
            new KeyValuePair<string, string>("GenshinImpact", "原神 (国际服)"),
            new KeyValuePair<string, string>("StarRail", "崩坏：星穹铁道"),
            new KeyValuePair<string, string>("ZenlessZoneZero", "绝区零"),
            new KeyValuePair<string, string>("Wow", "魔兽世界"),
            new KeyValuePair<string, string>("ffxiv_dx11", "最终幻想14")
        };

        public static bool IsExcludedProcessName(string processNameWithoutExt)
        {
            if (string.IsNullOrEmpty(processNameWithoutExt))
            {
                return true;
            }
            string lower = processNameWithoutExt.Trim().ToLowerInvariant();
            if (lower.EndsWith(".exe"))
            {
                lower = lower.Substring(0, lower.Length - 4);
            }
            if (ExcludedExactNames.Contains(lower))
            {
                return true;
            }
            for (int i = 0; i < ExcludedExeSubstrings.Length; i++)
            {
                if (lower.Contains(ExcludedExeSubstrings[i]))
                {
                    return true;
                }
            }
            return false;
        }

        public static List<WatchedGameItem> ScanAllInstalledGames()
        {
            List<WatchedGameItem> results = new List<WatchedGameItem>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ScanSteamGames(results, seen);
            ScanEpicGames(results, seen);
            ScanFolderGames(@"D:\EA Games", "EA Games", results, seen);
            ScanFolderGames(@"C:\Program Files\EA Games", "EA Games", results, seen);
            ScanFolderGames(@"D:\WeGameApps\rail_apps", "WeGame", results, seen);
            ScanFolderGames(@"D:\WeGameApps\common_apps", "WeGame", results, seen);
            ScanFolderGames(@"D:\WeGameApps", "WeGame", results, seen);

            // Append popular online game presets not already discovered.
            for (int i = 0; i < OnlineGamePresets.Length; i++)
            {
                string procName = OnlineGamePresets[i].Key;
                string displayName = OnlineGamePresets[i].Value;
                if (!seen.Contains(procName) && !IsExcludedProcessName(procName))
                {
                    seen.Add(procName);
                    results.Add(new WatchedGameItem(procName, displayName, "预设", true));
                }
            }

            return results;
        }

        public static bool ContainsCjk(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '\u4E00' && c <= '\u9FFF')
                {
                    return true;
                }
            }
            return false;
        }

        public static string CleanGameDisplayName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }
            string s = name.Replace("™", string.Empty).Replace("®", string.Empty);
            s = Regex.Replace(s, @"\s*\(\d{5,}\)\s*$", string.Empty);
            s = Regex.Replace(s, @"\s{2,}", " ");
            return s.Trim();
        }

        public static string ResolveChineseDisplayName(string steamAppId, string processName, string rawName, Dictionary<string, string> steamLocalized)
        {
            string val;
            if (!string.IsNullOrEmpty(steamAppId) && ChineseBySteamAppId.TryGetValue(steamAppId, out val))
            {
                return val;
            }
            if (!string.IsNullOrEmpty(steamAppId) && steamLocalized != null && steamLocalized.TryGetValue(steamAppId, out val) && !string.IsNullOrEmpty(val))
            {
                return CleanGameDisplayName(val);
            }
            string normProc = NormalizeProcessName(processName);
            if (!string.IsNullOrEmpty(normProc) && ChineseByProcessName.TryGetValue(normProc, out val))
            {
                return val;
            }
            return CleanGameDisplayName(string.IsNullOrEmpty(rawName) ? normProc : rawName);
        }

        public static string GetInstalledSteamPath()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SteamPath");
                        if (val != null)
                        {
                            string p = val.ToString().Replace('/', '\\');
                            if (Directory.Exists(p))
                            {
                                return p;
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return string.Empty;
        }

        public static Dictionary<string, string> LoadSteamChineseNames(string steamPath)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(steamPath))
            {
                return map;
            }
            string aiDir = Path.Combine(steamPath, @"appcache\appinfo");
            if (!Directory.Exists(aiDir))
            {
                return map;
            }
            try
            {
                string[] shards = Directory.GetFiles(aiDir, "appinfo_*.vdf");
                for (int i = 0; i < shards.Length; i++)
                {
                    ParseAppInfoV30Shard(shards[i], map);
                }
            }
            catch
            {
            }
            return map;
        }

        private static void ParseAppInfoV30Shard(string path, Dictionary<string, string> output)
        {
            try
            {
                byte[] data = File.ReadAllBytes(path);
                if (data.Length < 36)
                {
                    return;
                }
                uint magic = BitConverter.ToUInt32(data, 0);
                if (magic != 0x0756442Au)
                {
                    return;
                }
                uint strCount = BitConverter.ToUInt32(data, 24);
                uint strBytes = BitConverter.ToUInt32(data, 28);
                uint dataBytes = BitConverter.ToUInt32(data, 32);
                long dataStartLong = (long)data.Length - dataBytes;
                long strStartLong = dataStartLong - strBytes;
                if (strStartLong < 36 || dataStartLong > data.Length || strStartLong >= dataStartLong)
                {
                    return;
                }
                int strStart = (int)strStartLong;
                int dataStart = (int)dataStartLong;

                List<string> strs = new List<string>((int)Math.Min(strCount, 2048u));
                int sp = strStart;
                while (sp < dataStart && strs.Count < (int)strCount)
                {
                    int end = Array.IndexOf<byte>(data, 0, sp, dataStart - sp);
                    if (end < 0)
                    {
                        break;
                    }
                    strs.Add(Encoding.UTF8.GetString(data, sp, end - sp));
                    sp = end + 1;
                }

                string[] strTable = strs.ToArray();
                int pos = dataStart;
                while (pos + 25 <= data.Length)
                {
                    if (!IsAppInfoRootHeader(data, pos))
                    {
                        int next = FindNextAppInfoRoot(data, pos + 1);
                        if (next < 0)
                        {
                            break;
                        }
                        pos = next;
                    }

                    int afterNode = ParseVdfRootApp(data, pos, strTable, output);
                    pos = Math.Max(afterNode, pos + 1);
                }
            }
            catch
            {
            }
        }

        private static bool IsAppInfoRootHeader(byte[] data, int pos)
        {
            return pos + 6 <= data.Length
                && data[pos] == 0
                && data[pos + 1] == 0
                && data[pos + 2] == 0
                && data[pos + 3] == 0
                && data[pos + 4] == 0
                && data[pos + 5] == 2;
        }

        private static int FindNextAppInfoRoot(byte[] data, int startPos)
        {
            int limit = data.Length - 6;
            for (int i = startPos; i <= limit; i++)
            {
                if (data[i] == 0 && data[i + 1] == 0 && data[i + 2] == 0 && data[i + 3] == 0 && data[i + 4] == 0 && data[i + 5] == 2)
                {
                    return i;
                }
            }
            return -1;
        }

        private static int ParseVdfRootApp(byte[] data, int pos, string[] strTable, Dictionary<string, string> output)
        {
            int o = pos;
            string appId = string.Empty;
            string schinese = string.Empty;
            string tchinese = string.Empty;
            int endOffset = ReadVdfObject(data, o, strTable, 0, string.Empty, ref appId, ref schinese, ref tchinese);
            if (!string.IsNullOrEmpty(appId))
            {
                string chosen = !string.IsNullOrEmpty(schinese) ? schinese : tchinese;
                if (!string.IsNullOrEmpty(chosen))
                {
                    output[appId] = CleanGameDisplayName(chosen);
                }
            }
            return endOffset;
        }

        private static int ReadVdfObject(
            byte[] data, int offset, string[] strTable, int depth, string path,
            ref string appId, ref string schinese, ref string tchinese)
        {
            int o = offset;
            if (depth > 20)
            {
                return o;
            }
            while (o < data.Length)
            {
                byte t = data[o++];
                if (t == 8)
                {
                    break;
                }
                if (o + 4 > data.Length)
                {
                    break;
                }
                uint keyIdx = BitConverter.ToUInt32(data, o);
                o += 4;
                string key = keyIdx < (uint)strTable.Length ? strTable[keyIdx] : string.Empty;
                string childPath = string.IsNullOrEmpty(path) ? key : (path + "/" + key);

                if (t == 0)
                {
                    o = ReadVdfObject(data, o, strTable, depth + 1, childPath, ref appId, ref schinese, ref tchinese);
                }
                else if (t == 1)
                {
                    int end = Array.IndexOf<byte>(data, 0, o, data.Length - o);
                    if (end < 0)
                    {
                        return data.Length;
                    }
                    if (string.Equals(childPath, "appinfo/common/name_localized/schinese", StringComparison.OrdinalIgnoreCase))
                    {
                        schinese = Encoding.UTF8.GetString(data, o, end - o);
                    }
                    else if (string.Equals(childPath, "appinfo/common/name_localized/tchinese", StringComparison.OrdinalIgnoreCase))
                    {
                        tchinese = Encoding.UTF8.GetString(data, o, end - o);
                    }
                    o = end + 1;
                }
                else if (t == 2)
                {
                    if (o + 4 > data.Length) return data.Length;
                    if (string.Equals(childPath, "appinfo/appid", StringComparison.OrdinalIgnoreCase))
                    {
                        appId = BitConverter.ToUInt32(data, o).ToString();
                    }
                    o += 4;
                }
                else if (t == 3 || t == 4 || t == 6)
                {
                    if (o + 4 > data.Length) return data.Length;
                    o += 4;
                }
                else if (t == 7)
                {
                    if (o + 8 > data.Length) return data.Length;
                    o += 8;
                }
                else if (t == 5)
                {
                    while (o + 1 < data.Length && (data[o] != 0 || data[o + 1] != 0))
                    {
                        o += 2;
                    }
                    o = Math.Min(data.Length, o + 2);
                }
                else
                {
                    break;
                }
            }
            return o;
        }

        public static string FindSteamCoverPath(string steamPath, string appId)
        {
            if (string.IsNullOrEmpty(steamPath) || string.IsNullOrEmpty(appId))
            {
                return string.Empty;
            }
            string cacheDir = Path.Combine(steamPath, Path.Combine(@"appcache\librarycache", appId));
            if (!Directory.Exists(cacheDir))
            {
                return string.Empty;
            }

            try
            {
                List<string> files = new List<string>();
                files.AddRange(Directory.GetFiles(cacheDir));
                string[] subDirs = Directory.GetDirectories(cacheDir);
                for (int i = 0; i < subDirs.Length; i++)
                {
                    try
                    {
                        files.AddRange(Directory.GetFiles(subDirs[i]));
                    }
                    catch
                    {
                    }
                }

                for (int p = 0; p < CoverPreferences.Length; p++)
                {
                    string target = CoverPreferences[p];
                    for (int f = 0; f < files.Count; f++)
                    {
                        if (string.Equals(Path.GetFileName(files[f]), target, StringComparison.OrdinalIgnoreCase))
                        {
                            return files[f];
                        }
                    }
                }

                for (int f = 0; f < files.Count; f++)
                {
                    string fn = Path.GetFileName(files[f]).ToLowerInvariant();
                    if ((fn.EndsWith(".jpg") || fn.EndsWith(".png")) && !fn.Contains("blur") && !fn.Contains("logo"))
                    {
                        FileInfo fi = new FileInfo(files[f]);
                        if (fi.Length > 5000)
                        {
                            return files[f];
                        }
                    }
                }
            }
            catch
            {
            }
            return string.Empty;
        }

        public static bool EnrichAndMergeGames(AppConfig config, out int addedCount)
        {
            addedCount = 0;
            if (config == null)
            {
                return false;
            }
            if (config.WatchedGames == null)
            {
                config.WatchedGames = new List<WatchedGameItem>();
            }

            bool modified = false;
            List<WatchedGameItem> scanned = ScanAllInstalledGames();
            Dictionary<string, WatchedGameItem> scannedByProc = new Dictionary<string, WatchedGameItem>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < scanned.Count; i++)
            {
                string key = NormalizeProcessName(scanned[i].ProcessName);
                if (!string.IsNullOrEmpty(key) && !scannedByProc.ContainsKey(key))
                {
                    scannedByProc.Add(key, scanned[i]);
                }
            }

            HashSet<string> existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < config.WatchedGames.Count; i++)
            {
                WatchedGameItem item = config.WatchedGames[i];
                if (item == null || string.IsNullOrEmpty(item.ProcessName))
                {
                    continue;
                }
                string key = NormalizeProcessName(item.ProcessName);
                existing.Add(key);

                WatchedGameItem match;
                if (scannedByProc.TryGetValue(key, out match))
                {
                    if (!string.IsNullOrEmpty(match.SteamAppId) && item.SteamAppId != match.SteamAppId)
                    {
                        item.SteamAppId = match.SteamAppId;
                        modified = true;
                    }
                    if (!string.IsNullOrEmpty(match.CoverPath) && item.CoverPath != match.CoverPath && File.Exists(match.CoverPath))
                    {
                        item.CoverPath = match.CoverPath;
                        modified = true;
                    }
                    if (string.Equals(item.Source, "热门网游预设", StringComparison.OrdinalIgnoreCase))
                    {
                        item.Source = "预设";
                        modified = true;
                    }
                    bool curHasCjk = ContainsCjk(item.DisplayName);
                    bool newHasCjk = ContainsCjk(match.DisplayName);
                    bool hasNoise = !string.IsNullOrEmpty(item.DisplayName)
                        && (item.DisplayName.IndexOf('™') >= 0
                            || item.DisplayName.IndexOf('®') >= 0
                            || Regex.IsMatch(item.DisplayName, @"\(\d{5,}\)\s*$"));
                    bool isOldPreset = !string.IsNullOrEmpty(item.DisplayName) && OldEnglishPresetNames.Contains(item.DisplayName.Trim());
                    if ((newHasCjk && !curHasCjk) || hasNoise || isOldPreset)
                    {
                        if (!string.Equals(item.DisplayName, match.DisplayName, StringComparison.Ordinal))
                        {
                            item.DisplayName = match.DisplayName;
                            modified = true;
                        }
                    }
                }
                else
                {
                    if (string.Equals(item.Source, "热门网游预设", StringComparison.OrdinalIgnoreCase))
                    {
                        item.Source = "预设";
                        modified = true;
                    }
                    string resolved = ResolveChineseDisplayName(item.SteamAppId, item.ProcessName, item.DisplayName, null);
                    if (!string.IsNullOrEmpty(resolved) && !string.Equals(item.DisplayName, resolved, StringComparison.Ordinal))
                    {
                        bool curHasCjk = ContainsCjk(item.DisplayName);
                        bool resHasCjk = ContainsCjk(resolved);
                        if ((resHasCjk && !curHasCjk) || item.DisplayName.IndexOf('™') >= 0 || Regex.IsMatch(item.DisplayName, @"\(\d{5,}\)\s*$"))
                        {
                            item.DisplayName = resolved;
                            modified = true;
                        }
                    }
                }
            }

            HashSet<string> userExcluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (config.ExcludedProcesses != null)
            {
                for (int i = 0; i < config.ExcludedProcesses.Count; i++)
                {
                    if (!string.IsNullOrEmpty(config.ExcludedProcesses[i]))
                    {
                        userExcluded.Add(NormalizeProcessName(config.ExcludedProcesses[i]));
                    }
                }
            }

            for (int i = 0; i < scanned.Count; i++)
            {
                WatchedGameItem item = scanned[i];
                string key = NormalizeProcessName(item.ProcessName);
                if (IsExcludedProcessName(key) || userExcluded.Contains(key))
                {
                    continue;
                }
                if (!existing.Contains(key))
                {
                    existing.Add(key);
                    config.WatchedGames.Add(item);
                    addedCount++;
                    modified = true;
                }
            }
            return modified;
        }

        public static int MergeScannedGames(AppConfig config)
        {
            int added;
            EnrichAndMergeGames(config, out added);
            return added;
        }

        public static List<RunningGameMatch> FindRunningWatchedGames(AppConfig config)
        {
            List<RunningGameMatch> running = new List<RunningGameMatch>();
            if (config == null || config.WatchedGames == null || config.WatchedGames.Count == 0)
            {
                return running;
            }

            HashSet<string> excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (config.ExcludedProcesses != null)
            {
                for (int i = 0; i < config.ExcludedProcesses.Count; i++)
                {
                    if (!string.IsNullOrEmpty(config.ExcludedProcesses[i]))
                    {
                        excluded.Add(NormalizeProcessName(config.ExcludedProcesses[i]));
                    }
                }
            }

            Dictionary<string, WatchedGameItem> enabledMap = new Dictionary<string, WatchedGameItem>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < config.WatchedGames.Count; i++)
            {
                WatchedGameItem item = config.WatchedGames[i];
                if (item == null || !item.Enabled || string.IsNullOrEmpty(item.ProcessName))
                {
                    continue;
                }
                string norm = NormalizeProcessName(item.ProcessName);
                if (!excluded.Contains(norm) && !enabledMap.ContainsKey(norm))
                {
                    enabledMap.Add(norm, item);
                }
            }

            if (enabledMap.Count == 0)
            {
                return running;
            }

            HashSet<string> matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<Win32.FastProcessEntry> procs = Win32.EnumerateProcessesFast();
            for (int i = 0; i < procs.Count; i++)
            {
                string name = procs[i].NameWithoutExt;
                WatchedGameItem item;
                if (enabledMap.TryGetValue(name, out item) && !matched.Contains(name))
                {
                    matched.Add(name);
                    running.Add(new RunningGameMatch(item, procs[i].Pid));
                }
            }

            return running;
        }

        public static List<WatchedGameItem> GetRunningWatchedGames(AppConfig config)
        {
            List<RunningGameMatch> matches = FindRunningWatchedGames(config);
            List<WatchedGameItem> items = new List<WatchedGameItem>(matches.Count);
            for (int i = 0; i < matches.Count; i++)
            {
                items.Add(matches[i].Item);
            }
            return items;
        }

        public static List<CandidateProcessInfo> GetCandidateProcesses()
        {
            List<CandidateProcessInfo> list = new List<CandidateProcessInfo>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int selfPid = Process.GetCurrentProcess().Id;

            Process[] procs = Process.GetProcesses();
            for (int i = 0; i < procs.Length; i++)
            {
                Process p = procs[i];
                try
                {
                    if (p.Id == selfPid)
                    {
                        continue;
                    }
                    string name = p.ProcessName;
                    if (seen.Contains(name) || IsExcludedProcessName(name))
                    {
                        continue;
                    }
                    string title = string.Empty;
                    try
                    {
                        title = p.MainWindowTitle ?? string.Empty;
                    }
                    catch
                    {
                    }
                    string path = string.Empty;
                    try
                    {
                        path = Win32.QueryProcessImagePath(p.Id);
                    }
                    catch
                    {
                    }

                    // Show windowed processes or non-Windows-system executables.
                    bool hasWindow = !string.IsNullOrEmpty(title);
                    bool isWindowsDir = !string.IsNullOrEmpty(path) &&
                        path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase);
                    if (!hasWindow && isWindowsDir)
                    {
                        continue;
                    }
                    if (!hasWindow && string.IsNullOrEmpty(path))
                    {
                        continue;
                    }

                    seen.Add(name);
                    CandidateProcessInfo info = new CandidateProcessInfo();
                    info.ProcessName = name;
                    info.WindowTitle = title;
                    info.FilePath = path;
                    list.Add(info);
                }
                catch
                {
                }
                finally
                {
                    p.Dispose();
                }
            }

            list.Sort(delegate(CandidateProcessInfo a, CandidateProcessInfo b)
            {
                bool aHasWin = !string.IsNullOrEmpty(a.WindowTitle);
                bool bHasWin = !string.IsNullOrEmpty(b.WindowTitle);
                if (aHasWin != bHasWin)
                {
                    return aHasWin ? -1 : 1;
                }
                return string.Compare(a.ProcessName, b.ProcessName, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        public static string NormalizeProcessName(string nameOrPath)
        {
            if (string.IsNullOrEmpty(nameOrPath))
            {
                return string.Empty;
            }
            string s = nameOrPath.Trim();
            if (s.IndexOf('\\') >= 0 || s.IndexOf('/') >= 0)
            {
                s = Path.GetFileNameWithoutExtension(s);
            }
            else if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(0, s.Length - 4);
            }
            return s.Trim();
        }

        private static void ScanSteamGames(List<WatchedGameItem> results, HashSet<string> seen)
        {
            try
            {
                string steamPath = GetInstalledSteamPath();
                if (string.IsNullOrEmpty(steamPath))
                {
                    return;
                }

                Dictionary<string, string> steamLocalized = LoadSteamChineseNames(steamPath);

                List<string> libraries = new List<string>();
                libraries.Add(steamPath);

                string vdfPath = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdfPath))
                {
                    string vdf = File.ReadAllText(vdfPath, Encoding.UTF8);
                    MatchCollection matches = Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\"");
                    for (int i = 0; i < matches.Count; i++)
                    {
                        string lib = matches[i].Groups[1].Value.Replace("\\\\", "\\").Replace('/', '\\');
                        if (!string.IsNullOrEmpty(lib) && Directory.Exists(lib))
                        {
                            bool exists = false;
                            for (int j = 0; j < libraries.Count; j++)
                            {
                                if (string.Equals(libraries[j], lib, StringComparison.OrdinalIgnoreCase))
                                {
                                    exists = true;
                                    break;
                                }
                            }
                            if (!exists)
                            {
                                libraries.Add(lib);
                            }
                        }
                    }
                }

                for (int i = 0; i < libraries.Count; i++)
                {
                    string steamAppsDir = Path.Combine(libraries[i], "steamapps");
                    if (!Directory.Exists(steamAppsDir))
                    {
                        continue;
                    }
                    string[] manifests = Directory.GetFiles(steamAppsDir, "appmanifest_*.acf");
                    for (int j = 0; j < manifests.Length; j++)
                    {
                        try
                        {
                            string content = File.ReadAllText(manifests[j], Encoding.UTF8);
                            Match mAppId = Regex.Match(content, "\"appid\"\\s+\"(\\d+)\"");
                            Match mName = Regex.Match(content, "\"name\"\\s+\"([^\"]+)\"");
                            Match mDir = Regex.Match(content, "\"installdir\"\\s+\"([^\"]+)\"");
                            if (!mAppId.Success || !mDir.Success)
                            {
                                continue;
                            }
                            string appId = mAppId.Groups[1].Value;
                            if (ExcludedSteamAppIds.Contains(appId))
                            {
                                continue;
                            }
                            string gameName = mName.Success ? mName.Groups[1].Value : mDir.Groups[1].Value;
                            string gameDir = Path.Combine(steamAppsDir, Path.Combine("common", mDir.Groups[1].Value));
                            if (!Directory.Exists(gameDir))
                            {
                                continue;
                            }
                            string primaryExe = FindPrimaryExecutable(gameDir, 3);
                            if (!string.IsNullOrEmpty(primaryExe))
                            {
                                string procName = Path.GetFileNameWithoutExtension(primaryExe);
                                if (!seen.Contains(procName) && !IsExcludedProcessName(procName))
                                {
                                    seen.Add(procName);
                                    string localizedName = ResolveChineseDisplayName(appId, procName, gameName, steamLocalized);
                                    string coverPath = FindSteamCoverPath(steamPath, appId);
                                    results.Add(new WatchedGameItem(procName, localizedName, "Steam", true, appId, coverPath));
                                }
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("扫描 Steam 游戏时出错: " + ex.Message);
            }
        }

        private static void ScanEpicGames(List<WatchedGameItem> results, HashSet<string> seen)
        {
            try
            {
                string manifestDir = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
                if (Directory.Exists(manifestDir))
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    string[] items = Directory.GetFiles(manifestDir, "*.item");
                    for (int i = 0; i < items.Length; i++)
                    {
                        try
                        {
                            string json = File.ReadAllText(items[i], Encoding.UTF8);
                            Dictionary<string, object> dict = js.Deserialize<Dictionary<string, object>>(json);
                            if (dict == null)
                            {
                                continue;
                            }
                            string displayName = dict.ContainsKey("DisplayName") && dict["DisplayName"] != null
                                ? dict["DisplayName"].ToString()
                                : string.Empty;
                            string installLoc = dict.ContainsKey("InstallLocation") && dict["InstallLocation"] != null
                                ? dict["InstallLocation"].ToString()
                                : string.Empty;
                            string launchExe = dict.ContainsKey("LaunchExecutable") && dict["LaunchExecutable"] != null
                                ? dict["LaunchExecutable"].ToString()
                                : string.Empty;

                            string chosenExe = string.Empty;
                            if (!string.IsNullOrEmpty(launchExe))
                            {
                                string candidate = Path.GetFileNameWithoutExtension(launchExe);
                                if (!IsExcludedProcessName(candidate))
                                {
                                    chosenExe = candidate;
                                }
                            }
                            if (string.IsNullOrEmpty(chosenExe) && !string.IsNullOrEmpty(installLoc) && Directory.Exists(installLoc))
                            {
                                string primary = FindPrimaryExecutable(installLoc, 3);
                                if (!string.IsNullOrEmpty(primary))
                                {
                                    chosenExe = Path.GetFileNameWithoutExtension(primary);
                                }
                            }
                            if (!string.IsNullOrEmpty(chosenExe) && !seen.Contains(chosenExe) && !IsExcludedProcessName(chosenExe))
                            {
                                seen.Add(chosenExe);
                                string localizedName = ResolveChineseDisplayName(string.Empty, chosenExe, string.IsNullOrEmpty(displayName) ? chosenExe : displayName, null);
                                results.Add(new WatchedGameItem(chosenExe, localizedName, "Epic", true));
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("扫描 Epic Manifest 时出错: " + ex.Message);
            }

            ScanFolderGames(@"D:\Epic Games", "Epic", results, seen);
        }

        private static void ScanFolderGames(string rootDir, string sourceLabel, List<WatchedGameItem> results, HashSet<string> seen)
        {
            if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir))
            {
                return;
            }
            try
            {
                string[] subDirs = Directory.GetDirectories(rootDir);
                for (int i = 0; i < subDirs.Length; i++)
                {
                    string dirName = Path.GetFileName(subDirs[i]);
                    if (string.IsNullOrEmpty(dirName) || IsExcludedProcessName(dirName))
                    {
                        continue;
                    }
                    if (string.Equals(dirName, "rail_apps", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(dirName, "common_apps", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(dirName, "downloading", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(dirName, "temp", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    string primary = FindPrimaryExecutable(subDirs[i], 3);
                    if (!string.IsNullOrEmpty(primary))
                    {
                        string procName = Path.GetFileNameWithoutExtension(primary);
                        if (!seen.Contains(procName) && !IsExcludedProcessName(procName))
                        {
                            seen.Add(procName);
                            string localizedName = ResolveChineseDisplayName(string.Empty, procName, dirName, null);
                            results.Add(new WatchedGameItem(procName, localizedName, sourceLabel, true));
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static string FindPrimaryExecutable(string rootDir, int maxDepth)
        {
            List<FileInfo> candidates = new List<FileInfo>();
            CollectExecutables(rootDir, 0, maxDepth, candidates);
            if (candidates.Count == 0)
            {
                return string.Empty;
            }

            FileInfo best = null;
            for (int i = 0; i < candidates.Count; i++)
            {
                FileInfo fi = candidates[i];
                string baseName = Path.GetFileNameWithoutExtension(fi.Name);
                if (IsExcludedProcessName(baseName))
                {
                    continue;
                }
                if (fi.FullName.IndexOf(@"\__Installer\", StringComparison.OrdinalIgnoreCase) >= 0
                    || fi.FullName.IndexOf(@"\_CommonRedist\", StringComparison.OrdinalIgnoreCase) >= 0
                    || fi.FullName.IndexOf(@"\Redist\", StringComparison.OrdinalIgnoreCase) >= 0
                    || fi.FullName.IndexOf(@"\EAAntiCheat\", StringComparison.OrdinalIgnoreCase) >= 0
                    || fi.FullName.IndexOf(@"\EasyAntiCheat\", StringComparison.OrdinalIgnoreCase) >= 0
                    || fi.FullName.IndexOf(@"\BattlEye\", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                if (best == null || fi.Length > best.Length)
                {
                    best = fi;
                }
            }
            return best != null ? best.FullName : string.Empty;
        }

        private static void CollectExecutables(string dir, int depth, int maxDepth, List<FileInfo> output)
        {
            if (depth > maxDepth)
            {
                return;
            }
            try
            {
                string[] files = Directory.GetFiles(dir, "*.exe");
                for (int i = 0; i < files.Length; i++)
                {
                    try
                    {
                        output.Add(new FileInfo(files[i]));
                    }
                    catch
                    {
                    }
                }
                if (depth < maxDepth)
                {
                    string[] subDirs = Directory.GetDirectories(dir);
                    for (int i = 0; i < subDirs.Length; i++)
                    {
                        string name = Path.GetFileName(subDirs[i]);
                        if (string.Equals(name, "Engine", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "DirectX", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "_CommonRedist", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "__Installer", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "EAAntiCheat", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "EasyAntiCheat", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "BattlEye", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        CollectExecutables(subDirs[i], depth + 1, maxDepth, output);
                    }
                }
            }
            catch
            {
            }
        }
    }
}
