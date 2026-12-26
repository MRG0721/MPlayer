# MPlayer

一个使用纯 WinUI 3 / C# 实现的 Windows 11 本地音频播放器，目的是尽可能融入到 Fluent Design 2 里，就像系统组件一样自然。

当前版本：`0.1.0-alpha.8`（早期开发阶段）。

## 当前功能

比较简陋，没什么高级功能，目前只有基础功能。
（就是最基本的播放器功能，0.1.0-alpha.8 仍然是早期 MVP，早期开发阶段嘛...）
0.1.0-alpha.8 完成主要界面与播放栏拆分，继续推进代码规范化，保持结构化的应用数据与封面缓存，不再兼容旧版根目录布局。

使用的是 MediaPlayer，故实际解码能力由本机 Windows 媒体组件决定。

## 应用数据与缓存

应用首次启动后会自动创建结构化的数据目录，默认位于 `%LocalAppData%\MPlayer`；如果该位置不可写，会回退到可执行文件旁的 `MPlayerData`，再回退到 `%TEMP%\MPlayer`。

```text
MPlayer/
├─ cache/
│  ├─ mplayer.log
│  ├─ playback-states.json
│  └─ covers/
└─ userdata/
   ├─ config/
   │  └─ autoexec.json
   └─ playlists/
      └─ library.json
```

`cache` 保存日志、播放状态缓存与按 TrackID 命名的封面缓存；`userdata` 保存用户偏好设置与音乐库。当前版本只读写该结构化目录，不再读取或迁移旧版根目录文件。移除歌曲或清空音乐库不会删除源音乐文件。

## 便携版分发

自包含便携 ZIP 解压后请保留全部文件并运行 `MPlayer.exe`，不要只复制单独的 EXE。

## 可支持运行的最低环境要求

- **操作系统**：Windows 10 版本 2004（OS Build 19041）或更高版本
- **处理器架构**：x64；当前版本不支持 x86 或 ARM64
- **运行时**：自包含便携 ZIP 已内置 .NET 11 Runtime（x64），无需单独安装；直接运行框架依赖构建时需安装 Microsoft .NET 11 Runtime（x64）
- **Windows App SDK Runtime**：无需单独安装，已随应用自包含分发
- **图形外观**：Windows 11 提供完整的 Fluent / Mica 效果；Windows 10 使用系统降级外观

## 许可证

MPlayer 源代码的原创部分采用 [Apache License 2.0](LICENSE)，项目归属与第三方组件范围见 [NOTICE](NOTICE)。

随应用分发的第三方组件（包括自包含发布中的 .NET Runtime）继续适用各自的许可证，不因本项目采用 Apache-2.0 而重新许可。组件清单和原始许可证文本位于 [THIRD-PARTY-NOTICES/README.md](THIRD-PARTY-NOTICES/README.md) 与 `THIRD-PARTY-NOTICES/` 目录。

Release 构建会将 `LICENSE`、`NOTICE` 和 `THIRD-PARTY-NOTICES/` 一并复制到可执行文件目录。Microsoft、Windows、WinUI 和 Windows App SDK 是 Microsoft Corporation 的商标或产品名称；本项目与 Microsoft 不存在隶属、赞助或官方背书关系。

应用内的“关于 → 开放源代码许可”页也内嵌了完整许可与声明文本，可离线逐项查看，不依赖发布目录中的外部文件或网络连接。
