# MPlayer 项目手册

> 文档基准日期：2026-12-26
> 适用版本：`0.1.0-alpha.9`（早期开发阶段）

本文档是 MPlayer 的全量工程手册，记录当前代码的真实行为、架构、数据格式、构建方式、设计决策、验证记录、已知限制和维护方法。`README.md` 是快速入口，本手册是项目的事实基线。

---

## 目录

1. [项目概览](#1-项目概览)
2. [当前功能清单](#2-当前功能清单)
3. [技术栈与环境](#3-技术栈与环境)
4. [仓库结构](#4-仓库结构)
5. [总体架构](#5-总体架构)
6. [应用启动与关闭流程](#6-应用启动与关闭流程)
7. [界面结构与视觉规范](#7-界面结构与视觉规范)
8. [交互行为](#8-交互行为)
9. [播放引擎与队列规则](#9-播放引擎与队列规则)
10. [音乐库服务](#10-音乐库服务)
11. [封面缓存](#11-封面缓存)
12. [主题、Mica 与标题栏](#12-主题mica-与标题栏)
13. [数据目录与持久化格式](#13-数据目录与持久化格式)
14. [日志与错误处理](#14-日志与错误处理)
15. [核心类与接口速查](#15-核心类与接口速查)
16. [构建、运行与发布产物](#16-构建运行与发布产物)
17. [开发与调试指南](#17-开发与调试指南)
18. [测试与验证记录](#18-测试与验证记录)
19. [已知限制与技术债](#19-已知限制与技术债)
20. [设计决策记录](#20-设计决策记录)
21. [演进历史](#21-演进历史)
22. [常见问题](#22-常见问题)
23. [后续路线建议](#23-后续路线建议)
24. [许可证与第三方声明](#24-许可证与第三方声明)

---

## 1. 项目概览

MPlayer 是一个面向 Windows 的本地音频播放器，使用纯 WinUI 3、XAML 和 C# 实现。

当前版本的核心定位：

- 只播放本机音频文件，不上传、不下载、不联网。
- 以 Windows 11 原生应用观感为目标。
- 使用 Windows 系统播放器和系统媒体控件处理音频。
- 使用 `NavigationView`、`ListView`、`AutoSuggestBox`、`ContentDialog`、`InfoBar`、`Slider` 等原生控件。
- 使用 `MicaBackdrop`、系统强调色和 Fluent 主题资源。
- 界面文案为简体中文。
- 当前只支持 Windows x64。

项目不是：

- 在线音乐平台。
- 音乐库标签编辑器。
- 音频转码器。
- 视频播放器。
- 需要 WebView2 页面承载前端的混合应用。

---

## 2. 当前功能清单

### 2.1 音乐库

- 通过系统文件选择器一次选择多个音频文件。
- 通过系统文件夹选择器递归添加音乐文件夹。
- 支持把一个或多个文件、文件夹拖入主窗口。
- 自动去重。
- 支持搜索歌曲标题、文件名、相对路径和格式。
- 支持从列表移除单首歌曲。
- 支持通过确认对话框清空整个音乐库。
- 不复制源音频文件，不删除源音频文件。
- 启动时自动移除已经不存在的源文件。

当前支持的扩展名：

```text
.mp3
.flac
.wav
.m4a
.aac
.ogg
.opus
```

实际能否解码由本机 Windows 媒体组件和系统编解码器决定。

### 2.2 播放控制

- 播放、暂停。
- 上一首、下一首。
- 拖动进度条跳转。
- 音量滑块。
- 鼠标悬停在静音按钮（音量图标）或音量滑块控件上时，可用滚轮调节音量：向上增加、向下降低；每档步长来自 `autoexec.json` 的 `volumeWheelStepPercent`（默认 2%，0 表示禁用）。
- 静音、取消静音。
- 列表循环、单曲循环、顺序播放。
- 随机播放。
- 双击式行为不存在；单击列表行即切歌并播放。
- “播放全部”会从队列第一首开始播放。
- 当前歌曲播放结束后自动切歌。

### 2.3 队列规则

- 播放队列就是音乐库的完整歌曲集合。
- 搜索只过滤界面中可见的歌曲，不改变实际队列顺序。
- 上一首、下一首基于完整队列，不基于搜索结果。
- 顺序模式到达队尾时停止。
- 列表循环到达队尾后回到第一首。
- 单曲循环会在当前歌曲结束后重新播放。
- 随机模式在未播放候选中选择，并维护当前会话内的随机历史。

### 2.4 封面

- 歌曲加入或用户主动切歌时，在后台读取封面；启动恢复音乐库时只读取已持久化的封面缓存。
- 缓存位于 `cache/covers/`，文件名为曲目 TrackID，保存系统缩略图的原始字节。
- 启动阶段缓存未命中时直接保留回退图标，不调用 Shell 缩略图提供程序；新导入或用户主动选择/切歌时缓存未命中，才使用 Windows `StorageFile.GetThumbnailAsync(ThumbnailMode.MusicView, ...)` 并在解码成功后写入缓存。
- 解码后的 `BitmapImage` 挂到进程内 `TrackItem.CoverImage`；磁盘缓存文件跨重启持久化。
- 当前版本尚未在移除歌曲或清空音乐库时删除封面缓存，也未实现启动孤儿扫描或源文件变更失效。
- 无封面时：
  - 列表行显示音乐图标。
  - 底部栏显示标题首字母。
  - “正在播放”页显示标题首字母或音乐图标。

### 2.5 外观与窗口

- 侧栏底部提供“设置”选项卡；原侧栏“外观”和“关于”入口均迁入设置页。
- “设置 → 外观”页面包含：
  - **选择模式**：`ComboBox`，顺序为“跟随系统”、“深色”、“浅色”。
  - **透明效果**：`ToggleSwitch`，副标题“取决于 Windows 是否启用了「透明效果」”。系统关闭透明效果时开关强制为关且禁用，同时 MPlayer 使用纯色背景；系统启用时允许用户开关 MPlayer 的 Mica 透明效果。
  - **主题色**：“跟随系统”选项加 36 个 Windows 11 预设颜色；手动选择后即时覆盖 MPlayer 的强调色画刷，按钮、导航指示、滑块、开关等同步变色。
- Mica 窗口背景；关闭透明效果时回退到 Fluent 纯色窗口背景。
- 自定义 XAML 标题栏：应用图标、名称、系统最小化/最大化/关闭按钮。
- 标题栏按钮颜色随实际主题切换。
- 窗口尺寸变化时自动切换紧凑导航和紧凑播放栏。

### 2.6 状态恢复

持久化拆分为两个固定职责的文件：

- `cache/playback-states.json`：当前曲目 ID、当前播放位置（秒）。
- `userdata/config/autoexec.json`：循环模式、随机播放开关、音量、静音状态、音量滚轮步长百分比、外观模式、透明效果偏好、手动主题色（为空时跟随系统）。

应用重启后恢复上述状态，但不会自动发声，恢复为暂停状态。

### 2.7 系统集成

- `MediaPlayer.SystemMediaTransportControls`。
- 更新系统媒体的标题、艺术家和专辑字段。
- 向系统报告播放/暂停状态。
- 处理系统媒体控制器的上一首、下一首命令。

当前系统媒体元数据固定为：

```text
Title: 当前曲目标题
Artist: 本地音乐
AlbumTitle: 文件扩展名，例如 FLAC
```

### 2.8 关于与开放源代码许可

- 侧栏底部“设置”页提供“关于”和“外观”两个入口。
- 关于页显示应用图标、名称、`版本 0.1.0-alpha.9 · 早期开发阶段`、`Copyright 2026 MRG0721` 和 Apache-2.0 范围。
- 关于页顶部提供返回设置按钮。
- “开放源代码许可”入口打开应用内许可页。
- “在 Github 上查看”入口使用系统默认浏览器打开 `https://github.com/MRG0721/MPlayer`，URL 不显示在界面上。
- 许可页提供 17 个离线许可/声明文档：
  - MPlayer Apache-2.0 全文与 NOTICE。
  - Microsoft .NET Runtime 11.0.1 的 MIT 许可证与第三方声明。
  - Windows App SDK、WinUI、Windows ML Runtime、WebView2、Windows SDK BuildTools、System.Numerics.Tensors 等许可证和第三方声明。
- 其中 16 项来自程序集嵌入资源，另 1 项 Windows SDK BuildTools / SDK.NET.Ref 许可参考为 `LicenseRegistry` 内联文本；离线可查看，不依赖发布目录中的外部文本或网络。
- 后续新增许可时，只需在 `LicenseRegistry.Documents` 中注册并加入嵌入资源。

### 2.9 水印叠加层

- 在完整应用界面之上叠加一层 `testing` 水印，不拦截鼠标或键盘操作。
- 文本按向上倾斜 45° 排列成行，奇数行水平错开半格，并随窗口尺寸重新计算覆盖范围。
- 使用主题第三级文本画刷与 `0.18` 不透明度，适配浅色和深色主题。
- 水印是测试专用标记，必须与程序本体严格隔离，不得污染程序业务代码。
- 水印样式、排布、尺寸、挂载辅助全部封装在独立 `Controls/WatermarkOverlay` 组件中；`MainWindow.xaml` 不引用水印，`MainWindow.xaml.cs` 仅保留受 `#if WATERMARK_ENABLED` 保护的最小挂载调用。
- 水印根据应用版本自动决定：`Version` 带预发布后缀（如 `-alpha.n`、`-beta.n`、`-rc.n`）时编译，正式稳定版本不编译；该行为与 Debug/Release 配置无关。
- `/p:EnableWatermark=true|false` 仅用于本地诊断，不得用于给正式稳定版强制附带水印。

---

## 3. 技术栈与环境

### 3.1 应用技术栈

| 项目 | 值 |
|---|---|
| 语言 | C#，`LangVersion=latest` |
| UI | WinUI 3 / XAML |
| 目标框架 | `net11.0-windows10.0.26100.0` |
| 最低平台版本 | `10.0.19041.0` |
| 架构 | x64 |
| 运行时标识符 | `win-x64` |
| 应用模型 | 非打包桌面应用，`WindowsPackageType=None` |
| Windows App SDK | `2.7.2`，自包含 |
| Windows SDK Build Tools | `10.0.28000.3231` |
| MSIX 工具 | 关闭，`EnableMsixTooling=false` |
| 音频引擎 | `Windows.Media.Playback.MediaPlayer` |
| 独立播放引擎 | `MPlayer.Engine`，纯 C# `net11.0` 类库 |
| 状态存储 | `System.Text.Json` |
| 封面读取 | Windows 音乐缩略图接口 |
| 第三方标签解析库 | 当前没有 |
| Web 前端 | 当前没有 |

项目本身没有设置 `.NET SelfContained=true`。`WindowsAppSDKSelfContained=true` 只表示 Windows App SDK 运行时随普通构建输出复制；运行机器仍需具备与目标框架匹配的 .NET 运行时。便携发布脚本会在 `Publish` 阶段显式设置 `SelfContained=true`，把 .NET 11 Runtime 一并放入分发目录。

### 3.2 审计时本机环境

- .NET SDK：`11.0.101`
- MSBuild：Visual Studio 2026 `18.13.2`
- Windows SDK Include：`10.0.26100.0`
- 当前机器系统强调色为绿色；MPlayer 默认跟随系统，并支持在“设置 → 外观”中手动覆盖。

### 3.3 构建配置

`MPlayer.App.csproj` 关键属性：

```xml
<OutputType>WinExe</OutputType>
<TargetFramework>net11.0-windows10.0.26100.0</TargetFramework>
<TargetPlatformMinVersion>10.0.19041.0</TargetPlatformMinVersion>
<RootNamespace>MPlayer</RootNamespace>
<AssemblyName>MPlayer</AssemblyName>
<Version>0.1.0-alpha.9</Version>
<InformationalVersion>$(Version)</InformationalVersion>
<Platforms>x64</Platforms>
<PlatformTarget>x64</PlatformTarget>
<RuntimeIdentifier>win-x64</RuntimeIdentifier>
<UseWinUI>true</UseWinUI>
<WindowsPackageType>None</WindowsPackageType>
<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>
<EnableMsixTooling>false</EnableMsixTooling>
<Nullable>enable</Nullable>
<ImplicitUsings>enable</ImplicitUsings>
<NuGetAudit>false</NuGetAudit>
<EnableWatermark Condition="'$(EnableWatermark)' == ''">$([System.String]::Copy('$(Version)').Contains('-'))</EnableWatermark>
```

说明：

- `NuGetAudit=false` 是为了在受限网络环境中避免还原时持续访问 NuGet 漏洞源。
- `<InformationalVersion>` 直接引用 `$(Version)`，因此关于页显示版本与预发布水印判断保持一致；`AssemblyVersion`/`FileVersion` 仍按发布策略单独维护。
- `EnableWatermark` 未由外部指定时，根据 `Version` 是否包含 `-` 自动计算：`0.1.0-alpha.9`、`0.3.0-beta.3`、`1.2.0-rc.2` 启用，`0.1.0`、`0.2.0` 等稳定版本禁用。
- 可在命令行用 `/p:EnableWatermark=true` 强制启用，或用 `/p:EnableWatermark=false` 强制禁用；这类覆盖仅限本地诊断，正式稳定版不得强制启用。
- 仅 `EnableWatermark=true` 时定义 `WATERMARK_ENABLED`，并保留 `Controls/WatermarkOverlay.xaml(.cs)` 的 `Page`/`Compile` 项；禁用时会移除这两个构建项。
- 项目没有显式 `Microsoft.Web.WebView2` 包引用；输出目录中的 `WebView2Loader.dll` 是 Windows App SDK/WinUI 依赖链的传递产物，应用当前不使用 WebView。
- `app.manifest` 启用 `PerMonitorV2` DPI 感知和长路径感知。

---

## 4. 仓库结构

当前 50 个源码文件（其中水印组件的 2 个文件仅在 `EnableWatermark=true` 时参与编译）：

```text
MPlayer/
├─ MPlayer.sln
├─ README.md
├─ HANDBOOK.md
├─ LICENSE
├─ NOTICE
├─ THIRD-PARTY-NOTICES/
├─ .editorconfig
├─ .gitignore
├─ .gitattributes
├─ scripts/
│  └─ Package-Portable.ps1
└─ src/
   ├─ MPlayer.App/
   │  ├─ MPlayer.App.csproj
   │  ├─ app.manifest
   │  ├─ App.xaml
   │  ├─ App.xaml.cs
   │  ├─ MainWindow.xaml
   │  ├─ MainWindow.xaml.cs
   │  ├─ Controls/
   │  │  ├─ PlayerBar.xaml
   │  │  ├─ PlayerBar.xaml.cs
   │  │  ├─ WatermarkOverlay.xaml
   │  │  └─ WatermarkOverlay.xaml.cs
   │  ├─ Models/
   │  │  ├─ AccentColorOption.cs
   │  │  ├─ AccentColorPalette.cs
   │  │  ├─ AppPlaybackState.cs
   │  │  ├─ AppPreferences.cs
   │  │  ├─ AppThemeMode.cs
   │  │  ├─ LicenseDocument.cs
   │  │  ├─ LibraryRoot.cs
   │  │  ├─ LibraryState.cs
   │  │  ├─ TrackEntry.cs
   │  │  ├─ TrackItem.cs
   │  │  └─ UserNotification.cs
   │  ├─ Resources/
   │  │  └─ ControlStyles.xaml
   │  ├─ Services/
   │  │  ├─ AppLog.cs
   │  │  ├─ AppPaths.cs
   │  │  ├─ CoverCacheService.cs
   │  │  ├─ LibraryService.cs
   │  │  ├─ LicenseRegistry.cs
   │  │  ├─ PlaybackService.cs
   │  │  ├─ PlaybackStateService.cs
   │  │  └─ PreferencesService.cs
   │  ├─ ViewModels/
   │  │  └─ PlayerViewModel.cs
   │  └─ Views/
   │     ├─ AboutPage.xaml
   │     ├─ AboutPage.xaml.cs
   │     ├─ AppearancePage.xaml
   │     ├─ AppearancePage.xaml.cs
   │     ├─ LibraryPage.xaml
   │     ├─ LibraryPage.xaml.cs
   │     ├─ LicensesPage.xaml
   │     ├─ LicensesPage.xaml.cs
   │     ├─ NowPlayingPage.xaml
   │     ├─ NowPlayingPage.xaml.cs
   │     ├─ SettingsPage.xaml
   │     └─ SettingsPage.xaml.cs
   └─ MPlayer.Engine/
      ├─ MPlayer.Engine.csproj
      ├─ IPlaybackBackend.cs
      ├─ PlaybackBackendState.cs
      ├─ PlaybackEngine.cs
      ├─ PlaybackSelectionResult.cs
      ├─ RepeatMode.cs
      └─ TrackData.cs
```

当前源码规模（不含生成目录）：

| 文件 | 行数 | 职责 |
|---|---:|---|
| `MPlayer.App.csproj` | 99 | 目标框架、版本、依赖、引擎项目引用、水印条件、许可资源与发布资源规则 |
| `MPlayer.Engine.csproj` | 24 | 纯 C# `net11.0` x64 播放引擎类库 |
| `IPlaybackBackend.cs` | 45 | 平台无关播放后端抽象 |
| `PlaybackBackendState.cs` | 11 | 后端播放状态枚举 |
| `PlaybackEngine.cs` | 671 | 队列、随机/循环、切歌、加载竞态、播放状态与后端协调 |
| `PlaybackSelectionResult.cs` | 13 | 曲目选择结果枚举 |
| `RepeatMode.cs` | 11 | 引擎循环模式枚举 |
| `TrackData.cs` | 13 | 引擎运行时曲目数据模型 |
| `app.manifest` | 21 | PerMonitorV2 DPI 与长路径感知 |
| `MainWindow.xaml` | 217 | 主窗口壳层、导航/页面宿主、拖放覆盖层、InfoBar 与导航按钮样式 |
| `MainWindow.xaml.cs` | 1168 | 选择器、拖放、响应式布局、主题/透明/强调色应用、页面导航和转场、独立控件事件协调、条件水印挂载 |
| `PlayerBar.xaml` | 218 | 底部播放栏、曲目信息、播放控制、进度和音量控件 |
| `PlayerBar.xaml.cs` | 198 | 播放栏状态同步、交互事件、滑块与音量滚轮逻辑 |
| `WatermarkOverlay.xaml` | 34 | 水印叠加层视觉样式与倾斜画布 |
| `WatermarkOverlay.xaml.cs` | 91 | 水印挂载、重复排布、窗口尺寸响应与裁剪 |
| `ControlStyles.xaml` | 85 | 应用级共享按钮、切换按钮与歌曲列表项样式 |
| `AboutPage.xaml` | 174 | 独立关于页布局、版本信息和外部入口 |
| `AboutPage.xaml.cs` | 74 | 版本显示、返回/许可导航事件与 GitHub 外链 |
| `AppearancePage.xaml` | 220 | 独立外观页的模式、透明效果与主题色布局 |
| `AppearancePage.xaml.cs` | 150 | 外观状态同步、选项管理、系统色块和交互事件 |
| `LibraryPage.xaml` | 373 | 独立音乐库页布局、搜索、概览、列表与空状态 |
| `LibraryPage.xaml.cs` | 162 | 音乐库状态同步、搜索/选择/移除/清空/打开请求事件 |
| `LicensesPage.xaml` | 129 | 独立许可页列表与文档查看布局 |
| `LicensesPage.xaml.cs` | 206 | 许可条目加载、文档选择/转场与视口裁剪 |
| `NowPlayingPage.xaml` | 138 | 独立正在播放页布局 |
| `NowPlayingPage.xaml.cs` | 62 | 当前曲目内容同步与紧凑高度布局 |
| `SettingsPage.xaml` | 117 | 独立设置主页布局与外观/关于入口 |
| `SettingsPage.xaml.cs` | 29 | 设置页导航请求事件 |
| `PlayerViewModel.cs` | 835 | 音乐库/封面/主题/偏好协调，委托 `PlaybackEngine`，双文件持久化 |
| `LibraryService.cs` | 410 | 文件扫描、音乐库去重、路径安全、`userdata/playlists/library.json` |
| `LicenseRegistry.cs` | 147 | 17 个许可文档注册、资源读取和文本缓存 |
| `PlaybackService.cs` | 185 | `IPlaybackBackend` 的 Windows `MediaPlayer`/SMTC 适配，UI 线程事件派发 |
| `PlaybackStateService.cs` | 66 | 缓存播放状态 `cache/playback-states.json` 读写 |
| `PreferencesService.cs` | 66 | 用户偏好 `userdata/config/autoexec.json` 读写 |
| `CoverCacheService.cs` | 118 | `cache/covers/<TrackID>` 封面缓存校验与原始缩略图写入 |
| `AppPaths.cs` | 78 | 数据目录探测、回退、`cache`/`userdata` 路径与目录创建 |
| `AppLog.cs` | 48 | 轻量文本日志，写入 `cache/mplayer.log` |
| `TrackItem.cs` | 121 | 列表项、`TrackData` 引用、首字母、时长文本、内存封面属性 |
| `LicenseDocument.cs` | 15 | 许可文档注册模型 |
| `AppPlaybackState.cs` | 11 | 缓存播放状态模型（当前曲目、位置） |
| `AppPreferences.cs` | 32 | 用户偏好设置模型与音量滚轮步长默认/范围常量 |
| `AppThemeMode.cs` | 11 | 外观模式枚举 |
| `UserNotification.cs` | 6 | 用户提示消息模型 |
| `AccentColorOption.cs` | 66 | 单个主题色选项、色块和选择通知 |
| `AccentColorPalette.cs` | 104 | 36 个 Windows 预设主题色与颜色解析/规范化 |
| `LibraryState.cs` | 11 | 音乐库根状态容器 |
| `LibraryRoot.cs` | 11 | 音乐库目录根模型 |
| `TrackEntry.cs` | 15 | 音乐库持久化曲目条目 |
| `App.xaml(.cs)` | 41 | WinUI 应用入口、日志初始化、共享资源合并与控件资源 |

生成目录 `bin/`、`obj/`、`.vs/`、`.dotnet-cli/` 和便携数据 `MPlayerData/` 已在 `.gitignore` 中忽略。

---

## 5. 总体架构

```text
App
├─ AppLog
│  └─ cache/mplayer.log
└─ MainWindow (XAML + code-behind)
   ├─ NavigationView / PageHost
   │  ├─ LibraryPage（Views/LibraryPage）
   │  ├─ NowPlayingPage（Views/NowPlayingPage）
   │  ├─ SettingsPage（Views/SettingsPage）
   │  ├─ AppearancePage（Views/AppearancePage）
   │  ├─ AboutPage（Views/AboutPage）
   │  │  └─ GitHub 外部链接入口
   │  └─ LicensesPage（Views/LicensesPage）
   │     └─ LicenseRegistry
   ├─ PlayerBar（Controls/PlayerBar）
   ├─ WatermarkOverlay (UserControl，预发布版本启用)
   │  └─ 45° 半透明 “testing” 水印
   ├─ FileOpenPicker / FolderPicker / Drag & Drop
   └─ PlayerViewModel
      ├─ ObservableCollection<TrackItem>
      ├─ 主题、透明度、强调色与界面投影
      ├─ PlaybackEngine（MPlayer.Engine，纯 C#）
      │  ├─ 队列、当前曲目、循环/随机、加载竞态与播放状态
      │  └─ IPlaybackBackend
      │     └─ PlaybackService（App 侧 Windows 适配器）
      │        └─ Windows MediaPlayer + SMTC
      ├─ LibraryService
      │  └─ userdata/playlists/library.json
      ├─ PlaybackStateService
      │  └─ cache/playback-states.json
      ├─ PreferencesService
      │  └─ userdata/config/autoexec.json
      ├─ CoverCacheService
      │  └─ cache/covers/<TrackID>
      └─ 封面任务
         ├─ cache/covers/<TrackID>
         └─ StorageFile.GetThumbnailAsync
```

### 5.1 分层原则

- `MainWindow.xaml`：声明式视觉结构。
- `MainWindow.xaml.cs`：只做 UI 编排和平台入口，不直接管理音频。
- `Resources/ControlStyles.xaml`：应用级共享控件样式；当前提供图标按钮、音量按钮、图标切换按钮、小图标按钮、色板按钮和歌曲列表项样式，由 `App.xaml` 合并。
- `Views/LibraryPage`：独立音乐库页 `UserControl`，负责搜索、概览、歌曲列表、空状态和清空确认，通过事件请求搜索、播放、移除、清空和打开文件/文件夹。
- `Views/SettingsPage`：独立设置页 `UserControl`，只负责外观/关于入口布局并发出导航请求事件。
- `Views/AppearancePage`：独立外观页 `UserControl`，自己管理三个模式项、36 个主题色选项、选中状态和系统色块；实际主题、Mica 与强调色资源仍由 `MainWindow` 应用。
- `Views/AboutPage`：独立关于页 `UserControl`，自己处理版本显示、GitHub 外链和导航请求事件，不直接操作 `MainWindow`。
- `Views/LicensesPage`：独立许可页 `UserControl`，自己管理 17 个许可条目、文档加载、视口裁剪和许可内容转场，只通过返回事件通知宿主。
- `Views/NowPlayingPage`：独立正在播放页 `UserControl`，负责当前曲目信息、封面回退和紧凑高度布局。
- `Controls/PlayerBar`：独立底部播放栏 `UserControl`，负责播放控制显示、进度/音量滑块和音量滚轮计算，通过事件请求播放、切歌、定位、音量和静音操作。
- `WatermarkOverlay`：独立水印组件，自包含样式、排布与尺寸响应；仅在 `EnableWatermark=true` 时参与编译，不读写播放器状态，也不拦截输入。
- `MPlayer.Engine`：独立纯 C# `net11.0` 类库，不引用 WinUI、WinRT 或 App 服务；负责队列、循环/随机、加载竞态、播放状态机、定位与 `IPlaybackBackend` 契约。
- `PlayerViewModel`：音乐库、封面、主题/透明/强调色与偏好协调层；把 `PlaybackEngine` 事件转换为 UI 状态，并负责双文件持久化。
- `PlaybackService`：`IPlaybackBackend` 的 Windows 适配器，封装 `MediaPlayer`/SMTC，并将平台事件派发回 UI 线程。
- `LibraryService`：只负责文件集合和曲目引用。
- `PlaybackStateService`：只负责 `cache/playback-states.json`。
- `PreferencesService`：只负责 `userdata/config/autoexec.json`。
- `CoverCacheService`：只负责 `cache/covers/` 中原始封面缓存的路径安全、读取检查与持久化。
- `AppPaths` / `AppLog`：基础设施、目录树创建与 `cache/mplayer.log`。

### 5.2 当前数据绑定方式

项目没有使用 CommunityToolkit.Mvvm，也没有给 `PlayerViewModel` 实现 `INotifyPropertyChanged`。

当前模式是：

- `MainWindow` 通过 `LibraryPage.SetItemsSource(ViewModel.FilteredTracks)` 将 `ObservableCollection<TrackItem>` 提供给独立音乐库页。
- `TrackItem` 实现 `INotifyPropertyChanged`，用于 `DurationText` 和 `CoverImage`。
- `AppearancePage` 内部的 `AccentColorItemsControl.ItemsSource` 绑定 36 个 `AccentColorOption`；该模型实现 `INotifyPropertyChanged`，用于更新选中环与对勾可见性。
- `PlayerViewModel` 订阅 `PlaybackEngine` 的状态、进度、打开、失败和保存检查点事件，再通过 `StateChanged`、`LibraryChanged`、`Notification` 通知窗口。
- `MainWindow.UpdateLibraryLayout()` 委托 `LibraryPage.UpdateState`，`UpdateUiState()` 委托 `LibraryPage.UpdateSelection`、`NowPlayingPage.UpdateState` 和 `PlayerBar.UpdateState`，`UpdateAppearancePage()` 委托 `AppearancePage.UpdateState`。

这种模式代码量较小、行为直观；所有页面、正在播放页、底部播放栏和水印均已拆为独立控件，`MainWindow` 只保留窗口壳层、导航、拖放、InfoBar 和事件协调。

---

## 6. 应用启动与关闭流程

### 6.1 构造阶段

`App.OnLaunched`：

1. 调用 `AppLog.EnsureLogFile()`，确保 `cache/mplayer.log` 存在。
2. 创建 `MainWindow`。
3. 调用 `Activate()`。

`MainWindow` 构造函数：

1. 先创建 `PlayerViewModel`。
2. 创建 `UISettings` 并调用 `InitializeComponent()`。
3. 所有页面和 `PlayerBar` 均作为独立控件构造；只将 `LibraryPage` 挂载到 `PageHost`，为它设置 `FilteredTracks` 数据源，并初始化 36 个主题色选项、版本信息与 17 个许可条目。
4. 订阅 ViewModel 事件、`LibraryPage` 的搜索/播放/移除/清空/打开请求、其他页面导航与外观事件、播放栏操作事件，以及系统透明效果/强调色变化事件。
5. 设置 `MicaBackdrop`，类型为 `MicaKind.Base`。
6. 开启自定义标题栏：
   - `ExtendsContentIntoTitleBar=true`
   - `SetTitleBar(AppTitleBar)`
7. 将窗口尺寸设为 `1180 × 780` 像素。
8. 将标题栏高度选项设为 `TitleBarHeightOption.Tall`。
9. 订阅主题变化、Loaded 和 Closed。
10. 应用上一次保存的外观模式、手工强调色和透明效果偏好。
11. 做第一轮 UI 与响应式布局更新。

`AppPaths` 在首次解析数据根目录时创建 `cache`、`cache/covers`、`userdata`、`userdata/config` 与 `userdata/playlists`。ViewModel 构造阶段会立即读取两个文件：

- `cache/playback-states.json`：上次曲目 ID、上次播放位置。
- `userdata/config/autoexec.json`：循环模式、随机开关、音量、静音、音量滚轮步长、外观模式、透明效果偏好、手动主题色。

两个文件缺失时会静默写入默认值；`LibraryService` 构造时若 `userdata/playlists/library.json` 缺失也会写入空库。此时尚未加载音乐库内容。

### 6.2 Loaded 阶段

`RootGrid_Loaded` 执行一次：

1. 应用透明效果和外观页状态。
2. 根据实际窗口尺寸计算响应式布局。
3. 调用 `PlayerViewModel.InitializeAsync()`。
4. `LibraryService.Restore()` 读取并清理 `userdata/playlists/library.json`。
5. 将曲目转换为 `TrackItem`，加入完整集合和过滤集合。
6. 选择上次曲目；找不到时选择第一首。
7. 为所有曲目启动仅缓存模式的封面后台任务（`allowShellFallback=false`），当前曲目优先；只加载 `cache/covers/<TrackID>`，缓存未命中时保留回退且不调用 Shell。
8. 调用 `SelectTrackAsync(current, autoplay=false, savedPosition, allowShellFallback=false)`：
   - 解析文件为 `StorageFile`。
   - 向 `MediaPlayer` 设置媒体源。
   - `MediaOpened` 后设置保存位置。
   - 保持暂停。
9. 更新列表、空状态、正在播放页和底部栏。
10. 尝试把初始焦点移出 `NavigationView` 默认折叠按钮。

### 6.3 启动恢复的设计约束

- 恢复曲目但不会自动播放，避免“应用一打开就发声”。
- 如果保存的位置已经到达或超过时长，会回退到结束后约 50ms 之前。
- 如果保存的曲目不存在，会选第一首并从头开始。
- 如果音乐库为空，则进入标准空状态。

### 6.4 关闭阶段

`MainWindow.Closed`：

1. 取消订阅 `UISettings` 事件并停止正在运行的页面/许可 Storyboard。
2. 调用 `ViewModel.SaveState()`，分别写入 `cache/playback-states.json` 与 `userdata/config/autoexec.json`。
3. 调用 `ViewModel.Dispose()`：
   - 取消封面任务。
   - 再保存一次两个状态文件。
   - 释放 `PlaybackEngine`，由其失效加载版本并释放 Windows 后端 `MediaPlayer`。

常规暂停、位置变化和关闭窗口会写入播放状态缓存；循环、随机、音量、静音、音量滚轮步长、外观、透明效果与主题色变化只写入用户偏好文件。新切到的曲目会在后续位置更新、暂停或关闭时落盘。

---

## 7. 界面结构与视觉规范

### 7.1 根布局

`RootGrid` 三行：

| 行 | 高度 | 内容 |
|---|---|---|
| 0 | 48 | 自定义标题栏 `AppTitleBar` |
| 1 | `*` | `NavigationView` 和页面 |
| 2 | `Auto` | 底部播放栏，默认 88 |

根 Grid 设置：

- `Background=Transparent`，让 `MicaBackdrop` 透过。
- `AllowDrop=True`。
- 拖入、拖离、释放事件。

当 `EnableWatermark=true` 时，`WatermarkOverlay` 是 `RootGrid` 最后一个子节点，覆盖第 0～2 行，位于标题栏、页面和播放栏之上，同时保持 `IsHitTestVisible=False`。

### 7.2 标题栏

包含：

- 系统强调色音乐图标底块。
- 文字 `MPlayer`。
- 右侧系统原生命令按钮。
- 标题栏拖拽区域由 `SetTitleBar(AppTitleBar)` 提供。

标题栏颜色不写死单一主题：

- 前景：浅色主题 `#1A1A1A`，深色主题白色。
- 非活动前景：浅色 `#606060`，深色 `#A0A0A0`。
- 悬停背景：浅色 `#E5E5E5`，深色 `#3A3A3A`。
- 按下背景：浅色 `#D6D6D6`，深色 `#484848`。
- 标题栏背景和按钮默认背景为透明。

### 7.3 NavigationView 侧栏

参数：

- `OpenPaneLength=224`
- `CompactPaneLength=48`
- `PaneDisplayMode=Left`
- `IsPaneOpen=True`
- `IsBackButtonVisible=Collapsed`
- `IsSettingsVisible=False`
- `AlwaysShowHeader=False`
- `PaneTitle` 为空

菜单项：

1. 音乐库，Tag=`library`，默认选中。
2. 正在播放，Tag=`nowPlaying`。
3. 分隔线。
4. 打开文件，Tag=`openFiles`，`SelectsOnInvoked=False`。
5. 打开文件夹，Tag=`openFolder`，`SelectsOnInvoked=False`。

PaneFooter：

- 仅保留 `SettingsButton`（图标 `E713`，文案“设置”）。
- 点击后以主选项卡纵向动画进入 `SettingsPage`。
- 原侧栏“外观”和“关于”按钮已移除，入口迁入设置页。

### 7.4 音乐库页面

由 `src/MPlayer.App/Views/LibraryPage.xaml(.cs)` 独立承载，三行：

#### 顶部标题行

- 左侧标题“音乐库”。
- 副标题“播放和管理此电脑上的本地音乐”。
- 右侧 `AutoSuggestBox`：
  - 宽度 240。
  - `PlaceholderText=搜索歌曲`。
  - `QueryIcon=Find`。
  - 当前使用 WinUI 默认样式。

重要历史：曾尝试自定义“胶囊 + 左侧图标 + 自定义强调线”搜索框，后续因为玩不明白逐级回退，最终恢复到当前标准 `AutoSuggestBox`。不要在无新需求时重新引入自定义模板。

#### 音乐库概览卡片

- `CardBackgroundFillColorDefaultBrush`
- `CardStrokeColorDefaultBrush`
- CornerRadius 8
- 46×46 音乐图标块
- 标题“我的音乐”
- `OverviewSubtitleText` 根据状态显示：
  - 空：`打开本地音乐文件或文件夹`
  - 正常：`N 首歌曲 · 本地媒体库`
  - 搜索：`N 首歌曲 · 找到 M 首`
- 右侧 `PlayAllButton`：
  - `AccentButtonStyle`
  - 原生 `SymbolIcon Symbol="Play"`
  - 文案“播放全部”

#### 歌曲区

标题行：

- `SubtitleTextBlockStyle` 的“歌曲”。
- `QueueCountText` 圆角计数徽章。
- 清空按钮，使用垃圾桶字形。

表头列宽：

```text
34 | 40 | * | 64 | 46 | 30
```

对应：

1. 播放符号
2. 封面
3. 标题与相对路径
4. 格式
5. 时长
6. 移除

列表行：

- 最小高度 52。
- 左侧 `Symbol.Play`，通过 `Viewbox` 缩到 12。
- 36×36 封面框：
  - 底层音乐图标。
  - 上层 `Image Source="{x:Bind CoverImage, Mode=OneWay}"`。
- 标题：`BodyStrongTextBlockStyle`，单行省略。
- 相对路径：`CaptionTextBlockStyle`，单行省略。
- 格式徽章：边框圆角 3，文本如 `FLAC`。
- 时长：当前曲目播放后显示，否则通常为 `--:--`。
- 移除按钮：`SmallIconButtonStyle`，Tag 绑定曲目 ID。

空状态：

- 音乐图标 56×56。
- “音乐库中还没有歌曲”。
- “打开文件、文件夹，或把音乐直接拖到窗口中”。
- 两个按钮：打开文件、打开文件夹。

搜索无结果：

- 搜索图标。
- “没有找到匹配的歌曲”。

### 7.5 正在播放页面

由 `src/MPlayer.App/Views/NowPlayingPage.xaml(.cs)` 独立承载，`ScrollViewer` + 居中 `StackPanel`；主窗口仅通过 `UpdateState` 传入曲目、标题、元数据、状态和封面，通过 `SetCompactHeight` 切换紧凑高度。

内容：

- 封面区域 `NowPlayingArtwork`
  - 宽高：普通 220，紧凑高度 140。
  - CornerRadius 12。
  - 无曲目：音乐图标。
  - 有曲目无封面：标题首字母。
  - 有封面：`NowPlayingCoverImage`。
- 标题，最多 2 行，居中。
- 元数据 `格式 · 相对路径`，最多 2 行。
- 播放状态胶囊：`准备播放 / 正在打开 / 已暂停 / 正在播放`。
- 信息卡片：
  - 文件名
  - 格式
  - 所在目录（单行省略，Tooltip 显示完整路径）

### 7.6 底部播放栏

由 `src/MPlayer.App/Controls/PlayerBar.xaml(.cs)` 独立承载；显示状态通过 `UpdateState(PlayerViewModel)` 集中同步，用户操作通过 `PlayPauseRequested`、`PreviousRequested`、`NextRequested`、`ShuffleRequested`、`RepeatRequested`、`SeekRequested`、`VolumeRequested` 和 `MuteRequested` 事件交给主窗口调用 ViewModel。

外层 `Border`：

- `LayerFillColorDefaultBrush`
- 顶部 `DividerStrokeColorDefaultBrush`

`PlayerBarGrid` 三列：

```text
1* (MinWidth 170) | 1.45* (MinWidth 330) | 1* (MinWidth 140)
```

左侧：

- 48×48 封面，CornerRadius 6。
- 底层首字母。
- 上层封面图片。
- 当前标题。
- `格式 · 相对路径`。

中间：

- 随机、上一首、播放/暂停、下一首、循环。
- 进度行：
  - 当前时间宽度 34。
  - `SeekSlider` 范围 0～1000。
  - 总时长宽度 34。

右侧：

- 静音按钮。
- `VolumeSlider` 0～1，步进 0.01，宽 82。
- 百分比文字，宽 32。
- `MuteButton` 与 `VolumeSlider` 在 `PlayerBar` 内监听 `PointerWheelChanged`；鼠标滚轮每 120 单位增量使用 `ViewModel.VolumeWheelStepPercent / 100`（默认 0.02，0 为禁用）计算目标音量，限制在 0～1 后通过 `VolumeRequested` 交给主窗口。外部 StackPanel 空白与音量百分比文字不响应。
- `MuteButton` 使用独立 `VolumeIconButtonStyle`：模板仅包含 `ContentPresenter` 与 `SymbolIcon`，没有 `VisualStateManager`、背景过渡、按下动画或缩放；单击只切换 `Volume`/`Mute` 字形。

### 7.7 控制图标规范

当前控制按钮使用 WinUI 原生图标控件，不允许改回手写路径图标。除播放/暂停圆按钮外使用 `SymbolIcon`；播放/暂停圆按钮使用 `FontIcon`，从 `SymbolThemeFontFamily` 取用实心白色字形，以匹配强调色圆形按钮：

| 控件 | 图标 |
|---|---|
| 正在播放导航 | `SymbolIcon`：`Play` |
| 播放全部 | `SymbolIcon`：`Play` |
| 列表播放列 | `SymbolIcon`：`Play` |
| 随机 | `SymbolIcon`：`Shuffle` |
| 上一首 | `SymbolIcon`：`Previous` |
| 播放/暂停 | `FontIcon`：`U+F5B0`（播放）/ `U+F8AE`（暂停） |
| 下一首 | `SymbolIcon`：`Next` |
| 列表循环 | `SymbolIcon`：`RepeatAll` |
| 单曲循环 | `SymbolIcon`：`RepeatOne` |
| 音量 | `SymbolIcon`：`Volume` |
| 静音 | `SymbolIcon`：`Mute` |

尺寸来自父按钮 `FontSize`：

- 普通图标按钮：18。
- 图标 ToggleButton：16。
- 列表播放图标：Viewbox 12。
- 播放圆按钮：36×36、圆角 18、Padding 0、内容居中；内部 `FontIcon` 使用 FontSize 16，并以 0.94 横向缩放略微收窄。

这套选择源于一次图标迭代：手写 `Path`/Canvas 图标被判定过于简陋且存在裁切，最终改为 Windows 11 官方符号。播放/暂停圆按钮在 `v0.1.0-alpha.2` 中进一步改用同字体内的实心字形，其余控制图标保持不变。

### 7.8 拖放覆盖层

`DropOverlay` 位于内容区和播放栏上方：

- `SolidBackgroundFillColorBaseBrush`，不透明度 0.96。
- 2px 系统强调色描边。
- 图标 + “释放以添加到音乐库” + “支持文件与文件夹”。
- `IsHitTestVisible=False`，不干扰 Drop 事件。

### 7.9 InfoBar

`StatusInfoBar`：

- 位于右下角、播放栏上方。
- `Margin=0,0,20,94`。
- 最大宽度 560。
- 可手动关闭。
- Informational 背景覆盖为不透明的 `SolidBackgroundFillColorBase`（浅色 `#F3F3F3`、深色 `#202020`），不使用 WinUI 默认的半透明 `InfoBarInformationalSeverityBackgroundBrush`，避免弹窗透出页面内容和 Mica。
- Informational 消息 2.8 秒后自动关闭。
- Error 不自动关闭。
- 使用递增版本号避免旧定时器关闭新消息。

### 7.10 响应式规则

由 `RootGrid.SizeChanged` 触发。

宽度小于 860：

- `PaneDisplayMode=LeftCompact`
- `IsPaneOpen=false`

宽度大于等于 860：

- `PaneDisplayMode=Left`
- `IsPaneOpen=true`

高度小于 650：

- `PlayerBar.SetCompactHeight(true)` 将播放栏高设为 76，否则 88。
- 音乐库页 Padding：`20,12,20,14`，否则 `28,18,28,18`。
- `NowPlayingPage.SetCompactHeight(true)` 将正在播放封面设为 140、StackPanel Spacing 设为 8、内容上下边距设为 2；普通高度分别为 220、14、12。

### 7.11 设置、外观、关于与许可页

侧栏 PaneFooter 仅包含 `SettingsButton`。`SettingsPage` 是主层级页面，提供两个入口：

- 实现于 `src/MPlayer.App/Views/SettingsPage.xaml(.cs)`，是独立 `UserControl`，只发出外观/关于导航请求。
- `SettingsAppearanceButton`：进入独立的 `AppearancePage`。
- `SettingsAboutButton`：进入 `AboutPage`。

`AppearancePage`：

- 实现于 `src/MPlayer.App/Views/AppearancePage.xaml(.cs)`，是独立 `UserControl`。
- 顶部返回按钮返回设置页。
- “选择模式”卡片：`ComboBox` 顺序为“跟随系统”、“深色”、“浅色”，直接替代原侧栏外观循环按钮。
- “透明效果”卡片：开关式 `ToggleSwitch`，副标题为“取决于 Windows 是否启用了「透明效果」”。系统未启用透明效果时开关为关且禁用，并由窗口使用纯色背景；系统启用时控制是否使用 MicaBackdrop。
- “主题色”卡片：提供“跟随系统”与 36 个 Windows 11 预设颜色。选择预设后直接更新当前主题的 `AccentFillColor*`、`AccentTextFillColor*` 与相关强调色画刷，覆盖系统强调色；选择“跟随系统”后恢复 `UISettings` 提供的系统强调色。
- 当前选中的主题色显示选择环与对勾，卡片底部显示“当前：跟随系统”或对应颜色名称。
- 外观页自己维护模式选择、透明开关状态、36 个主题色选项和系统色块，并通过事件把模式/透明/主题色选择交给 `MainWindow`；`MainWindow` 继续负责实际 `RequestedTheme`、Mica、强调色资源、标题栏和持久化协调。

`AboutPage`：

- 实现于 `src/MPlayer.App/Views/AboutPage.xaml(.cs)`，是独立 `UserControl`。
- 作为设置子页，顶部提供返回设置按钮。
- 72×72 应用图标。
- MPlayer、产品说明、`0.1.0-alpha.9` 信息版本和早期开发阶段标识。
- 卡片显示 `Copyright 2026 MRG0721` 与“源代码的原创部分采用 Apache License 2.0 许可”。
- `OpenSourceLicensesButton` 打开应用内许可页。
- `ViewOnGithubButton` 位于许可入口下方，显示“在 Github 上查看”，点击后使用默认浏览器打开项目仓库，不在界面展示 URL。
- Microsoft 商标和不隶属/不背书说明。

`LicensesPage`：

- 实现于 `src/MPlayer.App/Views/LicensesPage.xaml(.cs)`，是独立 `UserControl`。
- 顶部返回按钮和标题“开放源代码许可”。
- 左侧 `LicenseList`：17 个许可/声明文档。
- 右侧 `LicenseText`：只读、可选择、自动换行、等宽字体的文本查看区。
- 大体积 Notice（>300KB）按选择加载并缓存于内存。
- 16 项许可文本来自程序集嵌入资源，另 1 项为 `LicenseRegistry` 内联参考文本；不读取外部文件，也不发起网络请求。
- 列表数据源、文档切换、`LicensesBody`/`LicenseDocumentViewport` 裁剪和 `LicenseDocumentContent` 20 DIP 转场均由页面自身维护；主窗口只负责页面级导航和 `PageHost` 生命周期。

### 7.12 水印叠加层

`WatermarkOverlay` 是独立的 `UserControl`，仅在 `EnableWatermark=true` 时参与编译；启用时由 `MainWindow` 在 `WATERMARK_ENABLED` 条件下调用 `AttachTo(RootGrid)`，作为 `RootGrid` 最后一个子节点覆盖第 0～2 行：

- 文本固定为 `testing`，`FontSize=28`、`FontWeight=SemiBold`、`CharacterSpacing=20`、`Opacity=0.18`。
- 前景使用 `ThemeResource TextFillColorTertiaryBrush`，随浅色/深色主题变化。
- 内部画布使用 `RotateTransform Angle=-45`，视觉上形成向上倾斜 45° 的成行水印。
- 排布间距为水平 180、垂直 96；奇数行水平错开 90，形成交错重复。
- 画布边长取窗口对角线加 120 的冗余量，并按窗口尺寸裁剪；画布尺寸变化不足 24 时不重建。
- `IsHitTestVisible=False`，输入事件透传到下方界面；`AutomationProperties.AccessibilityView=Raw`，避免重复水印进入常规无障碍树。
- 样式、常量和生成逻辑只存在于 `src/MPlayer.App/Controls/WatermarkOverlay.xaml(.cs)`；`MainWindow` 只保留受 `#if WATERMARK_ENABLED` 保护的挂载调用。
- 正式稳定版禁止使用 `EnableWatermark` 覆盖来保留水印；该参数只用于本地诊断。

### 7.13 页面与许可内容转场

页面切换使用与 Windows 设置一致的滑动进入逻辑，方向描述的是新内容的实际运动方向：

- 主选项卡（音乐库、正在播放、设置）：向上滑入，`Y +140 → 0`，时长 350ms。
- 设置进入外观/关于、关于进入开放源代码许可：向左滑入，`X +160 → 0`，时长 400ms。
- 外观/关于返回设置、开放源代码许可返回关于：向右滑入，`X -160 → 0`，时长 400ms。
- 许可列表切换任意项目：左侧常驻列表与右侧卡片容器不动，仅 `LicenseDocumentContent` 向上滑入，`Y +20 → 0`，时长 350ms。

页面转场在点击后立即启动，不添加人为延迟，也不对进入页面做透明度淡入；新页面以完整不透明度直接进入。所有滑动统一使用 `ExponentialEase/EaseOut`、`Exponent=10`，该参数由本机 Windows 11 设置转场的逐帧位移拟合得到：设置会在页面准备完成后显示约 350ms 的纵向或约 400ms 的横向强减速滑动，新页本身保持全不透明；其约 150–330ms 的准备等待取决于子页构建耗时，不属于固定动画时长。`PageHost`、`LicensesBody` 和 `LicenseDocumentViewport` 按实际尺寸裁切，避免过渡内容溢出内容区或卡片。每个 Storyboard 在完成或页面切出时都会显式调用 `Stop()`，随后重置基础属性，避免 `FillBehavior.HoldEnd` 在后续进入时持续占用 `Opacity`/`TranslateTransform`；系统关闭动画效果（`UISettings.AnimationsEnabled=false`）时跳过转场并直接显示目标页面。

以上方向、位移、时长、缓动、全不透明进入、无固定延迟、前台单页挂载、Storyboard 停止和裁切要求作为强制规范。

`PageHost.Children` 在任意时刻只挂载当前前台页面。切出页面会先停止关联动画、复位透明度和位移、设为 `Collapsed`，再从 `PageHost` 中移除，使其退出布局、渲染、命中测试和无障碍树；再次进入时先写入起始偏移，再重新挂载并启动转场，避免首帧闪出终态。页面对象仍由 `MainWindow.xaml` 中的 `x:Name` 字段持有，移除可视化树释放的是页面布局与合成资源，而不是销毁托管页面对象本身。许可内容转场由 `LicensesPage` 自己停止、复位并在页面重新显示时重建；所有页面和播放栏均为独立控件。

---

## 8. 交互行为

### 8.1 打开文件

入口：

- 侧栏“打开文件”
- 空状态“打开文件”

实现：

1. 创建 `Windows.Storage.Pickers.FileOpenPicker`。
2. 起始位置为音乐库，视图为列表。
3. 使用 `InitializeWithWindow.Initialize` 绑定窗口句柄。
4. 为全部支持扩展名添加过滤器。
5. 调用 `PickMultipleFilesAsync()`。
6. 把文件路径交给 `ViewModel.AddFilesAsync`。
7. 新文件加入后立即启动封面读取。
8. 如果原本没有当前曲目，第一首新歌会成为当前曲目并加载为暂停状态。

### 8.2 打开文件夹

入口：

- 侧栏“打开文件夹”
- 空状态“打开文件夹”

实现：

1. 创建 `FolderPicker`，添加 `*` 过滤器。
2. 绑定窗口句柄。
3. 在后台线程调用 `LibraryService.ScanFolder`。
4. 递归枚举受支持音频。
5. 将所选目录保存为 LibraryRoot。
6. 添加新曲目并排队读取封面。

### 8.3 拖放

DragOver：

- 仅接受 `StandardDataFormats.StorageItems`。
- 操作类型 `Copy`。
- 显示拖放覆盖层。
- 拖放提示标题“添加到音乐库”。

DragLeave：

- 隐藏覆盖层。

Drop：

- 区分 `StorageFile` 和 `StorageFolder`。
- 文件夹在后台递归扫描。
- 合并文件列表。
- 调用与文件选择相同的添加流程。

### 8.4 搜索

`SearchBox_TextChanged` 直接调用：

```csharp
ViewModel.ApplySearch(sender.Text);
```

搜索前先 `Trim()`，不区分大小写，匹配：

- `Title`
- `FileName`
- `RelativePath`
- `Extension`

搜索结果通过重建 `FilteredTracks` 显示，完整 `Tracks` 不变。

### 8.5 列表操作

单击曲目行：

- 调用 `SelectTrackAsync(track, autoplay: true, TimeSpan.Zero)`。

移除按钮：

- `Button.Tag` 携带曲目 ID。
- 调用 `RemoveTrackAsync`。
- 如果移除的是当前曲目，会停止当前播放，并选择删除位置附近的替代曲目，但不自动播放。

清空按钮：

- 先显示 `ContentDialog`。
- 确认后调用 `ClearLibrary()`。
- 只清理应用数据，不删除源文件。

### 8.6 播放栏

播放/暂停：

- 切换 `MediaPlayer`。
- 暂停状态且已到结尾附近时，先回到 0。

上一首：

- 当前播放位置超过 3 秒：回到当前曲目开头。
- 否则按队列规则切到上一首。

下一首：

- 按当前循环/随机状态计算下一首。

随机 Toggle：

- 改变 `Shuffle`。
- 清空本次会话随机历史。

循环 Toggle：

- 每次点击在 `All → One → Off → All` 间循环。
- 内部枚举仍为 `All / One / Off`。

静音：

- 切换 `MediaPlayer.IsMuted`。

音量：

- 滑块变化调用 `SetVolume`。
- 调整音量会自动解除静音。

静音按钮外观：

- `MuteButton` 使用独立 `VolumeIconButtonStyle`，自定义 `ControlTemplate` 只包含 `ContentPresenter`。
- 模板没有 `VisualStateManager`、`BackgroundTransition`、`PointerDownThemeAnimation` 或任何缩放/位移动画；悬停、按下和禁用都不会改变背景、边框、前景、尺寸或布局。
- 单击只通过现有逻辑切换 `VolumeSymbolIcon` 的字形（`Volume` / `Mute`）；滚轮事件继续由 `MuteButton.PointerWheelChanged` 处理。

鼠标滚轮：

- 光标位于静音按钮（音量图标）或 `VolumeSlider` 控件范围内时，`VolumeControl_PointerWheelChanged` 读取 `MouseWheelDelta`。
- 外部 StackPanel 空白与音量百分比文字不绑定滚轮事件。
- 向上滚动（正向增量）增加音量，向下滚动（负向增量）降低音量。
- 每 120 单位增量按 `VolumeWheelStepPercent` 百分比调整（默认 2%，0 为禁用）；多档增量按比例计算，最终限制在 0～1。
- 通过 `SetVolume` 应用，因此会同步滑块、百分比显示、解除静音并写入 `userdata/config/autoexec.json`。
- 步长从 `userdata/config/autoexec.json` 的 `volumeWheelStepPercent` 读取；未来设置页可调用 `SetVolumeWheelStepPercent(double)` 立即保存并刷新。
- 无曲目时音量控件禁用，滚轮不产生调整。

进度：

- 滑块 0～1000 映射到 0～1。
- `MainWindow._updatingUi` 防止程序更新滑块时反向触发 Seek。

### 8.7 关于页外部链接

入口为关于页的 `ViewOnGithubButton`：

1. 点击后调用 `Launcher.LaunchUriAsync`。
2. 目标地址固定为 `https://github.com/MRG0721/MPlayer`，仅保存在 `GithubRepositoryUri` 中，不渲染为界面文本。
3. 系统使用默认浏览器打开该地址。
4. 启动失败或抛出异常时记录日志，并通过 `StatusInfoBar` 显示“无法打开浏览器”。

### 8.8 设置与外观

设置入口：

- 侧栏 `SettingsButton` 进入 `SettingsPage`。
- `SettingsAppearanceButton` 进入独立的 `AppearancePage`。
- `SettingsAboutButton` 进入 `AboutPage`；关于页顶部 `AboutBackButton` 返回设置。

外观页交互：

1. “选择模式” `ComboBox` 的索引映射为 `0=System`、`1=Dark`、`2=Light`；触发 `ThemeModeComboBox_SelectionChanged` 后调用 `ViewModel.SetThemeMode` 与 `ApplyTheme`。
2. “透明效果” `ToggleSwitch` 先读取 `UISettings.AdvancedEffectsEnabled`；系统禁用透明效果时控件强制为关且禁用。系统启用时用户可切换 `ViewModel.TransparencyEnabled`，并立即调用 `ApplyTransparency`。
3. “主题色”区域的 `SystemAccentButton` 将 `AccentColorHex` 置空并恢复系统强调色；36 个颜色按钮将对应 `#RRGGBB` 写入 `AccentColorHex`。
4. 每次选择后调用 `ApplyAccentColor` 更新活跃主题强调色画刷，并调用 `UpdateAppearancePage` 刷新选中环、对勾和“当前：…”文本。
5. `PreferencesService` 将 `RepeatMode`、`Shuffle`、`Volume`、`IsMuted`、`VolumeWheelStepPercent`、`ThemeMode`、`TransparencyEnabled`、`AccentColorHex` 写入 `userdata/config/autoexec.json`。

---

## 9. 播放引擎与队列规则

### 9.1 PlaybackService

`MPlayer.Engine.PlaybackEngine` 负责平台无关的队列和播放状态机；`MPlayer.App.Services.PlaybackService` 实现 `IPlaybackBackend`，是 Windows 适配层。它内部只持有一个 `MediaPlayer`：

```csharp
_player = new MediaPlayer
{
    AutoPlay = false
};
```

订阅事件：

- `MediaOpened`
- `MediaEnded`
- `MediaFailed`
- `PlaybackSession.PlaybackStateChanged`
- `PlaybackSession.PositionChanged`
- `PlaybackSession.NaturalDurationChanged`
- `CommandManager.NextReceived`
- `CommandManager.PreviousReceived`

`PlaybackService` 将平台状态映射为 `PlaybackBackendState`，并把媒体事件派发回 UI 线程；系统下一首/上一首事件会设置 `Handled=true` 后转发给 `PlaybackEngine`。

### 9.2 加载新曲目

`PlaybackEngine.SelectTrackAsync` 使用版本号防止异步竞态：

- `_loadVersion`：每次发起新加载递增。
- `_sourceVersion`：真正设置媒体源时的版本。
- `_pendingTrackId`：等待打开的曲目 ID。

流程：

1. 暂停当前音频。
2. 设置新当前曲目。
3. 记录 `_pendingAutoplay` 与 `_pendingSeek`。
4. 状态标记 `_isBusy=true`。
5. 调用 `IPlaybackBackend.SetSourceAsync(filePath)`；Windows 适配器异步解析 `StorageFile` 并设置 `MediaPlayer.Source`。
6. 版本仍有效时记录 `_sourceVersion`。
7. `MediaOpened` 后：
   - 校验版本和曲目 ID。
   - 记录 `_sourceTrackId`。
   - 读取自然时长。
   - 更新系统媒体元数据。
   - 触发当前封面读取。
   - 应用待跳转位置。
   - 根据 `_pendingAutoplay` 决定是否播放。

如果中间又选择了另一首，旧异步结果会被版本检查丢弃。

### 9.3 播放状态

后端 `PlaybackState == PlaybackBackendState.Playing` 时，`PlaybackEngine.IsPlaying` 才为真。

状态变化时：

- 更新引擎 `_isPlaying`。
- 通过后端更新系统媒体状态。
- 引擎发出 `PlayingChanged(false)` 时由 ViewModel 保存状态。
- 触发 UI 更新。

### 9.4 总时长

- `MediaOpened` 时读取 `NaturalDuration`。
- `NaturalDurationChanged` 也会更新。
- `TrackItem.SetDuration` 更新列表显示。
- 当前版本只对已经打开过的曲目设置时长；尚未播放/打开的曲目通常显示 `--:--`。

### 9.5 结束行为

`PlaybackEngine` 收到后端 `MediaEnded` 后：

- 单曲循环：
  - 位置归零。
  - 重新 `Play()`。
- 其他模式：
  - 调用 `GetAdjacentTrackId(+1, fromEnded: true)`。
  - 有下一首则加载并自动播放。
  - 没有下一首则停在 0 并保存状态。

`_handlingMediaEnded` 防止重复进入结束处理。

### 9.6 顺序和循环

当前索引来自引擎完整队列 `_tracks`：

```text
target = currentIndex + direction
```

- 越界且 Off：返回 `null`。
- 越界且 All/One：环形回绕。
- 单曲循环的重复播放由 `MediaEnded` 先行处理，手动下一首仍正常移动。

### 9.7 随机算法

随机播放只在“下一首”方向生效。

候选集合：

```text
所有不是当前曲目，且不在引擎 `_shuffleHistory` 中的曲目
```

候选用完时：

- Off：返回 `null`，队列结束。
- All/One：清空历史后，从“除当前曲目外”的集合重新选择。

上一首不走随机算法，仍按队列索引前进。

### 9.8 位置保存频率

- 引擎位置更新：ViewModel 最多每 5 秒写一次 `cache/playback-states.json`。
- 拖动进度：最多每 350ms 写一次 `cache/playback-states.json`。
- 暂停、同一曲目重选/跳转、关闭窗口：立即保存播放状态。
- 模式、随机、音量、静音、音量滚轮步长、外观、透明效果与主题色变化：立即写入 `userdata/config/autoexec.json`。
- 新曲目打开后：由播放位置节流、暂停或关闭窗口触发播放状态保存。

异常退出时可能丢失最近约 5 秒的播放位置。

### 9.9 系统媒体控制

`PlaybackService.UpdateMetadata` 由 `PlaybackEngine` 在媒体打开后调用：

```csharp
controls.IsEnabled = true;
controls.DisplayUpdater.Type = MediaPlaybackType.Music;
controls.DisplayUpdater.MusicProperties.Title = track.Title;
controls.DisplayUpdater.MusicProperties.Artist = "本地音乐";
controls.DisplayUpdater.MusicProperties.AlbumTitle = track.Extension;
controls.DisplayUpdater.Update();
```

`UpdateTransportStatus`：

- 播放：`MediaPlaybackStatus.Playing`
- 暂停：`MediaPlaybackStatus.Paused`

所有 SMTC 调用都包在 try/catch 中，系统不支持时不影响应用内播放。

---

## 10. 音乐库服务

### 10.1 支持扩展名

`LibraryService.SupportedExtensions` 是唯一扩展名白名单，文件选择器和扫描器都依赖它：

```csharp
[
    ".mp3",
    ".flac",
    ".wav",
    ".m4a",
    ".aac",
    ".ogg",
    ".opus"
]
```

比较不区分大小写。

### 10.2 Root 与 Track 关系

`LibraryRoot` 表示一个被添加的目录：

- `Id`：随机 4 字节十六进制，共 8 个字符。
- `Path`：规范化后的绝对目录路径。

`TrackEntry` 表示根目录下的一首曲目：

- `Id`：曲目稳定 ID。
- `RootId`：所属根目录。
- `RelativePath`：相对于根目录的路径。
- `Title`：当前来自不带扩展名的文件名。

### 10.3 添加文件

逐个文件处理：

1. `Path.GetFullPath`。
2. 确认文件存在且扩展名受支持。
3. Root 使用该文件的父目录。
4. 计算相对路径。
5. 去重。
6. 创建 TrackEntry。

### 10.4 添加文件夹

1. Root 使用用户选中的文件夹。
2. `ScanFolder` 递归扫描。
3. 排序后逐个加入。
4. 返回按相对路径排序的新增曲目。

### 10.5 扫描选项

```csharp
new EnumerationOptions
{
    RecurseSubdirectories = true,
    IgnoreInaccessible = true,
    ReturnSpecialDirectories = false,
    AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
}
```

含义：

- 递归。
- 忽略无权限目录。
- 跳过重解析点，避免符号链接/目录联接循环。
- 跳过 System 属性文件。
- 不跳过 Hidden 文件。

### 10.6 去重

去重键：

```text
rootId + relativePath（不区分大小写）
```

这意味着：

- 同一目录内重复添加同一首不会重复。
- 同一个目录先按文件、再按目录添加会复用 Root，通常不会重复。
- 特殊情况：如果一首深层文件先以“文件父目录”为 Root 添加，之后又以“更上层父文件夹”为 Root 添加，由于 RootId 和 RelativePath 均不同，可能形成两个条目。

### 10.7 曲目 ID

```text
SHA256(lowercase(rootId + "|" + relativePath with '/' separators))
取前 8 个字节
转十六进制小写
```

特点：

- 同一 Root 内路径不变时稳定。
- 清空库后重新添加会生成新 RootId，因此曲目 ID 也会变化。

### 10.8 路径安全检查

同时执行两种检查：

- 添加时：完整路径必须以 Root 前缀开头，相对路径不能以 `..` 开头，且不能再次是绝对路径。
- 恢复时：`Path.GetFullPath(Path.Combine(root.Path, relativePath))` 仍必须位于 Root 下。

用于防止手工修改 `userdata/playlists/library.json` 后越界访问其他文件。

### 10.9 恢复清理

`Restore()`：

- Root 目录不存在：删除 Root。
- Track 文件不存在：删除 Track。
- Track 对应的 Root 无效：删除 Track。
- 没有任何 Track 的 Root：删除 Root。
- 有变化时重写 `userdata/playlists/library.json`。

### 10.10 移除与清空

- 移除单曲：从 `Tracks` 删除；Root 下没有其他曲目时一起删除 Root。
- 清空：直接替换为空 `LibraryState`。
- 两者都不操作真实音乐文件，当前也不删除 `cache/covers/` 中对应的封面缓存文件。

---

## 11. 封面缓存

### 11.1 设计原则

按最终产品决策：

- 创建应用级封面缓存目录 `cache/covers/`。
- 缓存文件以曲目 TrackID 命名，例如 `cache/covers/0123456789abcdef`。
- 缓存保存系统缩略图的原始字节，不做二次转码或重编码，因此文件扩展名不是固定的 `.jpg`/`.png`；实际样本为 BMP 数据。
- 缓存的图片在当前进程内解码为 `BitmapImage` 并挂到 `TrackItem.CoverImage`；磁盘缓存文件跨重启持久化。
- 启动阶段只读取已有缓存，不调用 Windows Shell 缩略图提供程序；Shell 回退仅用于新导入或用户主动选择/切歌的曲目。
- 当前版本仅实现缓存创建与命中，不在移除歌曲/清空音乐库时清理缓存，也不做启动孤儿扫描或源文件修改时间失效；这些作为后续工作。

Windows 系统本身可能内部维护缩略图提供程序缓存；MPlayer 只读写自己的 `cache/covers/`。

### 11.2 触发时机

封面任务仍沿用原 3 路并发和调度结构，但启动阶段与按需阶段的 Shell 回退策略不同：

- 启动恢复音乐库：所有曲目按当前曲目优先排队，但 `allowShellFallback=false`，只读 `cache/covers/`。
- 打开文件或文件夹后：所有新增曲目允许 Shell 回退并写入缓存。
- 单击切歌、下一首、上一首或播放全部：目标曲目允许 Shell 回退。
- `MediaOpened`：仅再次确认缓存封面（`allowShellFallback=false`），因为选择曲目时已经发起允许 Shell 回退的任务，避免重复调用。

### 11.3 并发控制

```csharp
private const uint CoverDecodeWidth = 384;
private readonly HashSet<string> _coverLoads;
private readonly SemaphoreSlim _coverGate = new(3, 3);
private readonly CancellationTokenSource _coverCancellation = new();
```

- 最多 3 个封面读取同时进行。
- `_coverLoads` 防止同一曲目重复排队。
- 已有封面的 Track 不再读取。
- 应用关闭时取消等待中的任务。
- 加载完成前再次确认 Track 仍在音乐库。
- 并发上限仍为 3；缓存命中和未命中都经过同一信号量。

### 11.4 实际读取流程

```text
EnsureCoverAsync(track, allowShellFallback)
  ↓
等待 _coverGate
  ↓
检查缓存 cache/covers/{track.Id}
  ├─ 存在且非空：
  │    StorageFile.GetFileFromPathAsync(cachePath)
  │    OpenReadAsync()
  │    BitmapImage { DecodePixelWidth = 384 }
  │    SetSourceAsync(stream)
  │    track.SetCover(cachedBitmap)
  │    结束
  │
  └─ 不存在、为空或解码失败：
       allowShellFallback == false?
         ├─ 是：结束，保留回退图标，不调用 Shell
         └─ 否：
              StorageFile.GetFileFromPathAsync(track.FilePath)
              ↓
              file.GetThumbnailAsync(
                  ThumbnailMode.MusicView,
                  384,
                  ThumbnailOptions.ResizeThumbnail)
              ↓
              检查 thumbnail
                ├─ null：放弃
                ├─ Type != ThumbnailType.Image：放弃，保留回退图标
                └─ Size == 0：放弃
              ↓
              thumbnail.Seek(0)
              BitmapImage { DecodePixelWidth = 384 }
              ↓
              SetSourceAsync(thumbnail)
              ↓
              thumbnail.Seek(0)
              CoverCacheService.SaveThumbnailAsync(...)
                └─ 写入 covers/{track.Id}.tmp → 原子替换 covers/{track.Id}
              ↓
              track.SetCover(bitmap)
```

`ThumbnailType.Image` 检查很关键：没有封面的音频可能返回系统通用图标，当前实现会把它当作 `Icon` 丢弃，继续显示自定义回退。启动阶段缓存未命中会直接结束，避免在窗口出现后调用 Shell 缩略图提供程序导致桌面图标闪烁；导入或用户主动选择时保留原系统缩略图读取流程与并发控制。缓存命中时直接读取本地文件；若缓存文件存在但无法解码，启动阶段按未命中结束，按需阶段则回退到系统缩略图流程并在成功后覆盖写入有效缓存。

### 11.5 UI 更新

列表：

- `TrackItem.CoverImage` 变化触发 `INotifyPropertyChanged`。
- `x:Bind CoverImage, Mode=OneWay` 自动更新对应行。

底部栏和正在播放页：

- 只有当该曲目是当前曲目时，封面加载完才触发 `StateChanged`。
- `MainWindow.UpdateUiState()` 更新 `PlayerArtworkImage` 和 `NowPlayingCoverImage`。

### 11.6 回退状态矩阵

| 条件 | 列表 | 底部播放栏 | 正在播放页 |
|---|---|---|---|
| 无曲目 | 不显示行 | 首字母 `M` | 音乐图标 |
| 当前曲目无封面 | 音乐图标 | 标题首字母 | 标题首字母 |
| 当前曲目有封面 | 封面 | 封面 | 封面 |
| 非当前曲目有封面 | 封面 | 不适用 | 不适用 |

### 11.7 已验证格式

- 带内嵌封面的 FLAC：成功提取并显示。
- 无封面的 WAV：返回非图片缩略图或被忽略，保持回退。
- 带内嵌封面的 FLAC 在 `0.1.0-alpha.3` 通过导入/选择流程首次读取后生成 `cache/covers/<TrackID>`（原始 BMP 缩略图，样本 589,878 字节），再次启动日志确认走 `Loaded cached cover` 路径。
- 无封面 WAV 不生成封面缓存文件。
- 启动缓存夹具验证：预置 `cache/covers/<TrackID>` 的曲目日志记录 `Loaded cached cover`；另一个无缓存曲目在启动阶段不调用 Shell、不写缓存文件。
- 历史实测封面读取约 40ms（本机样本，不代表所有文件）。

---

## 12. 主题、Mica 与标题栏

### 12.1 外观模式

枚举：

```csharp
public enum AppThemeMode
{
    System,
    Light,
    Dark
}
```

“设置 → 外观”的“选择模式”下拉框按以下顺序显示：

```text
跟随系统 → 深色 → 浅色
```

选择后立即更新 `RootGrid.RequestedTheme` 并持久化到 `userdata/config/autoexec.json`。

### 12.2 XAML 主题

`ApplyTheme`：

```text
System → ElementTheme.Default
Light  → ElementTheme.Light
Dark   → ElementTheme.Dark
```

设置到 `RootGrid.RequestedTheme`，主题资源向所有子控件传播。

### 12.3 Mica

构造函数中设置：

```csharp
SystemBackdrop = new MicaBackdrop
{
    Kind = MicaKind.Base
};
```

`RootGrid` 背景透明，页面大面积容器使用半透明 Fluent 资源，不绘制复杂背景图。仅当 Windows 的 `UISettings.AdvancedEffectsEnabled` 与 MPlayer 的“透明效果”开关同时为真时启用 Mica；否则 `SystemBackdrop=null`，窗口改用纯色背景（深色 `#202020`、浅色 `#F3F3F3`）。监听 `AdvancedEffectsEnabledChanged`，系统设置变化时实时更新开关可用状态与窗口背景。

最低目标系统是 Windows 10 19041，但 Mica 的完整视觉体验以 Windows 11 为准；旧系统由 Windows App SDK 负责降级。

### 12.4 标题栏主题联动

- 监听 `RootGrid.ActualThemeChanged`。
- 每次实际主题改变时重新设置 `AppWindow.TitleBar`。
- 系统模式下 `ElementTheme.Default` 跟随 Windows 应用主题。
- 不强制 `CoreWebView2Profile.PreferredColorScheme`，因为项目已不使用 WebView。

### 12.5 系统强调色

所有主要强调色使用：

- `AccentFillColorDefaultBrush`
- `AccentTextFillColorPrimaryBrush`
- `AccentButtonStyle`

没有在业务 UI 中硬编码“Windows 默认蓝”；仅在 `UISettings` 读取失败时使用 `#0078D4` 作为兜底。系统强调色变化时，按钮、选中标记、播放圆按钮等会随之变化。

### 12.6 手动主题色覆盖

- `AccentColorPalette` 保存从 Windows 11 设置“颜色”页采样得到的 36 个预设颜色（4×9 色板）及中文名称。
- “跟随系统”使用 `UISettings.GetColorValue(UIColorType.Accent)` 及 `AccentLight1..3`、`AccentDark1..3`。
- 手动颜色根据基础色计算 `Light1..3`（向白色混合 10%/20%/30%）与 `Dark1..3`（向黑色混合 10%/20%/30%）。
- `ApplyAccentColor` 原地更新当前主题实际使用的 `AccentFillColor*`、`AccentTextFillColor*`、`AccentButtonBackground*` 及相关强调色画刷，因此 `AccentButtonStyle`、导航指示、滑块、开关和自绘图标会同步更新。
- 深色主题使用 `Light2/Light3` 作为填充和强调文字，浅色主题使用 `Dark1/Dark2/Dark3`；主题切换时重新计算写回。
- 监听 `UISettings.ColorValuesChanged` 更新系统色预览与系统强调色。

---

## 13. 数据目录与持久化格式

### 13.1 数据目录选择

`AppPaths.DataDirectory` 使用懒加载，只解析一次。

优先级：

1. `%LocalAppData%\MPlayer`
2. 可执行文件旁的 `MPlayerData`
3. `%TEMP%\MPlayer`

每个候选目录都会先创建完整子目录树，再进行可写探测：

```text
创建 cache / cache/covers / userdata / userdata/config / userdata/playlists
写入 .write-test-{PID}
删除探测文件
```

全部失败时直接创建临时目录及其子目录并返回。`AppPaths` 只在进程首次访问时解析一次，但各服务保存时会再次确保自己的父目录存在。

### 13.2 数据文件

```text
{DataDirectory}/
├─ cache/
│  ├─ mplayer.log
│  ├─ playback-states.json
│  ├─ playback-states.json.tmp     （写入中短暂存在）
│  └─ covers/
│     ├─ <TrackID>                 （原始缩略图字节）
│     └─ <TrackID>.tmp             （写入中短暂存在）
└─ userdata/
   ├─ config/
   │  ├─ autoexec.json
   │  └─ autoexec.json.tmp         （写入中短暂存在）
   └─ playlists/
      ├─ library.json
      └─ library.json.tmp          （写入中短暂存在）
```

首次启动后，`AppPaths` 创建全部目录；`AppLog.EnsureLogFile()` 创建空的 `cache/mplayer.log`；`PlaybackStateService`、`PreferencesService` 和 `LibraryService` 在文件缺失时静默写入默认 JSON。每个文件只保存自己的职责范围，不跨 `cache`/`userdata` 边界。

### 13.3 `cache/playback-states.json`

只保存缓存型播放状态。JSON 使用 Web 默认命名策略（camelCase）并格式化缩进。

示意：

```json
{
  "currentTrackId": "0123456789abcdef",
  "positionSeconds": 42.75
}
```

默认值：

| 字段 | 默认 |
|---|---|
| `currentTrackId` | `null` |
| `positionSeconds` | `0` |

- 文件缺失时写入默认对象。
- 文件内容为 `null` 时重写默认对象。
- 写入先落到 `playback-states.json.tmp`，再 `File.Move(..., overwrite: true)` 原子替换。
- 加载或保存异常写入日志并回退默认值/忽略失败；损坏文件不会被主动覆盖。
- `positionSeconds` 在 ViewModel 中约束为非负；启动恢复若超过曲目时长，会按现有规则回退到结束前约 50ms。

### 13.4 `userdata/config/autoexec.json`

保存用户偏好设置。枚举使用 `JsonStringEnumConverter` 存成字符串。

示意：

```json
{
  "repeatMode": "One",
  "shuffle": true,
  "volume": 0.35,
  "isMuted": false,
  "volumeWheelStepPercent": 2,
  "themeMode": "Dark",
  "transparencyEnabled": true,
  "accentColorHex": "#0078D4"
}
```

默认值：

| 字段 | 默认 |
|---|---|
| `repeatMode` | `All` |
| `shuffle` | `false` |
| `volume` | `0.8` |
| `isMuted` | `false` |
| `volumeWheelStepPercent` | `2`（0 表示禁用，技术范围 0～100） |
| `themeMode` | `System` |
| `transparencyEnabled` | `true` |
| `accentColorHex` | `null`（跟随 Windows 系统强调色） |

- 文件缺失时写入默认对象；内容为 `null` 时重写默认对象。
- 每次启动由 `PreferencesService.Load()` 读取，ViewModel 对音量、`volumeWheelStepPercent` 和主题色做范围/格式规范化，MainWindow 立即应用外观、透明效果和主题色。
- `volumeWheelStepPercent` 默认 `2`；非有限值回退 `2`，其余限制在 `0`～`100`。当前暂无设置 UI，可由 `autoexec.json` 手动修改或通过 `PlayerViewModel.SetVolumeWheelStepPercent(double)` 预留接口写入。
- 所有用户设置变化只写此文件；写入采用 `autoexec.json.tmp` 原子替换。
- 加载或保存异常写入日志并回退默认值/忽略失败；损坏文件不会被主动覆盖。

### 13.5 `userdata/playlists/library.json`

音乐库持久化模型不变，移动至 `userdata/playlists/library.json`：

```json
{
  "roots": [
    {
      "id": "a1b2c3d4",
      "path": "D:\\Music\\Library"
    }
  ],
  "tracks": [
    {
      "id": "0123456789abcdef",
      "rootId": "a1b2c3d4",
      "relativePath": "Artist\\Album\\track.flac",
      "title": "track"
    }
  ]
}
```

- 文件缺失时 `LibraryService` 立即写入空库默认对象。
- 加载损坏 JSON 时回退为空库；正常启动时不会主动覆盖损坏文件，除非后续操作触发重写。
- 写入先落到 `library.json.tmp`，再原子替换。

### 13.6 `cache/mplayer.log`

日志文件位置为 `cache/mplayer.log`，启动时确保存在；格式和错误处理见第 14 节。

### 13.7 旧版根目录布局兼容性

`0.1.0-alpha.4` 已移除旧版根目录布局的迁移兼容：

- 不再读取或迁移数据根目录下的 `library.json`、`playback-state.json`、`mplayer.log`。
- 运行时服务只使用 `userdata/playlists/library.json`、`cache/playback-states.json`、`userdata/config/autoexec.json` 和 `cache/mplayer.log`。
- 若根目录仍残留旧版文件，它们不会被读取、改写或删除；缺少新结构文件时，启动流程会静默创建默认新文件。
- 从 alpha.2 等旧布局升级时，需要先使用 alpha.3 完成迁移，或手动将数据放入新结构并完成拆分为正确位置。

### 13.8 兼容性

- 反序列化默认忽略未知 JSON 字段。
- 旧版本遗留的 `root.hostName` 之类字段不会影响当前模型。
- 旧版根目录布局与合并式 `playback-state.json` 不再被读取或迁移。
- 当前没有显式 schema version 字段。
- 删除或重命名字段时需要评估旧文件的兼容处理。

---

## 14. 日志与错误处理

### 14.1 AppLog

日志文件：

```text
{DataDirectory}/cache/mplayer.log
```

单行格式：

```text
2026-12-23T23:31:32.1234567+08:00 [INFO] message
2026-12-23T23:31:32.1234567+08:00 [ERROR] message: exception
```

特点：

- 静态全局锁，线程安全。
- 同步追加。
- `AppLog.EnsureLogFile()` 在启动时创建空日志文件；文件缺失时后续追加会自动重建。
- 目录或写入失败时静默忽略，日志永不阻止应用启动。

当前会记录：

- 打开媒体文件。
- `Media opened` 和时长。
- `Media ended`。
- `Media failed`。
- 封面读取成功（原始读取或缓存命中）。
- 封面缓存读取/写入异常。
- 文件/文件夹选择器异常。
- 添加、扫描、拖放异常。
- 状态加载/保存异常。

注意：媒体打开失败日志包含完整源路径，日志只保存在本地。

### 14.2 用户可见反馈

使用底部右侧 `InfoBar`：

| 场景 | 级别 | 关闭 |
|---|---|---|
| 添加成功 | Informational | 2.8 秒 |
| 重复歌曲 | Informational | 2.8 秒 |
| 空文件夹 | Informational | 2.8 秒 |
| 随机开启/关闭 | Informational | 2.8 秒 |
| 循环模式切换 | Informational | 2.8 秒 |
| 主题切换 | Informational | 2.8 秒 |
| 无法打开选择器 | Error | 手动 |
| 无法打开媒体 | Error | 手动 |
| 播放失败 | Error | 手动 |
| 扫描/拖放失败 | Error | 手动 |

### 14.3 状态异常

| 情况 | 行为 |
|---|---|
| 目录或文件缺失 | 启动时静默创建目录、空日志与默认 JSON |
| `userdata/playlists/library.json` 损坏 | 按空库启动 |
| `cache/playback-states.json` 损坏 | 记录错误，使用默认播放状态 |
| `userdata/config/autoexec.json` 损坏 | 记录错误，使用默认偏好 |
| 状态/偏好保存失败 | 记录错误，播放继续 |
| 音源文件消失 | 启动恢复时从库中移除 |
| 媒体格式不支持 | `MediaFailed` → InfoBar Error |
| 封面缓存无法解码 | 记录日志，回退到系统缩略图流程；成功时覆盖写入有效缓存 |
| 封面读取失败 | 记录日志，保留回退图标 |
| 弹窗被关闭 | 保持当前状态不变 |

---

## 15. 核心类与接口速查

### 15.1 `PlayerViewModel`

主要公开属性：

| 属性 | 类型 | 说明 |
|---|---|---|
| `FilteredTracks` | `ObservableCollection<TrackItem>` | 列表绑定源 |
| `Tracks` | `IReadOnlyList<TrackItem>` | 完整队列 |
| `CurrentTrack` | `TrackItem?` | 当前曲目 |
| `HasTracks` | `bool` | 音乐库非空 |
| `HasVisibleTracks` | `bool` | 搜索结果非空 |
| `TrackCount` | `int` | 完整数量 |
| `VisibleTrackCount` | `int` | 过滤后数量 |
| `IsPlaying` | `bool` | 是否播放中 |
| `IsBusy` | `bool` | 是否正在打开媒体 |
| `IsMuted` | `bool` | 静音 |
| `Shuffle` | `bool` | 随机 |
| `Volume` | `double` | 0～1 |
| `VolumeWheelStepPercent` | `double` | 滚轮每档音量百分比，默认 2；0 表示禁用 |
| `RepeatMode` | `RepeatMode` | 循环模式 |
| `ThemeMode` | `AppThemeMode` | 外观模式 |
| `TransparencyEnabled` | `bool` | MPlayer 透明效果偏好 |
| `AccentColorHex` | `string?` | 手动主题色；`null` 表示跟随系统 |
| `Position` | `TimeSpan` | 当前进度 |
| `Duration` | `TimeSpan` | 总时长 |
| `ProgressValue` | `double` | 0～1000 |
| `SearchQuery` | `string` | 搜索词 |
| `CurrentTitle` | `string` | 当前标题或占位 |
| `CurrentMeta` | `string` | 格式与相对路径 |
| `PlaybackStatusText` | `string` | 中文状态 |
| `RepeatModeLabel` | `string` | 中文模式 |
| `ThemeModeLabel` | `string` | 中文主题 |

主要方法：

| 方法 | 说明 |
|---|---|
| `InitializeAsync()` | 恢复音乐库和当前曲目 |
| `ApplySearch(string?)` | 更新过滤结果 |
| `AddFilesAsync(...)` | 添加多个文件 |
| `AddScannedFolderAsync(...)` | 添加预扫描文件夹 |
| `RemoveTrackAsync(id)` | 移除单曲 |
| `ClearLibrary()` | 清空库 |
| `SelectTrackAsync(track, autoplay, startAt, allowShellFallback)` | 触发封面检查并委托 `PlaybackEngine` 打开曲目 |
| `TogglePlayPauseAsync()` | 委托引擎播放/暂停 |
| `PlayAllAsync()` | 委托引擎从第一首播放 |
| `NextAsync(bool)` | 委托引擎下一首，并按需显示队列结束提示 |
| `PreviousAsync()` | 委托引擎上一首或回到开头 |
| `SeekToFraction(double)` | 委托引擎按 0～1 定位并处理状态落盘 |
| `SeekBy(TimeSpan)` | 委托引擎相对定位并保存状态 |
| `SetVolume(double)` | 委托引擎设置音量并保存偏好 |
| `SetVolumeWheelStepPercent(double)` | 设置并保存滚轮步长（后续设置 UI 的预留接口） |
| `ToggleMute()` | 委托引擎切换静音并保存偏好 |
| `ToggleShuffle()` | 委托引擎切换随机并保存偏好 |
| `CycleRepeatMode()` | 委托引擎切换循环并保存偏好 |
| `SetThemeMode(mode)` | 设置外观 |
| `SetTransparencyEnabled(bool)` | 设置透明效果偏好 |
| `SetAccentColor(string?)` | 设置手动主题色或恢复跟随系统 |
| `SavePlaybackState()` | 写 `cache/playback-states.json` |
| `SavePreferences()` | 写 `userdata/config/autoexec.json` |
| `SaveState()` | 依次保存播放状态与用户偏好 |
| `Dispose()` | 取消封面任务、保存状态并释放 `PlaybackEngine` |

事件：

| 事件 | 触发 |
|---|---|
| `StateChanged` | 需要刷新底部栏/正在播放/列表选中 |
| `LibraryChanged` | 曲目集合或过滤结果变化 |
| `Notification` | 需要 InfoBar 轻量通知 |

### 15.2 `PlaybackEngine` 与 `PlaybackService`

`MPlayer.Engine.PlaybackEngine`（纯 C#，`src/MPlayer.Engine/PlaybackEngine.cs`）：

- 持有完整播放队列、当前 `TrackData`、随机历史和重复模式。
- 处理异步加载版本、待定位/待自动播放、媒体打开/结束/失败、时长/进度和播放状态机。
- 通过 `IPlaybackBackend` 调用平台后端，并对外发送 `StateChanged`、`StateSaveRequested`、`PlayingChanged`、`PositionUpdated`、`TrackOpened`、`DurationUpdated`、`OpenFailed` 和 `PlaybackFailed`。
- 不引用 WinUI、WinRT、`StorageFile`、`MediaPlayer`、App 服务或持久化实现。

`MPlayer.App.Services.PlaybackService`（实现 `IPlaybackBackend`）：

- 封装 `MediaPlayer` 与 SMTC。
- 将 `PlaybackBackendState`、媒体事件、位置和时长派发回 UI 线程。
- 实现 `SetSourceAsync(string)`、`TrySetPosition(TimeSpan)`、`ClearSource()`、`Play()`、`Pause()`、`UpdateMetadata(TrackData)`、`UpdateTransportStatus(bool)` 和 `Dispose()`。

该边界允许后续用 C++/FFmpeg 后端实现同一 `IPlaybackBackend` 契约，而 UI 与 `PlayerViewModel` 不需要直接引用底层播放器类型。

### 15.3 `LibraryService`

方法：

- `Restore()`
- `ScanFolder(string)`
- `AddFiles(IEnumerable<string>)`
- `AddScannedFolder(string, IReadOnlyList<string>)`
- `RemoveTrack(string)`
- `ClearTracks()`

### 15.4 存储、缓存与路径服务

- `PlaybackStateService`
  - `Load() → AppPlaybackState`
  - `Save(AppPlaybackState)`
  - 仅读写 `cache/playback-states.json`。
- `PreferencesService`
  - `Load() → AppPreferences`
  - `Save(AppPreferences)`
  - 仅读写 `userdata/config/autoexec.json`。
- `CoverCacheService`
  - `TryGetExistingPath(string trackId, out string path)`
  - `SaveThumbnailAsync(string trackId, StorageItemThumbnail thumbnail, CancellationToken cancellationToken)`
  - 负责 TrackID 路径安全校验、空文件判断以及原始缩略图字节的临时文件写入和原子替换；不删除旧缓存。
- `AppPaths`
  - `DataDirectory`
  - `CacheDirectory` / `CoversDirectory`
  - `LogPath` / `PlaybackStatesPath`
  - `UserDataDirectory` / `ConfigDirectory` / `AutoExecPath`
  - `PlaylistsDirectory` / `LibraryPath`
  - 解析可写数据根目录并创建完整子目录树。
- `AppLog`
  - `EnsureLogFile()`
  - `Info(string)` / `Error(string, Exception)`
  - 写入 `cache/mplayer.log`。

### 15.5 模型

`TrackData`（`MPlayer.Engine`）：

```csharp
record TrackData(
    string Id,
    string RootId,
    string RelativePath,
    string FilePath,
    string Title,
    string FileName,
    string Extension)
```

`TrackItem`：

- 不可变身份属性：`Id / RootId / RelativePath / FilePath / Title / FileName / Extension`
- 可变通知属性：`DurationText / CoverImage / HasCover`
- 静态工具：`FormatTime(TimeSpan)`

`UserNotification`：

```csharp
record UserNotification(string Message, bool IsError = false)
```

`AccentColorOption`：

- 表示 Windows 设置色板中的一个主题色选项。
- 持有 `Id / Name / ColorHex / SwatchBrush / CheckBrush` 和选择状态通知。
- 定义在独立的 `AccentColorOption.cs` 中。

`AccentColorPalette`：

- 定义在独立的 `AccentColorPalette.cs` 中。
- 提供 36 个预设颜色、十六进制颜色解析与规范化。

`AppPlaybackState`：

- 仅保存 `CurrentTrackId`（默认 `null`）和 `PositionSeconds`（默认 `0`）。
- `RepeatMode` 定义在 `MPlayer.Engine`；`AppThemeMode` 和 `UserNotification` 定义在 App 模型中。

`AppPreferences`：

- `RepeatMode`（默认 `All`）
- `Shuffle`（默认 `false`）
- `Volume`（默认 `0.8`）
- `IsMuted`（默认 `false`）
- `VolumeWheelStepPercent`（默认 `2`；`0` 表示禁用，范围 `0`～`100`；另有默认/最小/最大常量）
- `ThemeMode`（默认 `System`）
- `TransparencyEnabled`（默认 `true`）
- `AccentColorHex`（默认 `null`，表示跟随系统）

### 15.6 `WatermarkOverlay`

- 文件：`src/MPlayer.App/Controls/WatermarkOverlay.xaml(.cs)`。
- 类型：`public sealed partial class WatermarkOverlay : UserControl`。
- 编译条件：仅 `EnableWatermark=true` 时包含该类型和 XAML 页面；默认由 `Version` 的 `-alpha`/`-beta`/`-rc` 预发布后缀触发，命令行覆盖仅限本地诊断。
- 职责：渲染全窗口 `testing` 水印，自行处理画布尺寸、裁剪、重复排布和窗口缩放响应。
- 挂载接口：`AttachTo(Grid root)` 创建控件，设置 `Row=0`、`RowSpan=RowDefinitions.Count`，并追加到目标 Grid 的最后。
- 主要常量：水平间距 180、垂直间距 96、画布冗余 120、重建阈值 24。
- 不依赖 `PlayerViewModel`、`PlaybackService`、持久化或网络，仅作为纯视觉叠加层存在。

---

## 16. 构建、运行与发布产物

### 16.1 Visual Studio

1. 打开 `MPlayer.sln`。
2. 选择 `Debug | x64` 或 `Release | x64`。
3. 生成 `MPlayer.App`。

### 16.2 命令行

Debug：

```powershell
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe' `
  '.\src\MPlayer.App\MPlayer.App.csproj' `
  /restore /m /p:Configuration=Debug /p:Platform=x64 /p:NuGetAudit=false /v:minimal
```

Release：

```powershell
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe' `
  '.\MPlayer.sln' `
  /restore /m /p:Configuration=Release /p:Platform=x64 /p:NuGetAudit=false /v:minimal
```

### 16.3 输出路径

Debug：

```text
src\MPlayer.App\bin\x64\Debug\net11.0-windows10.0.26100.0\win-x64\
```

Release：

```text
src\MPlayer.App\bin\x64\Release\net11.0-windows10.0.26100.0\win-x64\
```

可执行文件：

```text
MPlayer.exe
```

### 16.4 发布目录特点

- 普通 Debug/Release 输出因为 `WindowsAppSDKSelfContained=true`，目录文件较多，但仍依赖本机 .NET 11 Runtime。
- 包含大量 Windows App SDK/WinUI/DirectML/本地化资源。
- 可能包含传递依赖 `WebView2Loader.dll`，但应用不使用 WebView。
- 不包含音乐文件。
- 不包含运行时生成的 `MPlayerData`、`cache` 或 `userdata`；封面缓存位于应用数据目录，不会打入发布目录。
- 自包含便携发布会额外包含 .NET 11 Runtime，并移除 PDB、`MPlayerData` 等非分发文件。

### 16.5 解决方案配置

`.sln` 中显示 `x86` 配置，但项目只有 x64，Visual Studio 将 `x86` 映射到项目的 `Debug|x64` / `Release|x64`。实际仍只构建 x64。

### 16.6 自包含便携 ZIP

打包脚本位于 `scripts/Package-Portable.ps1`：

```powershell
& '.\scripts\Package-Portable.ps1'
```

如本机 MSBuild 路径不同，可通过 `-MSBuildPath` 指定。脚本执行的发布配置为：

```text
Configuration=Release
Platform=x64
RuntimeIdentifier=win-x64
SelfContained=true
WindowsAppSDKSelfContained=true
PublishSingleFile=false
PublishTrimmed=false
PublishReadyToRun=false
DebugType=None
DebugSymbols=false
```

输出位置：

```text
artifacts/
├─ publish/MPlayer-<Version>-win-x64/
├─ MPlayer-<Version>-win-x64-portable.zip
└─ MPlayer-<Version>-win-x64-portable.zip.sha256
```

脚本会：

1. 读取 `MPlayer.App.csproj` 中的 `Version` 并用于目录和 ZIP 命名。
2. 执行 .NET 与 Windows App SDK 双重自包含发布，并通过 csproj 的 `CopyWinUIResourcesToPublish` 目标补齐发布流程遗漏的项目 XBF/PRI 资源；XBF 按相对目录复制，当前覆盖根目录、`Controls/`、`Resources/` 和 `Views/`。
3. 删除所有 `.pdb` 和可能出现的 `MPlayerData/`。
4. 复制 `README.md` 到发布目录，并保留 `LICENSE`、`NOTICE`、`THIRD-PARTY-NOTICES/`。
5. 校验 `MPlayer.exe`、`MPlayer.dll`、`MPlayer.Engine.dll`、核心运行时文件、`App.xbf`、`MainWindow.xbf`、`Controls\PlayerBar.xbf`、`Resources\ControlStyles.xbf`、`Views\AboutPage.xbf`、`Views\AppearancePage.xbf`、`Views\LibraryPage.xbf`、`Views\LicensesPage.xbf`、`Views\NowPlayingPage.xbf`、`Views\SettingsPage.xbf`、`MPlayer.pri`（预发布版还包含 `Controls\WatermarkOverlay.xbf`）、`includedFrameworks` 及对应版本的 .NET Runtime 许可证/第三方声明。
6. 以单一顶层目录压缩 ZIP，并生成 LF 换行的 SHA-256 校验文件。

`artifacts/` 已被 `.gitignore` 忽略，不提交到仓库。水印仍由 `Version` 自动决定：当前 `0.1.0-alpha.9` 为预发布版本，构建/发布时自动包含水印；正式稳定版不包含。

---

## 17. 开发与调试指南

仓库内所有文本源文件、项目文件、文档、脚本和第三方许可/声明文本统一使用 UTF-8（无 BOM）与 LF 换行；`.gitattributes` 对当前和计划中的文本类型强制 `eol=lf`，二进制资源保持原始编码。C# 和通用文本风格由根目录 `.editorconfig` 统一，包括文件范围命名空间、私有字段 `_camelCase`、常量/公开成员 PascalCase、大括号、using 排序和空白格式。

### 17.1 修改 UI

主要改动位置：

- 主窗口壳层、导航和共享布局：`MainWindow.xaml(.cs)`
- 独立音乐库页：`Views/LibraryPage.xaml(.cs)`
- 独立正在播放页：`Views/NowPlayingPage.xaml(.cs)`
- 独立底部播放栏：`Controls/PlayerBar.xaml(.cs)`
- 独立设置页：`Views/SettingsPage.xaml(.cs)`
- 独立外观页与外观选项状态：`Views/AppearancePage.xaml(.cs)`
- 独立关于页：`Views/AboutPage.xaml(.cs)`
- 独立许可页与许可内容转场：`Views/LicensesPage.xaml(.cs)`
- 共享控件样式：`Resources/ControlStyles.xaml`（由 `App.xaml` 合并）
- 主题色条目与色板模型：`Models/AccentColorOption.cs`、`Models/AccentColorPalette.cs`
- 页面级转场：`MainWindow.xaml.cs`；许可内容转场：`Views/LicensesPage.xaml.cs`；规则见 7.13 页面与许可内容转场
- 水印样式与排布：`Controls/WatermarkOverlay.xaml(.cs)`；不要在 `MainWindow` 内复制水印常量或样式
- 水印构建开关：`MPlayer.App.csproj` 的 `Version` 预发布检测、`EnableWatermark` 显式覆盖、`WATERMARK_ENABLED` 及 `Page`/`Compile Remove` 规则
- 状态与业务：`PlayerViewModel.cs`

修改 XAML 控件后，确认：

- 控件 `x:Name` 是否在代码中使用。
- 事件处理器签名是否匹配。
- 是否仍使用 `ThemeResource` 而不是硬编码浅/深色。
- 窄窗口和较矮窗口是否仍能完整显示。
- 无障碍名称和 Tooltip 是否保留。

### 17.2 修改播放逻辑

重点文件：

- `src/MPlayer.Engine/PlaybackEngine.cs`：队列、随机/循环、切歌、加载竞态和播放状态机。
- `src/MPlayer.Engine/IPlaybackBackend.cs`：平台无关后端契约与状态枚举。
- `Services/PlaybackService.cs`：Windows `MediaPlayer`/SMTC 适配与 UI 线程事件派发。
- `ViewModels/PlayerViewModel.cs`：触发播放操作、转发引擎事件、协调持久化与封面。
- `Controls/PlayerBar.xaml(.cs)`：播放/切歌/随机/循环/静音/定位/音量控件与事件。
- `Views/NowPlayingPage.xaml(.cs)`：当前曲目和封面的正在播放展示。
- `MainWindow.xaml.cs`：接收 `PlayerBar` 事件并调用 `PlayerViewModel`。

不要同时维护两套播放状态源。当前唯一播放业务状态源是 `PlaybackEngine`；`PlayerViewModel` 负责 UI 投影与应用服务协调。

### 17.3 增加支持格式

修改 `LibraryService.SupportedExtensions`。

受它影响的地方：

- `FileOpenPicker` 过滤器自动增加。
- 文件夹扫描白名单自动增加。
- 拖放文件过滤自动使用新列表。

修改后应测试：

- `MediaPlayer` 是否能打开。
- 时长是否可读。
- 封面是否可读。
- 损坏文件是否能触发 InfoBar。

### 17.4 修改持久化模型

涉及：

- `LibraryState.cs`
- `LibraryRoot.cs`
- `TrackEntry.cs`
- `src/MPlayer.Engine/TrackData.cs`
- `AppPlaybackState.cs`
- `AppPreferences.cs`
- `PlayerViewModel.cs`
- `LibraryService.cs`
- `PlaybackStateService.cs`
- `PreferencesService.cs`
- `CoverCacheService.cs`
- `AppPaths.cs`

建议：

- 新字段必须有安全默认值。
- 避免修改已有字段含义。
- 播放状态缓存与用户偏好必须分别写入 `cache/playback-states.json` 和 `userdata/config/autoexec.json`，不得跨文件混写。
- 需要变更时增加版本字段和迁移逻辑。
- 用当前数据结构做缺少字段、损坏 JSON 与默认值回退验证；旧版根目录布局不再支持自动迁移。

### 17.5 调试数据目录

正常机器：

```text
%LocalAppData%\MPlayer\
├─ cache\
└─ userdata\
```

在受限会话或开发验证中，如果首选目录不可写，应用可能使用：

```text
{可执行文件目录}\MPlayerData\
├─ cache\
└─ userdata\
```

因此调试时先确认日志实际写到 `cache\mplayer.log` 的哪个数据根目录。

### 17.6 UI Automation 冒烟测试

项目当前没有自动化测试工程，但 WinUI 控件暴露了 AutomationId。

典型定位方式：

- `PlayAllButton`
- `PlayPauseButton`
- `PreviousButton`
- `NextButton`
- `ShuffleToggle`
- `RepeatToggle`
- `MuteButton`
- `SeekSlider`
- `VolumeSlider`
- `SearchBox`
- `LibraryNavItem`
- `NowPlayingNavItem`
- `SettingsButton`
- `SettingsAppearanceButton`
- `SettingsAboutButton`
- `AppearanceBackButton`
- `ThemeModeComboBox`
- `TransparencyToggleSwitch`
- `SystemAccentButton`
- `AccentColorItemsControl`
- `AboutBackButton`
- `OpenSourceLicensesButton`
- `LicensesBackButton`
- `LicenseList`
- `TrackList`
- `CurrentTitleText`
- `CurrentTimeText`
- `TotalDurationText`
- `QueueCountText`
- `OverviewSubtitleText`
- `ViewOnGithubButton`

可使用 PowerShell + `UIAutomationClient`：

```powershell
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$process = Get-Process MPlayer
$root = [System.Windows.Automation.AutomationElement]::FromHandle(
    $process.MainWindowHandle)

$condition = [System.Windows.Automation.PropertyCondition]::new(
    [System.Windows.Automation.AutomationElement]::AutomationIdProperty,
    'PlayPauseButton')

$button = $root.FindFirst(
    [System.Windows.Automation.TreeScope]::Descendants,
    $condition)

$button.GetCurrentPattern(
    [System.Windows.Automation.InvokePattern]::Pattern).Invoke()
```

### 17.7 截图验证

WinUI 窗口可通过 Win32 `PrintWindow` + `PW_RENDERFULLCONTENT` 截图。

注意：

- PowerShell 进程应先调用 `SetProcessDPIAware()`，否则高分屏下窗口矩形会被虚拟化。
- 交互触发的焦点框可能出现在截图中，不代表鼠标点击时也显示。

### 17.8 临时测试数据

可以在 Debug 输出目录下的 `MPlayerData` 写入测试数据：

- 新布局：`userdata\playlists\library.json`、`userdata\config\autoexec.json`、`cache\playback-states.json`、`cache\covers\<TrackID>`。
- 验证旧版根目录 `library.json`、`playback-state.json`、`mplayer.log` 不会被读取或迁移。

测试完后应删除 `MPlayerData`，避免影响下一次验证。Release 输出目录和便携包在交付前应保持无 `MPlayerData`、`cache` 或 `userdata`。

---

## 18. 测试与验证记录

当前没有 xUnit/NUnit/Playwright 等自动化测试项目。以下为历次开发中实际执行过的构建、窗口和 UI Automation 冒烟验证。

### 18.1 构建

- Debug x64：多次无警告通过。
- Release x64：最终版本无警告通过。
- 当前 `0.1.0-alpha.9` 的 Debug x64 与 Release x64 构建均通过。
- 加入独立水印控件与 GitHub 外链入口后，Debug/Release x64 再次通过。
- 版本条件验证：当前 `0.1.0-alpha.9` 在 Debug/Release 的 MSBuild 项中均包含 `Controls/WatermarkOverlay.xaml(.cs)` 且定义 `WATERMARK_ENABLED`。
- 稳定版验证：MSBuild 评估 `/p:Version=0.1.0` 时，Debug/Release 均移除水印的 `Page`/`Compile` 项且不定义 `WATERMARK_ENABLED`。
- 预发布版本验证：`/p:Version=0.3.0-beta.3` 与 `/p:Version=1.2.0-rc.2` 均自动启用 `EnableWatermark`；`/p:EnableWatermark=true|false` 可覆盖版本判断。
- 当前 `0.1.0-alpha.9` 的 Debug 与 Release 构建后，两个输出程序集均包含 `WatermarkOverlay`/`MPlayer.Controls` 符号，输出目录均包含 `Controls\WatermarkOverlay.xbf`。
- 当前 Release 可执行文件可启动并显示空状态。

### 18.2 音频播放

使用 4 秒 PCM WAV 测试文件验证：

- 真实 `MediaPlayer` 打开媒体，时长显示 `0:04`。
- 播放按钮切换为暂停图标。
- 当前时间从 `0:00` 推进到 `0:01+`。
- 暂停后时间停止。
- 列表循环下播放结束自动重播。

使用三首 WAV 验证：

- 第一首结束后自动打开并播放第二首。
- 下一首切到第三首。
- 在第三首播放 3 秒内点击上一首，切回第二首。

### 18.3 队列与控件

已验证：

- 搜索 `zzzz` 显示 0 条结果，副标题显示“找到 0 首”。
- 搜索 `Test` 显示 1 条。
- 清空搜索后恢复完整数量。
- 进度滑块 500 对应约 50% 位置。
- 音量 35%。
- 重复 Toggle 状态：All → One → Off → All。
- 随机 Toggle 开关。
- 静音与取消静音。
- 移除曲目后数量为 0，显示空状态，播放器复位。
- 清空操作使用内容确认对话框。

### 18.4 状态恢复

验证过的恢复项：

- 当前曲目。
- 暂停位置约 2 秒。
- 音量 35%。
- 随机开启。
- 深色/外观模式。

退出再启动后均能正确恢复。`0.1.0-alpha.3` 起，曲目与位置写入 `cache/playback-states.json`，音量、随机、深色与主题色等偏好写入 `userdata/config/autoexec.json`；UI Automation 验证 `autoexec.json` 中的 `themeMode=Dark`、`accentColorHex=#0078D4`、`volume=0.35`、`shuffle=true` 能恢复为“深色”、`当前：蓝色`、`35%` 与随机状态。

### 18.5 主题

- 跟随系统能读取 Windows 主题。
- 手动浅色、深色可以切换。
- 切回跟随系统后会重新使用系统主题。
- 标题栏前景、悬停、按下颜色跟随主题。
- Mica 表面和主题资源正常。

### 18.6 封面

- 真实 FLAC（约 20MB）内嵌封面成功读取。
- 读取约 40ms。
- 列表行、底部播放栏、正在播放页同时显示封面。
- 无封面 WAV 不会误用系统通用图标，正确回退。
- `0.1.0-alpha.3` 起，读取成功的封面写入 `cache/covers/<TrackID>`；重启后直接从该缓存加载，无封面 WAV 不创建缓存文件。

### 18.7 窗口缩放

验证过：

- 默认 1180×780。
- 约 1000×640 时切换为紧凑导航。
- 播放栏降到 76。
- 音乐库页面和正在播放页仍可用。
- 紧凑高度下正在播放封面缩小为 140。

### 18.8 图标

- 官方 `SymbolIcon` 播放、暂停、上一首、下一首、随机、循环、单曲循环、音量、静音均可显示。
- 播放/暂停圆按钮改用 `SymbolThemeFontFamily` 的实心播放 `U+F5B0` / 暂停 `U+F8AE` 字形，白色图标与强调色圆按钮匹配，其余控制图标保持 `SymbolIcon`。
- 单曲循环使用官方 `RepeatOne` 字形。
- 静音按钮使用 `VolumeIconButtonStyle` 无视觉状态模板；UI Automation 连续点击验证 `isMuted` 可在 `False → True → False` 间切换，单击只改变 `Volume` / `Mute` 字形，不产生背景、缩放或布局变化。

### 18.9 关于页与内嵌许可

- “设置 → 关于”入口能打开关于页，顶部返回按钮可回到设置。
- 关于页显示 `版本 0.1.0-alpha.9 · 早期开发阶段` 与 `Copyright 2026 MRG0721`。
- “开放源代码许可”页显示 17 个文档。
- MPlayer 许可文档以 `Copyright 2026 MRG0721` 和 Apache-2.0 开头。
- 选择 Windows App SDK 第三方声明时，334,621 字符的文本可从内嵌资源加载。
- 加载大文本期间进程保持响应。
- 许可列表项使用可读的 `Title · Subtitle` 自动化名称。

### 18.10 水印与 GitHub 外链

- 水印拆为独立 `WatermarkOverlay` 后，Debug/Release x64 构建通过；当前预发布版 `0.1.0-alpha.9` 在两种配置下均包含水印，Release 可启动并保持响应。
- 稳定版 `0.1.0` 的 MSBuild 评估确认：无论 Debug 还是 Release 配置，都不编译水印且不定义 `WATERMARK_ENABLED`。
- 水印使用主题资源且不拦截输入；窗口缩放时由控件自身重算覆盖范围，第一版视觉效果已确认。
- UI Automation 确认关于页存在 `ViewOnGithubButton`，处于启用且可见状态。
- URL 未出现在界面文本中；自动验证未实际拉起浏览器，发布前需手动点击确认默认浏览器打开目标仓库。

### 18.11 自包含便携包（0.1.0-alpha.3）

- 本次使用 `dotnet publish`（Release、win-x64、`SelfContained=true`）重新生成 `0.1.0-alpha.3` 自包含发布目录并压缩为便携 ZIP；`scripts/Package-Portable.ps1` 继续用于后续自动化打包。
- 发布目录共 548 个文件、约 243.00 MB（254,803,956 字节）；压缩后 ZIP 约 93.81 MB（98,366,938 字节）。
- ZIP 内含单一顶层目录 `MPlayer-0.1.0-alpha.3-win-x64/`，无 PDB、无 `MPlayerData`、无 `cache` 或 `userdata`。
- 已确认包含 `coreclr.dll`、`hostfxr.dll`、`hostpolicy.dll` 与 `.NET 11.0.1` 的 `includedFrameworks`。
- 已确认包含 `App.xbf`、`MainWindow.xbf`、`Controls/WatermarkOverlay.xbf` 和 `MPlayer.pri`；缺少这些 WinUI 资源会导致启动时在 `Microsoft.UI.Xaml.dll` 崩溃。
- 已确认包含 `README.md`、`LICENSE`、`NOTICE`，以及 14 份 LF 规范化的第三方许可/声明文本、第三方说明目录的 README 和校验清单；程序集包含 16 个嵌入许可资源。
- 仓库 48 个项目文本文件与包内 19 个自编许可/说明文本均为 UTF-8（无 BOM）+ LF；ZIP 内 `THIRD-PARTY-NOTICES` 的 14 份文件与包内 `SHA256SUMS.txt` 全部匹配。
- 当前 alpha 发布包包含水印符号；稳定版本会按版本规则自动排除。
- 将 ZIP 解压到临时目录后，`MPlayer.exe` 从解压目录成功创建真实 `MPlayer` 窗口、保持响应，关于页显示 `版本 0.1.0-alpha.3 · 早期开发阶段`，并在解压目录回退创建完整 `MPlayerData/cache` 与 `MPlayerData/userdata` 结构。
- ZIP 旁生成 LF 换行的 `.sha256` 校验文件；本次 ZIP 的 SHA-256 为 `86570494950acb3d9c024375a60b19ab959c68ff6cc3eeecbf82a206e309795d`，与生成文件一致。
- `0.1.0-alpha.2` 便携 ZIP 与校验文件仍保留在 `artifacts/` 供历史版本使用。

### 18.12 GUI 转场动画

- 本机 Windows 设置基准采集（屏幕 DPI 120，即 125%）：纵向转场从终态下方约 `175px / 140 DIP` 起滑，约 350ms；横向转场偏移约 `200px / 160 DIP`，约 400ms；位移曲线均符合 `ExponentialEase/EaseOut`、`Exponent≈10`，衰减时间常数分别约 34ms 与 40ms。
- Windows 设置的进入页面在首次可见时已保持全不透明；淡出的是旧页。观测到的 150–330ms 起始等待随页面构建量变化，属于页面准备耗时，不作为 MPlayer 的固定延迟。
- MPlayer 纵向实测：正在播放标题从起始偏移按约 33ms 时间常数快速减速，`dy` 依次收敛到 0，可见位移约在 230ms 内结束，完整 Storyboard 时长 350ms，方向向上。
- MPlayer 横向实测：进入许可页首次采样保持 `dx=200px / 160 DIP` 起始偏移，随后 `X` 单调减小归位；返回关于页时 `X` 从负偏移单调增大归位，衰减时间常数约 40ms。
- 许可列表切换沿用纵向 350ms 指数减速参数，仅右侧 `LicenseDocumentContent` 以 `Y +20 → 0` 上滑，容器与常驻列表不动。
- 已验证页面切出后从 `PageHost.Children` 移除、仅挂载当前页面；音乐库、正在播放、设置、外观、关于与许可页反复往返及转场中断恢复均正常。
- 第二次重复进入页面不再出现终态闪现；切出页面会显式停止 Storyboard 并移除可视化树，避免 `HoldEnd` 残留。
- 已抓取 Windows 设置与 MPlayer 的转场中间帧和结束帧，裁切范围内无标题栏或播放栏串层；Debug/Release x64 均构建通过。

### 18.13 设置与外观页

- 侧栏原 `ThemeButton` 与 `AboutButton` 已移除，仅保留位于原“关于”位置的 `SettingsButton`。
- UI Automation 实测：“设置”纵向滑入；设置 → 外观、设置 → 关于、外观/关于返回设置、关于 → 许可及许可返回关于的方向均为进入向左、返回向右。
- 设置层级下 `LibraryNavItem.IsSelected=false`，且通过模板 `SelectionIndicator` 显式隐藏主菜单选中条；返回主页面后恢复。
- 外观页“选择模式”为“跟随系统 / 深色 / 浅色”三项，实测切换为深色后窗口与标题栏同步切到深色主题。
- “透明效果”开关跟随 `UISettings.AdvancedEffectsEnabled`；实测关闭后窗口切换为纯色背景，重启后保持关闭状态。
- 主题色页提供 36 个从本机 Windows 11 设置“颜色”页逐项采样的预设颜色和“跟随系统”选项；实测选择“蓝色”后 Logo、导航指示、主按钮、播放按钮、滑块与开关全部变蓝，点击“跟随系统”后恢复系统绿色。
- `StatusInfoBar` 的 Informational 背景已改为不透明主题底色；浅色与深色截图确认页面内容不会透过右下角提示框。
- 重启验证 `themeMode=Dark`、`transparencyEnabled=false`、`accentColorHex=#0078D4` 可正确恢复；测试完成后已还原原始状态文件。

### 18.14 应用数据与封面缓存（0.1.0-alpha.3）

- Debug x64、Release x64 构建均通过；`0.1.0-alpha.3` 继续满足预发布水印条件。
- 旧数据不存在的首次启动：在数据根目录下自动创建 `cache/`、`cache/covers/`、`userdata/`、`userdata/config/`、`userdata/playlists/`，以及空的 `cache/mplayer.log`、`cache/playback-states.json`、`userdata/config/autoexec.json` 和 `userdata/playlists/library.json`。
- 删除整个 `cache/` 与 `userdata/` 后重启，全部目录、空日志和默认 JSON 静默重建。
- 旧布局迁移测试：在根目录准备 `library.json`、`playback-state.json`、`mplayer.log` 和一个 1 秒测试 WAV；启动后根目录仅剩 `cache` 与 `userdata`，音乐库恢复并显示曲目，旧日志内容并入 `cache/mplayer.log`，偏好字段写入 `autoexec.json`。原 `positionSeconds=2.5` 因超过测试 WAV 时长，按既有规则回退到 `0.95` 秒。
- 偏好读取与界面应用：UI Automation 确认 `autoexec.json` 中的 `volume=0.35`、`themeMode=Dark`、`accentColorHex=#0078D4`、`shuffle=true` 恢复为 `35%`、`深色`、`当前：蓝色` 与随机开启；点击随机后仅 `autoexec.json` 的 `shuffle` 变为 `false`，`playback-states.json` 仍只含 `currentTrackId` 与 `positionSeconds` 两个字段。
- 音量滚轮步长接口：`autoexec.json` 中 `volumeWheelStepPercent=5` 启动并正常关闭后保持 `5`；缺少该字段的旧偏好写回默认 `2`；`150` 与 `-5` 分别归一化为 `100` 与 `0`。
- 封面缓存：使用带内嵌封面的真实 FLAC 通过导入/选择流程首次读取，生成 `cache/covers/1122334455667788`（589,878 字节，文件头为 BMP 原始缩略图数据），日志记录 `Loaded cover`；关闭后再次启动，日志记录 `Loaded cached cover`，确认命中本地缓存。无封面 WAV 未生成缓存文件。
- 便携 ZIP 解压启动后同样在运行时数据目录创建完整 `cache`/`userdata` 结构，且 ZIP 本身不包含这些运行数据。

### 18.15 启动阶段 Shell 缩略图导致桌面图标闪烁的修复

- 真实曲库复核：66 首曲目中 38 首 FLAC 有封面缓存，28 首 OGG/MP3 无缓存。默认启动时，主窗口出现后，封面任务会为这 28 首调用 Windows Shell `StorageFile.GetThumbnailAsync`。
- 诊断结果：跳过全部封面或只跳过 Shell 缩略图后，桌面所有图标不再闪烁；跳过 SMTC、禁用 Mica 仍会闪烁；延迟曲库初始化只会把闪烁推迟约 2 秒，确认问题来自主窗口出现后的 Shell 缩略图调用。
- 修复：启动阶段的 `QueueCoverLoads` / `SelectTrackAsync` / `MediaOpened` 使用 `allowShellFallback=false`，只读取 `cache/covers/`；新导入或用户主动选择/切歌仍保留原 Shell 回退、3 路并发与缓存写入流程。
- 夹具验证：预置缓存封面在启动时正常记录 `Loaded cached cover`；无缓存曲目在启动阶段不调用 Shell、不创建缓存文件。Debug/Release x64 构建通过。

### 18.16 移除旧版数据迁移兼容（0.1.0-alpha.4）

- `AppDataMigration.cs` 与 `App.OnLaunched` 中的迁移调用已删除；运行时只读写 `cache/` 与 `userdata/`。
- Debug x64、Release x64 构建通过；`0.1.0-alpha.4` 继续满足预发布水印条件。
- UI Automation 确认关于页显示 `版本 0.1.0-alpha.4 · 早期开发阶段`。
- 旧版兼容移除测试：在数据根目录准备旧版 `library.json`、`playback-state.json`、`mplayer.log` 后启动应用；三个旧文件内容哈希保持不变，未被读取、改写或删除。
- 同一测试中，新结构自动创建并写入默认空库、默认播放状态和默认偏好（含 `volumeWheelStepPercent: 2`）；`cache/mplayer.log` 为空文件，证明旧日志未被迁移。

### 18.17 代码风格与模型文件拆分（0.1.0-alpha.4）

- 根目录新增 `.editorconfig`，统一 C# 与通用文本格式：文件范围命名空间、大括号、using 排序、空行、私有字段 `_camelCase`、常量和公开成员 PascalCase 等。
- 原先混合多个类型的模型文件拆分为单类型文件：
  - `LibraryModels.cs` 拆为 `LibraryState.cs`、`LibraryRoot.cs`、`TrackEntry.cs`、`TrackData.cs`。
  - `AppPlaybackState.cs` 中的共享枚举和提示记录拆为 `AppThemeMode.cs`、`RepeatMode.cs`、`UserNotification.cs`。
  - `AccentColorPalette` 从 `AccentColorOption.cs` 拆为独立的 `AccentColorPalette.cs`。
- 窗口和服务类中的私有静态字段统一为 `_camelCase` 命名。
- 本项不改变界面、持久化格式、播放规则或用户可见行为；Debug x64 与 Release x64 构建通过。

### 18.18 拆分 AboutPage 与 LicensesPage（v0.1.0-alpha.5）

- 新增 `Views/AboutPage.xaml(.cs)` 和 `Views/LicensesPage.xaml(.cs)`，两个页面改为独立 `UserControl`。
- `MainWindow` 不再内联关于和许可页标记，也不再直接维护许可列表、文档加载、GitHub 外链或许可内容转场；只保留导航、`PageHost` 挂载和页面级转场协调。
- 关于页自己显示程序集信息版本、发出返回/打开许可事件，并负责 GitHub 外链；许可页自己管理 17 个条目、文档加载、`LicensesBody`/`LicenseDocumentViewport` 裁剪和 20 DIP/350ms 文档内容转场。
- 共享 `IconButtonStyle` 移入 `Resources/ControlStyles.xaml`，由 `App.xaml` 合并，主窗口和独立页面共用。
- `CopyWinUIResourcesToPublish` 改为按相对目录复制所有项目生成的 XBF，并在稳定版显式排除水印 XBF；`Package-Portable.ps1` 同步校验 `Resources\ControlStyles.xbf`、`Views\AboutPage.xbf` 和 `Views\LicensesPage.xbf`。
- Debug x64、Release x64 构建通过。
- 预发布发布验证：输出包含根目录、`Controls/`、`Resources/`、`Views/` XBF 以及 `MPlayer.pri`；稳定版 `Version=0.1.0` 发布验证包含页面/资源 XBF 且不包含 `Controls\WatermarkOverlay.xbf`。
- UI Automation 验证：设置 → 关于页正常显示版本信息与 GitHub 入口；打开许可页后 17 个许可条目可见，首项显示 `MPlayer · Apache License 2.0` 并加载完整文本，选择第二项更新为 `MPlayer · NOTICE`；关于页在许可页激活时已从可视化树卸载，返回关于和设置均正常。

### 18.19 拆分 SettingsPage 与 AppearancePage（0.1.0-alpha.6）

- 新增 `Views/SettingsPage.xaml(.cs)` 和 `Views/AppearancePage.xaml(.cs)`，设置主页与外观页改为独立 `UserControl`。
- `MainWindow` 不再内联设置/外观页标记，也不再直接持有 36 个主题色选项、外观页更新标志或系统强调色画刷；设置页只发出外观/关于导航请求，外观页自己管理模式、透明开关状态、主题色选项和系统色块。
- 实际主题应用、Mica/纯色切换、强调色资源、标题栏和持久化协调仍留在 `MainWindow`，通过外观页事件驱动。
- 共享 `ColorSwatchButtonStyle` 移入 `Resources/ControlStyles.xaml`，与 `IconButtonStyle` 一起由应用级资源加载。
- `Package-Portable.ps1` 增加 `Views\AppearancePage.xbf` 和 `Views\SettingsPage.xbf` 校验。
- 项目版本推进为 `0.1.0-alpha.6`，关于页回退文本、README、HANDBOOK 与编译信息版本同步更新。
- Debug x64、Release x64 构建通过；产物 ProductVersion 与关于页均显示 `0.1.0-alpha.6`；临时发布验证确认预发布/稳定版均包含 `AppearancePage.xbf`、`SettingsPage.xbf` 及其他页面/资源 XBF，稳定版仍不包含水印 XBF。
- UI Automation 验证：设置页激活时音乐库页已卸载；外观页激活时设置页已卸载；首项主题色显示“当前：跟随系统”，选择“深色”后偏好写入 `themeMode=Dark`，选择“蓝色”后显示“当前：蓝色”，恢复“跟随系统”后显示“当前：跟随系统”且 `accentColorHex` 恢复为 `null`。
- 当前验证环境中 Windows 系统透明效果关闭，透明开关按既有门控禁用；返回设置后外观页从可视化树卸载。

### 18.20 拆分 NowPlayingPage 与 PlayerBar（0.1.0-alpha.7）

- 新增 `Views/NowPlayingPage.xaml(.cs)` 和 `Controls/PlayerBar.xaml(.cs)`，正在播放页与底部播放栏改为独立控件。
- `MainWindow` 不再直接操作正在播放页或播放栏控件；它只传入显示状态并把播放栏请求转发给 `PlayerViewModel`。
- `TrackItem` 增加 `Initial` 属性，统一曲目标题首字母计算。
- 共享 `VolumeIconButtonStyle`、`IconToggleButtonStyle`、`SmallIconButtonStyle` 移入 `Resources/ControlStyles.xaml`。
- `Package-Portable.ps1` 增加 `Controls\PlayerBar.xbf` 和 `Views\NowPlayingPage.xbf` 校验。
- 项目版本推进为 `0.1.0-alpha.7`，关于页回退文本、README、HANDBOOK 与编译信息版本同步更新。
- Debug x64、Release x64 构建通过；ProductVersion 为 `0.1.0-alpha.7`，预发布/稳定版临时发布验证均包含 `PlayerBar.xbf` 和 `NowPlayingPage.xbf`，稳定版不包含水印 XBF。
- 使用 4 秒 PCM WAV 做 UI Automation 验证：播放栏显示 `Test Track`；播放后当前时间推进到 `0:01` 并暂停；音量滑块设为 35%；进度跳到 `0:02`；随机、单曲循环和静音分别写入 `shuffle=true`、`repeatMode=One`、`isMuted=true`。
- 正在播放页激活时显示 `Test Track`、`test.wav`、`WAV` 和“已暂停”，音乐库页已卸载，播放栏仍保持挂载；返回音乐库后正在播放页已卸载。

### 18.21 拆分 LibraryPage（0.1.0-alpha.8）

- 新增 `Views/LibraryPage.xaml(.cs)`，将音乐库页从 `MainWindow` 拆为独立 `UserControl`。
- `MainWindow` 通过 `LibraryPage.SetItemsSource(ViewModel.FilteredTracks)` 提供列表数据，并订阅搜索、播放全部、曲目选择、移除、清空确认、打开文件和打开文件夹事件。
- 音乐库页自己维护概览、歌曲计数、列表/空状态/搜索无结果状态、紧凑高度 Padding 和清空确认对话框。
- 共享 `TrackListItemStyle` 移入 `Resources/ControlStyles.xaml`。
- `Package-Portable.ps1` 增加 `Views\LibraryPage.xbf` 校验。
- 项目版本推进为 `0.1.0-alpha.8`，关于页回退文本、README、HANDBOOK 与编译信息版本同步更新。
- Debug x64、Release x64 构建通过；ProductVersion 为 `0.1.0-alpha.8`，预发布/稳定版临时发布验证均包含 `Views\LibraryPage.xbf`，稳定版不包含水印 XBF。
- 使用两首 WAV 曲目做 UI Automation 验证：概览显示 2 首、列表 2 项；搜索 `Beta` 后显示找到 1 首且列表过滤为 1 项；清空搜索后恢复 2 首；点击播放全部后进度推进到 `0:01`；选择第二首后播放栏标题更新为 `Beta Tone`。
- 移除 `Beta Tone` 后队列计数为 1、概览显示 1 首；确认清空后队列计数为 0 并显示空状态和打开文件入口；进入设置后音乐库页卸载，返回音乐库后重新挂载；关于页显示 `版本 0.1.0-alpha.8 · 早期开发阶段`。

### 18.22 独立播放引擎与后端抽象（0.1.0-alpha.9）

- 新增纯 C# `MPlayer.Engine.csproj`（`net11.0`，x64），不引用 WinUI、WinRT 或 App 服务。
- 引擎项目包含 `PlaybackEngine`、`IPlaybackBackend`、`PlaybackBackendState`、`PlaybackSelectionResult`、`RepeatMode` 和 `TrackData`。
- 将队列、当前曲目、随机历史、循环模式、异步加载版本、待定位/待自动播放、媒体结束处理、播放状态与进度逻辑迁入 `PlaybackEngine`。
- `PlayerViewModel` 仍在 App 层负责音乐库、封面、主题/透明/强调色、偏好与双文件持久化，通过引擎事件更新 UI。
- `PlaybackService` 改为实现 `IPlaybackBackend` 的 Windows `MediaPlayer`/SMTC 适配器，并通过 `DispatcherQueue` 将平台事件派发回 UI 线程。
- `MPlayer.sln` 加入 Engine 项目，`MPlayer.App.csproj` 增加项目引用；打包脚本校验 `MPlayer.Engine.dll`。
- 项目版本推进为 `0.1.0-alpha.9`，编译 `ProductVersion`、关于页、README、HANDBOOK 和 Engine 项目版本同步更新。
- Debug x64、Release x64 构建通过；预发布/稳定版临时发布验证均包含 `MPlayer.Engine.dll`，稳定版不包含水印 XBF。
- 使用双曲目 2 秒 WAV 轨迹采样确认循环切歌顺序为 `Alpha → Beta → Alpha → Beta`，日志中的媒体打开/结束顺序一致；4 秒 WAV 验证暂停后时间和 `positionSeconds` 保持一致。
- UI Automation 验证切歌、自动续播、进度、音量、随机、单曲循环、静音、配置持久化、页面卸载与关于页 `版本 0.1.0-alpha.9 · 早期开发阶段`。

---

## 19. 已知限制与技术债

### 19.1 功能限制

- 不解析歌手、专辑、年份、歌词、曲目编号。
- 标题来自文件名，不来自标签。
- 不读取同目录 `cover.jpg/folder.jpg`。
- 已启用应用级封面缓存，但尚未在移除歌曲/清空音乐库时清理缓存，也未实现启动孤儿扫描或源文件修改时间失效。
- 封面缓存保存原始缩略图字节且文件名无扩展名，不保证所有系统缩略图提供程序返回相同图片格式。
- 不保证所有 FLAC/OGG/M4A 文件的内嵌封面都能被系统缩略图提供程序识别。
- 非当前且未打开过的曲目时长显示 `--:--`。
- 不支持无间隙播放、淡入淡出、交叉淡化、均衡器、播放速度。
- 不支持 CUE、APE、DSF、WMA 等格式。
- 不支持歌词页、专辑页、艺术家页。
- 不支持手动拖拽重排队列。
- 不支持托盘、关闭到托盘、全局快捷键。
- 不支持文件关联和命令行打开文件。
- 不支持单实例激活。
- 没有安装包、代码签名、自动更新。
- 没有应用自定义 `.ico`，可执行文件仍使用默认 WinUI/系统图标外观。
- 水印当前为固定 `testing` 文本和固定参数，尚未提供配置入口或开关。
- “主题色”的 36 个预设色是 Windows build 26300 设置页的静态快照，不会随未来 Windows 版本新增预设自动扩展；手动覆盖只作用于 MPlayer，不修改 Windows 系统强调色。
- “透明效果”开关只控制 MPlayer 自身 Mica/纯色背景，不能绕过 Windows 系统“透明效果”关闭状态。
- 音量滚轮步长已持久化到 `autoexec.json` 并预留 ViewModel 接口，但当前尚无设置 UI，需要手动编辑配置或等待后续设置页。

### 19.2 播放边界

- 冷门或不完整文件可能触发 `MediaFailed`，当前不会自动跳到下一首。
- `MediaFailed` 后不会主动清空 Source。
- 系统媒体控制的播放/暂停由 `MediaPlayer` 默认处理，上一首/下一首由自定义命令管理器处理，尚未覆盖全部 SMTC 命令行为。
- 系统媒体封面未单独上传，只设置标题、艺术家和“专辑=格式”。

### 19.3 数据结构边界

- `userdata/playlists/library.json`、`cache/playback-states.json` 与 `userdata/config/autoexec.json` 均无显式 schema version。
- 特殊添加顺序下可能因 Root 不同出现重复曲目。
- `LibraryService.SaveState()` 本身不捕获所有 I/O 异常；虽然数据目录会先做可写探测，磁盘写失败仍可能向上抛出。
- 清空后所有 RootId 和曲目 ID 会重新生成。
- 不兼容旧版根目录布局；根目录残留的旧文件不会被读取、迁移或删除。
- 封面缓存文件与 TrackID 绑定；移除曲目、清空音乐库或在同一路径替换内嵌封面后，旧缓存当前可能继续保留/命中。

### 19.4 封面边界

- 启动阶段不调用 Windows 音乐缩略图提供程序；新导入或用户主动选择时缓存未命中才依赖 Shell。
- 已持久化 `cache/covers/<TrackID>` 原始缩略图字节，跨重启复用。
- 启动时未缓存的曲目保持回退图标，直到用户主动选择/切歌或重新导入触发按需 Shell 提取。
- 以 384 像素宽解码并保存在内存。
- 大音乐库会同时长期持有全部成功读取的封面 `BitmapImage`，内存占用随曲库增长。
- 当前没有列表虚拟化感知的“仅可见项读取”策略。
- 当前不做封面缓存清理、孤儿扫描或源文件修改时间失效。

### 19.5 代码结构边界

- 所有页面、正在播放页、底部播放栏和水印已拆为独立控件；`MainWindow.xaml.cs` 仍集中承担选择器、拖放、响应式布局、主题/透明/强调色应用、页面导航和转场等窗口级编排。
- 播放队列与状态机已位于纯 C# `MPlayer.Engine`；Windows `MediaPlayer` 仅通过 `IPlaybackBackend` 适配器接入。`PlayerViewModel` 仍同时协调音乐库、封面、主题和持久化，后续可继续拆分。
- ViewModel 不使用 `INotifyPropertyChanged`，UI 通过集中事件手动同步。
- 无自动化单元测试或集成测试工程。
- 初始焦点曾出现落在 NavigationView 折叠按钮并显示焦点框的问题；当前保留 `InitialFocusSink` 及延迟聚焦逻辑，但该方案依赖 WinUI 内部焦点时序，换控件版本后应重新验证。
- `LibraryChanged` 和 `StateChanged` 可能在同一操作中触发多次 UI 更新；当前曲库规模下可接受。
- 当前 .NET 11 + Windows App SDK 2.7.2 的 unpackaged `Publish` 会遗漏项目生成的 `*.xbf` 与 `MPlayer.pri`；必须保留 `CopyWinUIResourcesToPublish` 目标按相对目录补齐，并在发布后重新验证页面/资源 XBF 与启动。

### 19.6 发布边界

- 只发布 x64。
- 非 MSIX 应用，不具备包身份。
- 依赖本机 .NET 运行时与 WebView2Loader 等传递产物；虽然不使用 WebView，但 Windows App SDK 依赖仍存在。

---

## 20. 设计决策记录

### D-001：纯 WinUI 3，而不是 WebView 混合前端

结论：

- 当前版本完全移除 Web 前端和消息桥。
- 使用原生 WinUI 控件和 C#。

原因：

- 更符合 Windows 11 原生观感。
- 直接使用 Mica、主题、强调色、键盘和无障碍体系。
- 减少 WebView 状态同步、虚拟域名和浏览器生命周期复杂度。
- 可直接使用原生 `MediaPlayer` 和 SMTC。

### D-002：使用 MediaPlayer 作为唯一播放引擎

结论：

- 不使用 HTMLAudioElement。
- 不使用 NAudio 等第三方播放库。

原因：

- 与 Windows 11 系统媒体体验一致。
- 无需额外依赖。
- 支持常见本地格式和系统媒体控件。

### D-003：音乐库用目录引用，不复制文件

原因：

- 避免占用双倍磁盘。
- 文件移动后允许启动时自动清理。
- 用户能预期“移除/清空”不会删除原文件。

### D-004：封面使用应用级磁盘缓存

结论：

- `v0.1.0-alpha.2` 及更早版本曾采用“不缓存封面、只在会话内存保留”的规则。
- `v0.1.0-alpha.3` 起在 `cache/covers/` 持久化封面，文件名为曲目 TrackID，保存系统缩略图原始字节，不二次转码。
- 读取并发上限、`_coverLoads` 去重、触发时机和缓存未命中时的系统缩略图流程保持不变。
- 缓存清理、启动孤儿扫描和源文件修改时间失效暂缓到后续工作。

原因：

- `0.1.0-alpha.3` 的产品决策要求通过持久化封面减少重复系统缩略图请求并加快后续初始化。
- 以 TrackID 直接索引、保存原始字节可以避免引入额外图像编码依赖或改变现有封面读取流程。

### D-005：封面通过系统音乐缩略图读取

原因：

- 无需引入尚未采用的 TagLibSharp 包。
- 与 Windows Shell 的音乐封面解析保持一致。
- 用 `ThumbnailType.Image` 区分真实图片与通用图标。

### D-006：控制图标使用官方 SymbolIcon

结论：

- 播放、暂停、上一首、下一首、随机、循环、音量、静音使用 `SymbolIcon`。

原因：

- 与 Windows 11 原生 Fluent 字形一致。
- 字形尺寸和光学校准由系统处理。
- 手写路径图标被部分测试用户评价为简陋且存在裁切风险。

### D-007：搜索框保持标准 AutoSuggestBox

结论：

- 当前搜索框是 WinUI 默认 `AutoSuggestBox`。

原因：

- 曾实现自定义胶囊、浅填充、自绘强调线和 Windows 设置式底边强调线。
- 多次视觉迭代后，最终选择回退到自定义之前的版本。
- 因此当前设计规范恢复为默认 `AutoSuggestBox`。

### D-008：外观设置迁入“设置 → 外观”并使用显式选项

原因：

- 原侧栏单按钮循环无法同时容纳透明效果和手动主题色。
- “选择模式”下拉框明确列出“跟随系统 / 深色 / 浅色”，并持久化跨启动一致。
- “设置”作为主层级选项卡，外观和关于作为其子页，层级结构更接近 Windows 设置。

### D-009：重启后暂停而不是自动续播

原因：

- 避免启动即发声。
- 对桌面应用更可预期。

### D-010：非打包、自包含 Windows App SDK

原因：

- 开发调试简单。
- 不受 MSIX 打包路径和文件访问能力限制。
- Windows App SDK 运行时可随目录部署。

### D-011：源代码的原创部分采用 Apache-2.0，第三方组件保持独立许可

结论：

- MPlayer 源代码的原创部分采用 `Apache-2.0`。
- Windows App SDK、WinUI、Windows ML Runtime、WebView2 等继续适用各自许可证。
- 发布包不能整体声称“仅受 Apache-2.0 约束”。

原因：

- Microsoft Windows App SDK NuGet 二进制带有微软自身的可分发代码条款。
- Apache-2.0 不要求把微软二进制重新许可为 Apache-2.0，兼容性明显优于 GPL-2.0-only。
- 项目需要清晰区分原创代码许可证与第三方组件许可证。

### D-012：设置作为主层级，外观与关于作为其子页

结论：

- 侧栏底部只保留“设置”入口。
- 模式、透明效果、主题色、关于、GitHub 外链和开放源代码许可统一从“设置”及其子页进入。
- 主选项卡使用纵向上滑；设置 → 外观/关于、关于 → 许可使用向左滑入；返回使用向右滑入。

原因：

- 原单按钮“外观”循环无法承载透明效果和手动主题色。
- 层级更接近 Windows 设置，退出路径也明确。
- 主页面与子页面使用不同滑动方向，能表达层级关系。

### D-013：外观设置显式化并允许手动接管强调色

结论：

- “选择模式”直接列出“跟随系统 / 深色 / 浅色”。
- “透明效果”由 Windows `AdvancedEffectsEnabled` 门控，控制 MPlayer 的 Mica 与纯色背景切换。
- “主题色”提供系统跟随和 36 个 Windows 11 预设颜色，选择后覆盖 MPlayer 进程内强调色画刷。
- 右下角 `StatusInfoBar` 固定使用不透明主题背景，不使用 WinUI 默认半透明 Informational 画刷。

原因：

- 要求与 Windows 原生应用外观体系保持一致。
- 手动主题色必须同时影响按钮、导航指示、开关和滑块，原地更新活跃主题画刷最直接。
- 提示框位于内容之上，半透明背景会与页面文字和颜色叠加，降低可读性。

### D-014：以 Windows 设置实测曲线作为强制动效基线

结论：

- 纵向主页面：`140 DIP / 350ms`；横向子页：`160 DIP / 400ms`；许可右栏：`20 DIP / 350ms`。
- 统一使用 `ExponentialEase/EaseOut`、`Exponent=10`。
- 进入内容保持全不透明、无固定起始延迟，切出页面立即停止 Storyboard 并卸载。

原因：

- 2026-12-24 对本机 Windows 11 build 26300 设置页逐帧采样拟合得到该曲线。
- 旧 `40 DIP`、`280/220ms`、`180ms` 淡入、`CubicEase` 与 `100ms` 延迟会导致节奏偏慢或重复进入跳动。
- 详细规则见 7.13 页面与许可内容转场，任何调整必须重新采样验证。

### D-015：应用数据目录分离为 `cache` 与 `userdata`

结论：

- `cache/` 固定存放日志、播放状态缓存与封面缓存。
- `userdata/config/` 固定存放用户偏好 `autoexec.json`。
- `userdata/playlists/` 固定存放音乐库及未来歌单数据，当前为 `library.json`。
- 原 `playback-state.json` 拆分为 `cache/playback-states.json`（曲目与位置）和 `userdata/config/autoexec.json`（用户设置）。
- 首次启动自动创建目录和默认文件，缺失时静默重建；`0.1.0-alpha.4` 起不再兼容旧版根目录布局。

原因：

- 缓存可以被清理或重建，而用户偏好和音乐库属于需要保留的用户数据，两者生命周期不同。
- 每个文件职责固定，避免缓存与用户设置相互污染，也为后续 `config` 和 `playlists` 扩展留出边界。

### D-016：音量滚轮步长先落盘并预留接口，设置 UI 延后

结论：

- `autoexec.json` 增加 `volumeWheelStepPercent`，默认 `2`，表示每次滚轮档位调整的音量百分比。
- `PlayerViewModel` 提供 `VolumeWheelStepPercent` 属性和 `SetVolumeWheelStepPercent(double)`，负责规范化并立即持久化。
- 当前不新增设置 UI；后续设置页直接调用现有接口即可，不需要改动滚轮事件或配置文件结构。
- 技术范围暂定 `0`～`100`，其中 `0` 表示禁用滚轮调节；最终 UI 范围可在接入设置页时再收窄。

原因：

- 尚未确定设置 UI 的布局和输入形式，先固定数据契约和业务入口可避免后续返工。
- 配置属于用户偏好，应放入 `userdata/config/autoexec.json`，与缓存播放状态分离。

### D-017：启动阶段只读封面缓存，Shell 回退按需触发

结论：

- 音乐库启动恢复时，`QueueCoverLoads`、初始 `SelectTrackAsync` 和 `MediaOpened` 均以 `allowShellFallback=false` 执行，只读取 `cache/covers/`。
- 新导入曲目，以及用户主动选择/切歌/执行上一首下一首时，缓存未命中仍按原流程调用 Windows Shell 缩略图提供程序并写入缓存。
- 原有 3 路并发、`_coverLoads` 去重、384 像素解码和 `ThumbnailType.Image` 判断保持不变。

原因：

- 有曲库实测表明，主窗口出现后为无缓存曲目批量调用 `GetThumbnailAsync` 会使 Windows 桌面所有图标闪烁一次；只跳过 Shell 缩略图即可消除。
- 无缓存曲目多数没有可用封面，启动阶段无需每次重复请求 Shell；把 Shell 回退留在明确的导入或用户选择时机，可消除启动闪烁并保留封面功能。

### D-018：静音按钮仅切换字形，无按压视觉反馈

结论：

- `MuteButton` 使用专用 `VolumeIconButtonStyle`，模板只保留 `ContentPresenter`，不定义视觉状态、背景过渡、按压缩放或位移动画。
- 单击只切换 `VolumeSymbolIcon` 的 `Volume` / `Mute` 字形，不改变背景、边框、前景、图标尺寸或其他界面元素。
- 滚轮音量调节仍通过 `MuteButton.PointerWheelChanged` 和 `VolumeSlider.PointerWheelChanged` 工作。

原因：

- 静音点击只改变字形，可避免任何按钮按下缩放或背景/画面变化。
- 自定义无状态模板可确保按钮视觉只由字形切换决定，同时保留按钮的点击、滚轮和自动化行为。

### D-019：0.1.0-alpha.4 移除旧版根目录迁移兼容

结论：

- 删除 `AppDataMigration` 服务及其在 `App.OnLaunched` 中的调用。
- 运行时只读写 `cache/` 与 `userdata/` 新结构，不读取、迁移或删除根目录残留的 `library.json`、`playback-state.json`、`mplayer.log`。
- 新结构文件缺失时继续由对应服务创建默认内容。

原因：

- alpha.3 已建立并发布结构化数据布局，迁移层只用于 alpha.2 的一次性升级，继续保留会增加无效分支和长期维护成本。
- alpha.4 以当前结构为唯一运行时格式；旧版用户需先使用 alpha.3 迁移或手动将数据放入新结构。

### D-020：统一代码风格并按单一类型拆分模型

结论：

- 根目录 `.editorconfig` 作为 C# 和通用文本的格式与命名基线。
- 模型目录按一个文件一个主要类型组织；纯曲目数据、持久化模型和共享枚举不再与无关类型混放。
- 私有静态字段统一使用 `_camelCase`，常量与公开成员继续使用 PascalCase。
- 该整理不改变运行时行为、JSON 字段和用户界面。

原因：

- 统一规则可以让新增代码、页面拆分和后续重构保持一致的格式与命名。
- 单类型文件能明确职责边界，降低大型模型文件的阅读和合并成本。
- 将曲目、枚举和持久化数据保持为独立类型，为后续独立播放引擎及底层后端替换保留清晰边界。

### D-021：独立纯 C# 播放引擎与可替换后端

结论：

- `MPlayer.Engine.csproj` 独立承载队列、循环/随机、加载竞态和播放状态机，目标框架为 `net11.0`。
- App 通过 `IPlaybackBackend` 接入 Windows 后端；`PlaybackService` 是当前 `MediaPlayer`/SMTC 适配器。
- `PlaybackEngine` 不引用 WinUI、WinRT、App 服务、持久化或窗口类型。
- `PlayerViewModel` 保留音乐库、封面、主题/偏好和持久化协调，并订阅引擎事件更新 UI。

原因：

- 纯 C# 引擎可以独立测试并减少 UI 与播放状态机的耦合。
- 统一后端契约允许后续用 C++/FFmpeg 实现替换 Windows `MediaPlayer` 适配器，而不改动页面与上层持久化流程。
- 先建立稳定接口和状态机，再逐步拆出其他 ViewModel 职责，可以控制重构风险。

---

## 21. 演进历史

### 阶段一：WebView2 + HTML 播放器

- 初版用 WinUI 3 壳承载 WebView2。
- Web 侧使用 `HTMLAudioElement`。
- 本地目录通过虚拟域名映射。
- 使用 JSON WebMessage 桥。
- 功能包括队列、搜索、播放模式、状态恢复。

### 阶段二：界面风格演进

依次尝试过：

1. 深色青蓝现代面板。
2. Groove Music 风格：
   - 左侧导航。
   - 渐变色头图。
   - 底部播放栏。
3. WinUI 3 / Windows 11 Fluent 风格：
   - 中性 Mica 表面。
   - 原生色板。
   - 更简洁的布局。
4. 纯 WinUI 3：
   - 删除 HTML/CSS/JS。
   - 删除 WebMessage 桥。
   - 删除虚拟域名映射。
   - 使用原生 XAML 和 `MediaPlayer`。

### 阶段三：纯 WinUI 核心化

完成：

- `NavigationView`。
- `ListView`。
- `MediaPlayer`。
- `StateService`。
- Mica。
- 自定义标题栏。
- SMTC。
- 拖放。
- 响应式布局。

### 阶段四：控制图标迭代

迭代顺序：

1. `FontIcon` 字符字形。
2. 手写 `PathIcon`，出现视口裁切。
3. `Viewbox + Canvas + Path`，仍被认为简陋。
4. 最终改为官方 `SymbolIcon`。

最终规范见 7.7。

### 阶段五：封面

实现：

- Windows 音乐缩略图即时读取。
- 3 路并发。
- 只保留内存（`v0.1.0-alpha.3` 起改为 `cache/covers/<TrackID>` 持久化）。
- 列表、底部栏、正在播放页统一显示。

### 阶段六：搜索框试验与回退

依次发生：

1. 自定义胶囊搜索框。
2. 尝试复刻 Windows 设置“搜索设置”底部强调线。
3. 回退到胶囊内缩强调线。
4. 最终回退到标准 `AutoSuggestBox`。

### 阶段七：水印与 GitHub 外链

实现：

- 新增独立 `WatermarkOverlay` 控件，在完整界面上叠加 45° 排列的半透明 `testing` 水印。
- 水印样式、尺寸响应和重复排布均封装在 `Controls/`，`MainWindow` 仅挂载控件。
- 水印由 `Version` 的预发布后缀通过 `EnableWatermark` / `WATERMARK_ENABLED` 自动控制，并支持命令行覆盖；正式版本不编译也不包含水印控件。
- 关于页在“开放源代码许可”下新增“在 Github 上查看”入口。
- 点击入口后通过 `Launcher.LaunchUriAsync` 用默认浏览器打开项目 GitHub 仓库，URL 不显示在界面中。

### 阶段八：自包含便携分发与发布修复

实现：

- 添加 `scripts/Package-Portable.ps1`，生成自包含 win-x64 便携 ZIP、发布目录和 SHA-256 校验文件。
- 为自包含发布补充 .NET Runtime 11.0.1 MIT 许可证与第三方声明，许可页扩展为 17 项，第三方原始文本扩展为 14 份。
- 修复 unpackaged `Publish` 遗漏 `App.xbf`、`MainWindow.xbf`、`Controls\WatermarkOverlay.xbf` 和 `MPlayer.pri` 的问题；通过 `CopyWinUIResourcesToPublish` 统一补齐并在打包脚本中校验。
- 验证 ZIP 解压后能实际创建 `MPlayer` 主窗口、保持响应，且应用事件日志无新增崩溃。

### 阶段九：v0.1.0-alpha.2 界面与外观体系完善

实现：

- 播放/暂停圆按钮改用 `SymbolThemeFontFamily` 的实心白色字形 `F5B0/F8AE`，字号 16 并横向缩放 0.94，其余控制图标保持 `SymbolIcon`。
- 以本机 Windows 11 设置逐帧采样结果为基线重做页面转场：纵向 140 DIP/350ms、横向 160 DIP/400ms、许可右栏 20 DIP/350ms、`ExponentialEase EaseOut Exponent=10`、全不透明进入且无固定延迟。
- 页面切出立即停止 Storyboard、复位并只保留前台页面在 `PageHost.Children`；动画完成显式 `Stop()`，消除重复进入的 `HoldEnd` 跳动。
- 新增“设置”主选项卡及独立“外观”“关于”子页，移除侧栏“外观”循环按钮与“关于”按钮。
- 外观页新增模式选择、系统透明效果门控的 Mica/纯色切换，以及跟随系统 + 36 个 Windows 11 预设主题色。
- 手动主题色通过更新活跃主题强调色画刷实时作用于全界面，并持久化 `themeMode`、`transparencyEnabled`、`accentColorHex`。
- `StatusInfoBar` Informational 背景改为不透明主题底色，修复右下角弹窗透出页面内容的问题。
- 版本确立为 `0.1.0-alpha.2`，关于页与文档同步；完成 Debug/Release x64 构建、自包含便携包 SHA-256 校验及解压启动验证。
- 仓库文本统一为 UTF-8（无 BOM）+ LF，`.gitattributes` 强制 `eol=lf`，`MPlayer.sln` 移除 BOM，打包脚本生成的 `.sha256` 固定使用 LF，并重算 14 份第三方许可校验值。

### 阶段十：v0.1.0-alpha.3 应用数据与封面缓存

实现：

- 版本推进为 `0.1.0-alpha.3`，继续按预发布规则启用 `testing` 水印。
- 应用数据目录重构为 `cache/` 与 `userdata/`：日志、播放状态缓存、封面缓存位于 `cache/`；偏好配置与音乐库位于 `userdata/`。
- 原 `playback-state.json` 拆分为 `cache/playback-states.json` 与 `userdata/config/autoexec.json`；`library.json` 移至 `userdata/playlists/`，`mplayer.log` 移至 `cache/`。
- 新增首次启动目录树与默认文件创建、缺失文件/目录静默重建，以及旧版根目录文件的一次性迁移。
- 新增 `cache/covers/<TrackID>` 封面缓存，保存系统缩略图原始字节并保留 3 路并发与原缩略图读取流程；正缓存由导入/主动选择流程写入，启动阶段只读已有缓存，重启后优先命中。
- 修复有曲库启动时桌面图标闪烁：启动阶段只读封面缓存，不调用 Shell `GetThumbnailAsync`；Shell 回退收敛到新导入或用户主动选择曲目。
- 封面缓存的移除/清空清理、孤儿扫描和源文件修改时间失效暂缓到后续版本。
- 音量滚轮步长接入 `autoexec.json` 的 `volumeWheelStepPercent` 与 `PlayerViewModel.SetVolumeWheelStepPercent(double)`，当前不提供设置 UI，后续直接接入设置页。
- 静音按钮使用无视觉状态模板，单击只切换 `Volume`/`Mute` 字形，不改变背景、边框、缩放或其他画面；滚轮音量调节保持不变。
- 同步更新 `HANDBOOK.md`、`README.md`、Debug/Release 构建、便携包与解压启动验证。

### 阶段十一：v0.1.0-alpha.4 移除旧版数据迁移兼容

实现：

- 版本推进为 `0.1.0-alpha.4`，继续按预发布规则启用 `testing` 水印。
- 删除 `src/MPlayer.App/Services/AppDataMigration.cs` 及 `App.OnLaunched` 中的旧数据迁移调用。
- 运行时只使用 `cache/` 与 `userdata/` 新布局；根目录残留的旧版 `library.json`、`playback-state.json`、`mplayer.log` 不再被读取或迁移。
- 新结构文件缺失时继续静默创建默认内容。
- 同步更新 `README.md`、`HANDBOOK.md` 与本地文档。

### 阶段十二：v0.1.0-alpha.4 代码规范化与模型拆分

实现：

- 根目录新增 `.editorconfig`，统一 C# 命名、命名空间、括号、using 排序和文本格式。
- 原先混合多个类型的 `LibraryModels.cs`、`AppPlaybackState.cs` 和 `AccentColorOption.cs` 拆为单类型文件。
- 窗口、持久化、许可和日志等类中的私有静态字段统一为 `_camelCase`。
- 源码结构、模型职责与验证记录同步到本手册；不改变用户可见行为和数据格式。

### 阶段十三：v0.1.0-alpha.5 拆分关于与许可页面

实现：

- 新增 `Views/AboutPage.xaml(.cs)` 和 `Views/LicensesPage.xaml(.cs)`，将关于页和许可页从 `MainWindow` 拆为独立 `UserControl`。
- 关于页接管版本显示、GitHub 外链和导航事件；许可页接管 17 个文档的列表、加载、裁剪与内容转场。
- 将共享 `IconButtonStyle` 提取到 `Resources/ControlStyles.xaml`，由应用级资源统一加载。
- 扩展 unpackaged 发布 XBF 复制规则和打包校验，覆盖新增的 `Resources/`、`Views/` 产物，同时保持稳定版不携带水印 XBF。
- 完成 Debug/Release 构建、预发布/稳定版发布目录检查及关于/许可页 UI Automation 验证。

### 阶段十四：v0.1.0-alpha.6 拆分设置与外观页面

实现：

- 版本推进为 `0.1.0-alpha.6`，同步编译信息版本、关于页回退文本、README 与 HANDBOOK。
- 新增 `Views/SettingsPage.xaml(.cs)` 和 `Views/AppearancePage.xaml(.cs)`，将设置主页和外观页从 `MainWindow` 拆为独立 `UserControl`。
- 设置页接管外观/关于导航请求；外观页接管模式、透明状态、36 个主题色选项、选择环和系统色块展示。
- 实际主题、Mica、强调色资源和标题栏应用继续由 `MainWindow` 统一执行，通过页面事件和状态更新方法连接。
- 将 `ColorSwatchButtonStyle` 移入共享控件样式资源，并扩展打包校验覆盖新增页面 XBF。
- 完成 Debug/Release 构建、预发布/稳定版发布目录检查及设置/外观页 UI Automation 验证。

### 阶段十五：v0.1.0-alpha.7 拆分正在播放页与底部播放栏

实现：

- 版本推进为 `0.1.0-alpha.7`，同步项目版本、关于页回退文本、README 与 HANDBOOK。
- 新增 `Views/NowPlayingPage.xaml(.cs)` 和 `Controls/PlayerBar.xaml(.cs)`，将正在播放页和播放栏从 `MainWindow` 拆出。
- `PlayerBar` 接管播放控制、进度/音量滑块、静音按钮和鼠标滚轮音量计算，通过事件请求主窗口调用 ViewModel；`NowPlayingPage` 接管曲目详情和紧凑高度布局。
- `TrackItem` 增加首字母属性，移除 `MainWindow` 对播放栏和正在播放页控件的直接操作。
- 将 `VolumeIconButtonStyle`、`IconToggleButtonStyle`、`SmallIconButtonStyle` 移入共享控件样式，并扩展打包校验覆盖 `PlayerBar` 和 `NowPlayingPage` XBF。
- 完成 Debug/Release 构建、预发布/稳定版发布目录检查，以及带 4 秒 WAV 的播放/暂停、进度、音量、随机、循环、静音和页面卸载 UI Automation 验证。

### 阶段十六：v0.1.0-alpha.8 拆分音乐库页面

实现：

- 版本推进为 `0.1.0-alpha.8`，同步项目版本、关于页回退文本、README 与 HANDBOOK。
- 新增 `Views/LibraryPage.xaml(.cs)`，将搜索、概览、歌曲列表、空状态和清空确认从 `MainWindow` 拆为独立 `UserControl`。
- `MainWindow` 改为提供 `FilteredTracks` 数据源并协调搜索、播放、选择、移除、清空和文件/文件夹打开事件。
- 将 `TrackListItemStyle` 移入共享控件样式，并扩展打包校验覆盖 `Views\LibraryPage.xbf`。
- 完成 Debug/Release 构建、预发布/稳定版发布目录检查，以及双曲目搜索、播放、选择、移除、清空和页面卸载 UI Automation 验证。

### 阶段十七：v0.1.0-alpha.9 独立播放引擎项目

实现：

- 版本推进为 `0.1.0-alpha.9`，同步 App、Engine 项目版本、关于页、README 与 HANDBOOK。
- 新建纯 C# `MPlayer.Engine` 项目和 `IPlaybackBackend` 抽象，迁入 `TrackData`、`RepeatMode`、队列与播放状态机。
- `PlaybackService` 重构为 Windows 后端适配器，保留 `MediaPlayer`、SMTC 与日志，并将事件派发回 UI 线程。
- `PlayerViewModel` 的播放控制、队列、随机、循环、定位与播放进度改为委托 `PlaybackEngine`；保留音乐库、封面、外观和持久化。
- 完成 Debug/Release 构建、预发布/稳定版发布目录检查、自动续播轨迹和暂停持久化 UI Automation 验证。

---

## 22. 常见问题

### Q1：为什么 Release 目录里有 `WebView2Loader.dll`？

它来自 Windows App SDK / WinUI 的传递依赖。项目没有 WebView 源码、WebMessage 桥，也没有 WebView2 显式 PackageReference；当前应用运行不依赖 Web 页面。

### Q2：为什么重启后歌曲是暂停的？

这是有意设计。应用恢复当前曲目、进度和音量，但不会启动时自动发声。

### Q3：为什么列表里很多时长是 `--:--`？

当前不解析标签时长，也不预扫描全部音频时长；只有曲目被 `MediaPlayer` 打开后才获得 `NaturalDuration`。

### Q4：为什么有歌曲没有封面？

可能原因：

- 文件没有内嵌封面。
- 系统缩略图提供程序不支持该标签布局。
- 返回的是 `ThumbnailType.Icon`，被主动忽略。
- 文件损坏或不可读。

此时使用音乐图标或首字母回退，不影响播放。

### Q5：封面会在哪里缓存？

位于应用数据目录下的 `cache/covers/<TrackID>`。缓存保存系统缩略图返回的原始字节，不转码、不附加扩展名；当前版本不会在移除歌曲或清空音乐库时删除对应缓存。

### Q6：移除或清空会删除音乐吗？

不会。只修改 `userdata/playlists/library.json` 和内存集合。当前版本也不会删除 `cache/covers/` 中的封面缓存文件。

### Q7：为什么歌曲启动后自动消失？

`Restore()` 会检查根目录和文件是否存在；源文件被移动、重命名或删除时会从音乐库移除。

### Q8：为什么同一首歌可能出现两次？

去重基于 `RootId + RelativePath`。如果同一首文件分别通过不同层级的 Root 添加，例如先单文件添加、再更高层父目录递归添加，可能生成不同 Root 和不同 ID。

### Q9：还原时出现 NU1900 或无法访问 NuGet 漏洞源怎么办？

构建时使用：

```powershell
/p:NuGetAudit=false
```

项目 `.csproj` 已设置 `<NuGetAudit>false</NuGetAudit>`。

### Q10：为什么窗口背景在 Windows 10 上可能与 Windows 11 不同？

项目使用 `MicaBackdrop`。Windows 11 提供完整 Mica；Windows 10 由 Windows App SDK 降级。最低目标版本并不等于完整视觉能力相同。

### Q11：如何把应用状态重置为空库？

关闭应用后，删除实际数据目录中的：

```text
cache\playback-states.json
cache\covers\
userdata\config\autoexec.json
userdata\playlists\library.json
```

需要彻底重置时可直接删除整个应用数据根目录（含 `cache` 与 `userdata`）。如果处于受限环境，数据目录可能在可执行文件旁的 `MPlayerData`，而不是 `%LocalAppData%\MPlayer`。`0.1.0-alpha.4` 起不再读取或迁移旧版根目录文件；从 alpha.2 升级时需先经过 alpha.3 迁移或手动放入新结构。

不要删除或移动源音乐文件来达到“重置应用”的目的。

### Q12：为什么在工具会话里有时数据写到了程序目录？

`AppPaths` 会先探测 `%LocalAppData%\MPlayer` 是否可写。受限会话或只读安装目录下，它会回退到可执行文件旁 `MPlayerData`，再回退到临时目录；选定的数据根目录下再创建 `cache` 与 `userdata` 子目录树。

### Q13：现在在哪里切换浅色、深色或跟随系统？

不再使用侧栏循环按钮。进入“设置 → 外观”，在“选择模式”下拉框中选择“跟随系统”、“深色”或“浅色”。同一页面还提供透明效果开关与 36 个 Windows 预设主题色。

### Q14：为什么搜索不会改变上一首/下一首顺序？

搜索只重建 `FilteredTracks`。上一首、下一首和随机算法都使用完整 `_tracks` 队列。

### Q15：为什么拖动进度条时会频繁写状态？

`cache/playback-states.json` 的实际写入经过 350ms 节流，不是每个滑块值都立即落盘。

### Q16：外观模式、透明效果和主题色在哪里设置？

进入侧栏“设置 → 外观”。模式下拉框顺序是“跟随系统 / 深色 / 浅色”，透明效果为开关，“主题色”提供“跟随系统”和 36 个 Windows 11 预设色。

### Q17：为什么“透明效果”开关会变灰并强制关闭？

因为 Windows 系统“透明效果”当前未启用。MPlayer 不会绕过系统设置，会回退到不透明纯色背景；系统重新启用后开关恢复可用。

### Q18：手动主题色会修改 Windows 系统强调色吗？

不会。它只在 MPlayer 进程内覆盖当前主题的强调色画刷并持久化；选择“跟随系统”会恢复 Windows 当前强调色。

### Q19：为什么页面切出后不是只隐藏，而是从 `PageHost.Children` 移除？

移除页面会释放布局、渲染、命中测试和无障碍树，只保留当前前台页面。切出时同时显式 `Stop()` 旧 Storyboard，避免 `HoldEnd` 影响下次进入；再次进入时再挂载并播放转场。

### Q20：为什么右下角信息提示框不再半透明？

WinUI `InfoBar` 默认 Informational 背景自带 alpha，和页面内容叠加后影响可读性。现在将 `InfoBarInformationalSeverityBackgroundBrush` 在控件局部覆盖为 `SolidBackgroundFillColorBase`，浅色/深色都使用不透明主题底色。

### Q21：为什么播放位置和外观设置放在两个文件？

播放位置和当前曲目属于可重建的会话缓存，放在 `cache/playback-states.json`；外观、主题色、音量、循环和随机等属于用户偏好，放在 `userdata/config/autoexec.json`。拆分后缓存可以被独立清理，而不会丢失用户配置或音乐库。

### Q22：移除歌曲会删除封面缓存吗？

当前版本不会。封面缓存的移除/清空清理已列为后续工作；现有行为只保证缓存按 TrackID 命中并可跨重启复用。

### Q23：现在如何修改音量滚轮每档调节的百分比？

当前尚未提供设置 UI。关闭应用后编辑 `userdata/config/autoexec.json`：

```json
"volumeWheelStepPercent": 5
```

重新启动后即按每档 5% 调整；默认值为 `2`，`0` 表示禁用滚轮调节，超出 `0`～`100` 的值会被归一化。后续设置页接入后将通过 `PlayerViewModel.SetVolumeWheelStepPercent(double)` 即时保存，无需手动编辑。

---

## 23. 后续路线建议

按收益和风险排序：

### 第一优先级：质量与结构

- 页面、正在播放页、播放栏与独立 `MPlayer.Engine` 已完成；下一步拆分 `PlayerViewModel` 中的音乐库 UI 状态、封面调度与外观协调职责。
- 为 `PlaybackEngine` 增加不依赖 WinUI 的自动化测试与假 `IPlaybackBackend`，覆盖队列、随机、循环、加载竞态和结束处理。
- 在 `IPlaybackBackend` 稳定后评估 C++/FFmpeg 后端适配器，不把 WinRT `MediaPlayer` 类型暴露给引擎。
- 为 `volumeWheelStepPercent` 接入设置 UI；当前配置字段和 `SetVolumeWheelStepPercent(double)` 接口已就绪。
- 为 `userdata/playlists/library.json`、`cache/playback-states.json` 和 `userdata/config/autoexec.json` 增加 schema version。
- 为封面缓存增加移除/清空清理、启动孤儿扫描和源文件修改时间失效策略。
- 为 `AccentColorPalette` 解析、状态持久化、透明效果门控及页面转场方向补充自动化测试/帧采样回归。
- 增加首次启动、空库、长标题、损坏文件、缺失文件测试矩阵。

### 第二优先级：元数据与封面

- 解析标题、艺术家、专辑、曲目编号和时长。
- 若需要更可靠的跨格式内嵌封面，再评估 TagLibSharp。
- 评估直接解析内嵌封面，替换按需 Shell 缩略图回退，避免导入或主动选择未缓存曲目时仍触发 Shell 刷新。
- 决定是否读取目录封面或 Windows Shell 缩略图回退。
- 大曲库场景改为仅加载可见项封面。
- 定期复核 Windows 设置主题色板，必要时更新 36 色静态快照。

### 第三优先级：桌面体验

- 文件关联与命令行启动参数。
- 单实例激活和已有窗口唤起。
- 托盘与关闭到托盘。
- 应用图标、安装包、签名和自动更新。
- 更完整的系统媒体控制。

### 第四优先级：播放器能力

- 播放队列重排。
- 最近播放、专辑、艺术家视图。
- 歌词。
- 播放速度。
- 无间隙播放或其他高级音频能力。

---

## 24. 许可证与第三方声明

### 24.1 许可证范围

MPlayer 使用两层许可范围：

```text
MPlayer 源代码的原创部分                   → Apache-2.0
Microsoft Windows App SDK / WinUI 等组件   → 各自原始许可证
```

根目录 `LICENSE` 是 Apache License 2.0 完整文本。仓库中的 C# 源码文件使用以下双行头：

```text
// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0
```

XAML、项目和 manifest 文件使用 XML 注释包裹相同两行文本。版权方统一为 `MRG0721`。

`NOTICE` 声明：

- MPlayer 源代码的原创部分适用 Apache-2.0 许可。
- 第三方组件不被重新许可为 Apache-2.0。
- 自包含便携版额外分发 .NET Runtime，其 MIT 许可证与第三方声明保存在 `THIRD-PARTY-NOTICES/`。
- 第三方清单所在位置。
- Microsoft 商标和不隶属/不背书声明。

### 24.2 第三方声明目录

```text
THIRD-PARTY-NOTICES/
├─ README.md
├─ SHA256SUMS.txt
├─ Microsoft.NETCore.App.Runtime.win-x64-11.0.1-LICENSE.txt
├─ Microsoft.NETCore.App.Runtime.win-x64-11.0.1-THIRD-PARTY-NOTICES.txt
├─ Microsoft.WindowsAppSDK-2.7.2-license.txt
├─ Microsoft.WindowsAppSDK-2.7.2-NOTICE.txt
├─ Microsoft.WindowsAppSDK.WinUI-2.7.2-NOTICE.txt
├─ Microsoft.WindowsAppSDK.ML-2.7.2-license.txt
├─ Microsoft.Windows.AI.MachineLearning-2.5.103-license.txt
├─ Microsoft.Windows.AI.MachineLearning-2.5.103-ThirdPartyNotices.txt
├─ Microsoft.Web.WebView2-1.0.3719.77-LICENSE.txt
├─ Microsoft.Web.WebView2-1.0.3719.77-NOTICE.txt
├─ Microsoft.Windows.SDK.BuildTools.MSIX-1.7.251221100-sdk_license.txt
├─ Microsoft.Windows.SDK.BuildTools.MSIX-1.7.251221100-NOTICE.txt
├─ System.Numerics.Tensors-9.0.0-LICENSE.txt
└─ System.Numerics.Tensors-9.0.0-THIRD-PARTY-NOTICES.txt
```

这些文件保留构建所用 NuGet 包缓存和自包含运行时包中的许可证与声明正文，并统一规范为 UTF-8 LF 换行，以保持跨平台贡献流程一致；与供应商原始副本相比仅可能换行符不同。当前目录包含 14 份许可/声明文本，`SHA256SUMS.txt` 记录仓库及发布包内 LF 副本的精确 SHA-256。

同样的文件同时作为 `EmbeddedResource` 编译进 `MPlayer.dll`，由 `LicenseRegistry` 加载。应用内“关于 → 开放源代码许可”页硬编码展示项目许可和全部第三方许可证/声明，因此不依赖 `THIRD-PARTY-NOTICES/` 外部目录是否被用户保留。

许可清单由 `LicenseRegistry.Documents` 数据驱动。新增一个内嵌文档的步骤：

1. 将原始许可证或声明文件加入 `THIRD-PARTY-NOTICES/`。
2. 更新 `SHA256SUMS.txt`。
3. 在 `LicenseRegistry.Documents` 中增加 `LicenseDocument`。
4. 确保 csproj 的 `EmbeddedResource` 包含该 `.txt` 文件。
5. 重新构建并确认资源名出现在 `MPlayer.dll` 清单中。

`Microsoft.Windows.SDK.BuildTools` 和 `Microsoft.Windows.SDK.NET.Ref` 包本身没有本地许可证文件，NuGet 元数据指向：

```text
https://aka.ms/WinSDKLicenseURL
```

该项已在 `THIRD-PARTY-NOTICES/README.md` 中说明。

### 24.3 构建输出自动携带

`MPlayer.App.csproj` 将以下内容复制到 Debug/Release 输出根目录：

```text
LICENSE
NOTICE
THIRD-PARTY-NOTICES/
```

因此分发整个输出目录时，会同时携带项目许可和第三方原始声明。

与此同时，`MPlayer.App.csproj` 将以下文件嵌入程序集：

```text
LICENSE
NOTICE
THIRD-PARTY-NOTICES/*.txt（不含 SHA256SUMS.txt）
```

所以即使只分发 `MPlayer.exe` 与 `MPlayer.dll`，应用内许可页仍能显示完整文本。

### 24.4 合规边界

- Apache-2.0 兼容性不等同于可以忽略微软许可证。
- 分发者仍需遵守 Microsoft Windows App SDK 第 3 条中关于可分发代码、最终用户条款、通知保留和赔偿等要求。
- 发布目录中的微软二进制不应被修改或删除版权与通知。
- 自包含便携发布同时分发 .NET Runtime，必须保留其 MIT 许可证与第三方声明。
- 不能使用 Microsoft 商标暗示官方认可。
- 不应再把当前 WinUI/Windows App SDK 组合声明为 `GPL-2.0-only`。
- 如果未来移除 Windows App SDK 并迁移到兼容技术栈，应重新审计许可证并更新本目录。

---

## 附录 A：当前有效入口与文件

核心修改入口：

| 需求 | 首选文件 |
|---|---|
| 改全局代码风格 | `.editorconfig` |
| 改 App 模型类型定义 | `src/MPlayer.App/Models/*.cs` |
| 改播放数据/循环模式 | `src/MPlayer.Engine/TrackData.cs`、`RepeatMode.cs` |
| 改主窗口壳层、导航、拖放或 InfoBar | `src/MPlayer.App/MainWindow.xaml(.cs)` |
| 改独立音乐库页、搜索、列表或空状态 | `src/MPlayer.App/Views/LibraryPage.xaml(.cs)` |
| 改独立正在播放页 | `src/MPlayer.App/Views/NowPlayingPage.xaml(.cs)` |
| 改底部播放栏、播放控件或滚轮事件 | `src/MPlayer.App/Controls/PlayerBar.xaml(.cs)` |
| 改独立设置页 | `src/MPlayer.App/Views/SettingsPage.xaml(.cs)` |
| 改独立外观页与选项状态 | `src/MPlayer.App/Views/AppearancePage.xaml(.cs)` |
| 改独立关于页与 GitHub 外链 | `src/MPlayer.App/Views/AboutPage.xaml(.cs)` |
| 改独立许可页与许可内容加载 | `src/MPlayer.App/Views/LicensesPage.xaml(.cs)` |
| 改共享控件样式 | `src/MPlayer.App/Resources/ControlStyles.xaml` |
| 改页面级转场 | `src/MPlayer.App/MainWindow.xaml.cs` 另见 7.13 页面与许可内容转场 |
| 改许可内容转场 | `src/MPlayer.App/Views/LicensesPage.xaml.cs` 另见 7.13 页面与许可内容转场 |
| 改主题色预设/颜色解析 | `src/MPlayer.App/Models/AccentColorPalette.cs` |
| 改外观模式/透明效果/强调色的应用 | `MainWindow.xaml(.cs)` + `Views/AppearancePage.xaml(.cs)` + `PlayerViewModel.cs` + `AppPreferences.cs` + `PreferencesService.cs` |
| 改右下角 InfoBar 样式 | `src/MPlayer.App/MainWindow.xaml` |
| 改水印叠加层 | `src/MPlayer.App/Controls/WatermarkOverlay.xaml(.cs)` |
| 改队列/播放状态机 | `src/MPlayer.Engine/PlaybackEngine.cs` |
| 改播放后端契约 | `src/MPlayer.Engine/IPlaybackBackend.cs` |
| 改 Windows MediaPlayer 封装 | `src/MPlayer.App/Services/PlaybackService.cs` |
| 改文件扫描/去重 | `src/MPlayer.App/Services/LibraryService.cs` |
| 改封面缓存 | `CoverCacheService.cs` + `PlayerViewModel.cs` + `AppPaths.cs` |
| 改播放状态字段 | `AppPlaybackState.cs` + `PlaybackStateService.cs` |
| 改用户偏好字段 | `AppPreferences.cs` + `PreferencesService.cs` |
| 改音量滚轮步长/接口 | `AppPreferences.cs` + `PreferencesService.cs` + `PlayerViewModel.cs` + `Controls/PlayerBar.xaml.cs` |
| 改列表项 | `TrackItem.cs` |
| 改数据目录策略 | `AppPaths.cs` |
| 改构建选项 | `MPlayer.sln`、`MPlayer.App.csproj`、`MPlayer.Engine.csproj` |
| 制作自包含便携 ZIP | `scripts/Package-Portable.ps1` |

## 附录 B：维护检查清单

每次发布前建议确认：

- [ ] Debug x64 构建通过。
- [ ] Release x64 构建通过。
- [ ] Release 输出目录没有测试用 `MPlayerData`、`cache` 或 `userdata`。
- [ ] 首次启动自动创建 `cache/`、`cache/covers/`、`userdata/config/`、`userdata/playlists/` 以及默认日志和三个 JSON 文件。
- [ ] 删除任一目录或文件后重启可静默重建。
- [ ] 旧版根目录 `library.json`、`playback-state.json`、`mplayer.log` 不会被读取、迁移或删除。
- [ ] `cache/playback-states.json` 仅保存曲目与位置；`userdata/config/autoexec.json` 仅保存用户设置。
- [ ] 空音乐库首启正常。
- [ ] 添加文件/文件夹/拖放正常。
- [ ] WAV、FLAC、MP3/其他目标格式播放正常。
- [ ] 自动切歌、上一首、下一首正常。
- [ ] 搜索、清空、移除正常。
- [ ] 重启恢复当前曲目、位置、音量、模式和主题。
- [ ] `userdata/config/autoexec.json` 包含 `volumeWheelStepPercent`（默认 `2`，`0` 禁用）；修改后按该值生效，越界值归一化为 `0`～`100`。
- [ ] 鼠标悬停在静音按钮或音量滑块控件范围内滚动滚轮时，按配置步长增加/降低音量，并在 0%/100% 正确截断；外部空白不响应。
- [ ] 单击静音按钮时只切换音量/静音字形，不出现缩放、背景、边框或前景变化；滚轮调节不受影响。
- [ ] 带封面文件能显示封面。
- [ ] 无封面文件显示回退。
- [ ] 启动阶段只读取已有封面缓存，不调用 Shell 缩略图；未缓存曲目保持回退且不写缓存。
- [ ] 新导入或用户主动选择时，缓存未命中可按原流程调用 Shell 并写入缓存。
- [ ] 有封面文件在导入或首次选择后生成 `cache/covers/<TrackID>`，重启后直接命中；无封面文件不生成缓存。
- [ ] 封面缓存的移除/清空清理、孤儿扫描和源文件修改时间失效仍明确记录为后续工作。
- [ ] 浅色、深色、跟随系统及标题栏正常。
- [ ] 窄宽度和矮高度布局正常。
- [ ] 播放/暂停圆按钮仍为实心 `FontIcon`（`F5B0/F8AE`），其余控制按钮保持官方 `SymbolIcon`。
- [ ] 搜索框保持当前标准 `AutoSuggestBox`。
- [ ] “设置”为主选项卡，“设置 → 外观/关于”层级与方向正确；设置层级侧栏无残留选中条。
- [ ] “设置 → 外观”的模式三项、系统透明效果门控、跟随系统与 36 个预设主题色均正常，并能跨重启恢复。
- [ ] 页面转场符合 7.13 页面与许可内容转场 提及的 350/400ms、140/160 DIP、`ExponentialEase Exponent=10`、无淡入/无延迟规则，切出页面从 `PageHost.Children` 卸载。
- [ ] 修改或调整后的右下角 Informational 提示框保持不透明主题背景。
- [ ] 当前预发布版本（alpha/beta/rc）在 Debug 与 Release 构建中均包含并显示水印，且不拦截界面操作。
- [ ] 稳定版本在 Debug 与 Release 构建中均不包含 `WatermarkOverlay` 类型与 XAML 编译产物，启动后不显示水印。
- [ ] `/p:EnableWatermark=true|false` 能够覆盖基于版本的自动判断。
- [ ] 关于页“在 Github 上查看”能打开默认浏览器访问项目仓库，且界面不显示 URL。
- [ ] 便携 ZIP 包含完整自包含 .NET 运行时、README、项目许可和全部第三方声明。
- [ ] 便携 ZIP 不含 PDB、`MPlayerData`、`cache`、`userdata` 或封面缓存，且 SHA-256 校验文件匹配。

---

_本手册应与源码同步维护。任何改变用户可见行为、持久化格式、依赖或设计取舍的改动，都应同时更新对应章节。_
