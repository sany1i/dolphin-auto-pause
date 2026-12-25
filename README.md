# 海豚加速器自动暂停守护 (`dolphin-auto-pause`)

专为 **海豚加速器 7.4.0**（计时会员 `PC_TIMING`）打造的 Windows 原生游戏结束自动暂停守护工具。

单文件原生 x64 托盘程序，**零外部依赖**——无需安装 .NET 8 / Python / Node.js，直接用 Windows 系统自带的 `csc.exe`（.NET Framework 4.x）即可一秒编译。

## 核心特性

- **双模式暂停（随时在面板或托盘右键切换）**
  - **直接关闭海豚（默认，推荐）**：向海豚自带的隐藏托盘消息窗 `DolphinTrayMsgWnd` 发送原生退出指令 `WM_COMMAND(1002)`（等价于右键托盘点「退出」）。0 动鼠标、0 抢焦点、不弹窗、不闪窗，海豚优雅退出并停止计费，同时释放自身约 200MB 内存。
  - **仅停止加速**：保留海豚常驻托盘，支持设置「键鼠静止 N 秒后再点击」（`0–30s`）。通过 `PrintWindow` 后台抓取窗口并动态适配 100% / 150% / 200% DPI，定位旋转停止环与白色停止图标执行停止并由日志闭环校验。
- **快捷方式伴随启停（零后台残留）**
  - 一键绑定桌面与开始菜单的原「海豚加速器」快捷方式（保留原图标与工作目录）。双击海豚图标时会**先秒开 `DolphinQ.exe`**，随后静默驻留托盘守护；彻底退出海豚约 5 秒后本工具自动退出。
  - 在海豚未运行时直接打开本程序不会自动退出，方便随时调整规则。
- **超低占用自适应检测**
  - 待机时不扫描游戏进程（默认 15s）；游戏中仅做单 PID 存活检查（默认 10s）；进入退出倒计时才切至 1s。
  - 托盘后台模式下延迟创建控制面板，关闭面板后自动释放界面并回收工作集内存（常驻工作集通常 `< 1 MB`）。
- **Obsidian 深色界面 + Steam 官方中文封面墙**
  - 全套自绘深色 WinForms 控件，适配 4K 高分屏（PerMonitorV2）。
  - 100% 离线解析 Steam 本地 `appcache\appinfo\appinfo_*.vdf`（v30）官方中文名并读取 `appcache\librarycache\<appid>\` 2:3 竖版封面海报；支持 `已安装 / 全部 / 预设` 筛选、实时搜索、右键「重命名」与悬停移除。
  - 同时兼容 Epic / EA / WeGame 常见游戏目录扫描与自定义添加进程 / `.exe`。

## 安全与合规声明

本项目仅通过以下**标准、安全、只读**机制工作：
- 只读增量解析海豚本地日志 `accelerator.log`（`FileShare.ReadWrite | FileShare.Delete`）判断加速/待机状态；
- 标准 Windows 窗口消息与 UI 自动化（`DolphinTrayMsgWnd` 菜单命令 / `PrintWindow`）；
- **不注入任何进程/DLL、不修改海豚客户端文件、不解密海豚加密数据、不调用私有云端接口**。

> 说明：由于 `DolphinQ.exe` 以管理员权限运行，本程序会按 Windows UIPI 规范请求管理员权限，以便正常发送托盘退出指令或控制窗口。

## 下载使用

前往 [GitHub Releases](https://github.com/sany1i/dolphin-auto-pause/releases/latest) 下载预编译成品（Windows 10 / 11 x64，零外部依赖，双击即用）：

- `DolphinAutoPause-v1.0.0.exe`：单文件可执行程序，下载后直接运行即可。
- `DolphinAutoPause-v1.0.0-win-x64.zip`：便携压缩包（含 `海豚自动暂停.exe`、`README.md` 与 `LICENSE`），解压后运行。

## 从源码编译

需要 Windows 10 / 11（自带 .NET Framework 4.x 与 `csc.exe`）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\src\build.ps1
```

编译产物为仓库根目录下的 `海豚自动暂停.exe`。

## 使用方法

1. 运行 `海豚自动暂停.exe`，在「总览 → 系统 → 海豚快捷方式」中点击 **绑定**。
2. 之后正常双击桌面或开始菜单的「海豚加速器」图标即可伴随启动与退出。
3. 在「监测游戏」页面可勾选/停用游戏、搜索筛选、添加运行进程或 `.exe`，右键任意卡片可 **重命名** 或 **移除**。
4. 在「总览 → 暂停方式」或托盘右键菜单可随时切换 **直接关闭海豚** / **仅停止加速**。

## 命令行参数

- `--launch-dolphin`：供海豚快捷方式调用，优先秒开 `DolphinQ.exe` 并静默驻留托盘守护
- `--bind-shortcuts` / `--unbind-shortcuts`：命令行绑定或还原海豚快捷方式
- `--minimized`：启动时直接隐藏到系统托盘
- `--self-test-out=<路径>`：运行无头单元测试并输出报告（退出码 `0` 表示全部通过）
- `--diag-out=<路径>`：对当前运行的海豚加速器执行只读诊断并输出报告
- `--stop-now-out=<路径> [--mode=SilentExit|KeepWindowClick]`：立即触发一次停止加速测试并输出报告

## 目录结构

```text
├── src/
│   ├── build.ps1               # 使用系统 csc.exe 一键编译
│   ├── generate_icon.ps1       # 生成 app.ico 图标
│   ├── app.ico / app.manifest  # 图标与清单（requireAdministrator + PerMonitorV2）
│   ├── Program.cs              # 入口与命令行参数
│   ├── Config.cs               # JSON 配置（自动迁移 v5）
│   ├── DolphinStateMonitor.cs  # 增量只读解析 accelerator.log
│   ├── DolphinStopper.cs       # 双模式停止（原生托盘退出 / 视觉定位点击）
│   ├── GameScanner.cs          # Steam v30 中文名、本地封面与多平台游戏扫描
│   ├── AutoPauseEngine.cs      # 自适应轮询状态机
│   ├── ShortcutLinker.cs       # 快捷方式伴随启停绑定
│   ├── AutoStartManager.cs     # 可选计划任务开机自启
│   ├── UiControls.cs           # 深色自绘控件与封面海报卡片
│   ├── MainForm.cs             # 主界面（总览 / 监测游戏 / 记录与日志）
│   ├── ProcessPickerDialog.cs  # 进程选择弹窗
│   ├── TrayApp.cs              # 系统托盘与延迟 UI 管理
│   ├── Logger.cs               # 滚动日志
│   └── SelfTest.cs             # 10 项单元测试与实时诊断
├── LICENSE
└── README.md
```

## 开源协议

[MIT License](./LICENSE)
