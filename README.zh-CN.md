# 水果工坊 · FruitsAtelier

![水果工坊](assets/branding/wordmark-zh.svg)

[English](README.md) | **简体中文** | [日本語](README.ja.md) | [한국어](README.ko.md)

适用于 Windows、macOS 和 Linux 的独立 osu!catch 谱面编辑器。从选曲、编排到试玩，在同一个工作区里完成你的下一张 Catch 谱面。

[官网](https://fruitsatelier.himiko.moe/) · [下载](https://github.com/frankhjwx/FruitsAtelier/releases/latest) · [Discord](https://discord.gg/Dwe7bshYHY)

**当前版本：1.7.1**

![水果工坊的编辑画布、物件时间轴与 Catch 预览](assets/screenshots/twin-bloom.png)

*Gardens — Twin Bloom · Yumeno Himiko [Double Radiance]。*

## 制作你的下一张 Catch 谱面

- **从曲库开始**：浏览、搜索 osu!stable Songs，导入文件夹或 `.osz`，继续编辑已保存的工程。通过标签页切换多个难度；星级在后台计算时仍显示难度名称，完成后按星级从高到低排列。曲库会[在线检查谱面更新](docs/WORKSPACE.md#online-difficulty-updates)。查看差异后，勾选要替换的 `.osu` 文件并确认。可在**设置 → 常规**中关闭在线检查。
- **直接编排物件**：在横轴表示 Catch 位置、纵轴表示时间的画布上放置水果和香蕉雨。平移、缩放视图，批量移动、复制、水平翻转或删除，支持撤销与重做。按 **Ctrl+Shift+R** 预览旋转。在 Catch 画布上，每个独立水果的时间和每条滑条的起止时间都保持不变。
- **调整 Timing 与打击音**：编辑红线、绿线，打拍定速，重新吸附物件，并用节拍器辅助检查；设置新连击、物件打击音及各个滑条端点音效。Hitsound Copier（Beta）可从其他难度复制音效，应用前先预览结果。
- **边听边看，随时试玩**：播放 MP3、OGG、WAV 及打击音，支持 10%、25%、50%、75%、100% 和 150% 速度。预览与试玩共享难度、可见性及速度 Mod，从当前位置开始试玩，支持自定义移动按键、冲刺、连击反馈与自动游玩。在音频设置中开启 Varispeed，音乐音高会随播放速度变化。
- **录制视频**。打开[查看 → 录制面板](docs/RECORDING.md)，截取自动游玩或故事板片段，导出为 H.264 编码的 MP4。音乐、打击音和故事板音效可以分别开关。
- **使用熟悉的皮肤与语言**：加载 osu!stable 皮肤或导入 `.osk`。界面支持英语、简体中文、繁体中文、日语、韩语、俄语、西班牙语、法语、德语、波兰语、荷兰语、菲律宾语、印尼语和泰语。
- **自定义编辑器配色** 在「设置 → 外观」中选择预设或自定义主题，应用前可以预览曲库、Mapping Canvas 和试玩界面的效果。
- **保存工程，导出谱面**：保存可继续编辑的滑条与难度数据，导出 `.osu` 难度或 `.osz` 谱面集，与 osu!stable 同步已关联的难度。检查外部修改冲突，并通过版本历史恢复难度快照。
- **管理媒体与配色**：在 Media 面板分配背景和视频、调整视频偏移，并同步到工程内其他难度。默认浏览谱面根目录，可选择包含子文件夹；也可从背景生成 3–8 色连击配色，预览后再应用。可在背景图上取色微调，按住时显示放大镜，并在保留修改前确认亮度警告。
- **使用 Hitsounding 工作区**：编辑音效轨道，在难度间复制红绿线选区，并在属性兼容的绿线之间按节拍生成音量渐变。 Kiai 支持红线及红绿线混合选择；音效框选可从锁定轨道开始，只选中未锁定轨道的音效。 移动选中的 Notes、附加音效和 SB 音效时显示半透明预览，并支持边缘滚动。放置音效时保留已有附加音色和 Auto 继承。 选中音符后，可用 Ctrl+左／右切换至相邻音符，并用 W/E/R 编辑单个滑条端点的附加音效。每个难度会记住自己的 Hitsounding 视图设置。
- **对比难度和段落** 在 Mapping Canvas 中选择 [Catch (Multiview)](docs/EDITOR_UI.md#catch-multiview)，可并排查看同一图集的 2 至 4 个难度、两张不同的谱面，或同一难度的两个时间点。关闭「同步时间轴」即可独立滚动各难度。在任一视图内单击或滚动滚轮，试听和上下时间轴会自动切换到该视图。将选中的物件拖到另一视图即可复制。退出时可逐个难度选择保存或放弃，也可全部保存或全部放弃。
- **自定义操作**：通过 Mapping Canvas 选择器切换 Catch 与 osu!Legacy；在设置的快捷键页面分别配置 Default/Lazer 按键，工具提示会显示实际绑定。

## 为 Catch 设计的工具

- **自动 NC**：将鼠标悬停在新连击按钮上，打开「配置 NC…」，按小节或拍数自动分组。选中物件后按 Q 可手动调整。
- **Aspire 作图**：在「设置 → 实验性功能」中开启「Aspire 作图模式」，再点击 Catch 画布上的「Aspire」。可以绘制躲避通道，用水果填充手绘轮廓和图像蒙版，或为单个滑条设置 BPM 倍率。
- **FSlider**：用控制点、贝塞尔控制柄或手绘模式绘制随时间变化的水平运动。可以添加折返，也可以将选中的多个 Legacy Slider 分别转换为独立的 FSlider，一次撤销整批转换。FSlider 导出为普通 osu! 滑条，工程中保留可编辑曲线。
- **Collab Mapping**：用 CSV 文件分享分段安排。在目标难度中导入分段列表，核对时间范围后点击**同步引用**，从工程内的其他难度复制物件。
- **流向吸附**：在「配置 DS…」中开启后，虚线会预示下一拍的走向。沿着指引放置水果，或让新画的 FSlider 顺势弯曲。按住 Alt 可暂停流向吸附。
- **直接编辑水滴**：选择滑条内的单个水果或水滴，水平拖动或输入 X 坐标，并用网格吸附、距离吸附调整间距。
- **随机化与去随机化**：针对 NM 或 HR 补偿 TinyDroplet 的随机偏移，也可自定义随机强度与种子。针对 HR 去随机化时，可切换两种预览检查结果。
- **DPB 与距离吸附**：用 Distance Per Beat（每拍距离）定义水平间距基准，同时配置最多八档距离吸附。节拍吸附控制时间，网格吸附控制水平位置。
- **移动指示与分析**：查看前后物件间距，在画布上识别站立、走路、冲刺和超级冲刺连接。通过全曲 Movement strain 曲线定位运动负荷较高的段落；AiMod 可检查接水果物件吸附、计时、资源和谱面集元数据。AiMod 面板可见时会在编辑后自动刷新。
- **可编辑的 Stream 与 Stack**：沿滑条曲线按指定节拍细分生成水果串，或用宽度包络生成交替排列的叠果。保留可编辑的父曲线，调整单个水果，或拆分成独立水果；两者均导出为 hit circle。
- **[Pattern 检索器](docs/EDITOR_UI.md#pattern-searcher)** 打开「布局 → Pattern 检索器」，按移动压力查找高难度段落，按 DS 或速度筛选相邻物件，也可以搜索与选区相似的排列，包括左右镜像。双击结果即可跳转并选中对应物件。
- **Pattern Gallery**：保存独立的 Pattern 快照，浏览皮肤预览，按目标 BPM 拖入其他谱面，并分享 `.fpt` 文件。[在主画布编辑 Pattern](docs/PATTERN_GALLERY.md) 时，原谱面的未保存内容会保留。

支持读取 v7–v14 及兼容 stable 的 lazer v128 Catch `.osu`。v7 谱面导出保留 v7，以保留旧版滑条水滴规则；其余导出为 v14。视频与故事板在作图画布、Catch 预览及试玩中跟随歌曲播放，支持故事板音效与游戏触发器。预览中的 hitsound 触发器只随实际声音播放触发，单独拖动时间轴不会触发。

## 开始使用

### Windows

1. 从 [Releases](https://github.com/frankhjwx/FruitsAtelier/releases/latest) 下载 Windows x64 ZIP。
2. 完整解压后运行 `FruitsAtelier.exe`，保留解压后的所有文件。包内自带 .NET，需要 Windows 10/11 和 DirectX 11。
3. 按首次启动引导设置目录、语言、皮肤、音频与试玩选项。这些选项也可以随时在**曲库 > 设置**中修改。
4. 导入谱面或新建工程，然后打开难度开始编辑。

支持内置更新的安装可在**设置 > 应用更新 > 检查更新**中下载更新、保存并重启。工程与自定义皮肤应放在应用的 `current/` 文件夹之外。

### macOS

从源码构建需要 .NET SDK **10.0.400** 和 Xcode Command Line Tools。在仓库根目录运行：

```bash
bash scripts/Install-Mac-SDK.sh
./Run-Editor-Mac.command
```

打包前请安装[录制编码器构建工具（英文）](docs/RECORDING.md#building-the-encoder)。运行 `bash scripts/Publish-Mac.sh` 生成独立应用，详见 [macOS 指南（英文）](docs/MACOS.md)。

### Linux

从 [Releases](https://github.com/frankhjwx/FruitsAtelier/releases/latest) 下载 Linux x64 的 tar.gz 和校验文件。在 X11 或 XWayland 桌面上校验并解压，运行 `./FruitsAtelier/FruitsAtelier.Linux`。下载、依赖安装和源码构建步骤见 [Linux 指南（英文）](docs/LINUX.md)。

## 使用指南与交流

[用户手册（英文）](docs/USER_MANUAL.md) 介绍入门、编辑、保存和试玩；[键盘与鼠标操作参考（英文）](docs/KEY_BINDINGS.md) 列出完整快捷键。

在常规编辑模式下，**Ctrl+S** 也会更新通过导出关联的 `.osu` 文件。在 **Catch (Multiview)** 中，**Ctrl+S** 只将主视图的难度保存到工作区。按 **Ctrl+Alt+E** 打开导出选项。

工作区的 `.catchdiff` 文件保留编辑数据，也支持打开旧版 `.catchproj` 工程。请保留完整工程文件夹与引用资源。版本历史支持比较快照和恢复单个难度，保留策略通常限制为 30 天、每个工程 100 轮。详见[同步与恢复说明（英文）](docs/SYNCHRONIZATION.md)。

加入 [Discord](https://discord.gg/Dwe7bshYHY) 体验编辑器、交流使用反馈。可通过 [GitHub Issues](https://github.com/frankhjwx/FruitsAtelier/issues) 报告问题，或[在 osu! 上联系我](https://osu.ppy.sh/users/1806962)。

## 开发

项目使用 C# 12 与 .NET 10。Windows 源码构建使用 `global.json` 指定的 SDK **10.0.400**，运行 [Run-Editor.cmd](Run-Editor.cmd) 构建并启动。macOS 脚本使用 `macOS/` 下指定的 SDK。

- [构建与测试](docs/TESTING.md) · [打包与发布](docs/RELEASING.md)
- [编辑操作](docs/EDITOR_UI.md) · [工程与文件](docs/WORKSPACE.md)
- [工程归档](docs/PROJECT_ARCHIVES.md) · [同步与恢复](docs/SYNCHRONIZATION.md)
- [Pattern Gallery](docs/PATTERN_GALLERY.md) · [打击音](docs/HITSOUNDS.md)
- [AiMod](docs/AIMOD.md) · [Mapset Verifier](docs/MAPSET_VERIFIER.md)
- [编辑性能](docs/EDITING_PERFORMANCE.md)
- [技术架构](docs/ARCHITECTURE.md) · [工程模型](docs/PROJECT_MODEL.md) · [文件格式](docs/STABLE_FORMAT.md)
- [本地化维护](docs/LOCALIZATION.md) · [第三方许可](THIRD_PARTY_NOTICES.md)

技术文档与用户手册以英文维护。

## 致谢

- [ppy/osu](https://github.com/ppy/osu)：提供 osu!catch 算法，以及转换、游玩、难度计算与兼容行为的参考。
- [Naxesss/MapsetVerifier](https://github.com/Naxesss/MapsetVerifier)：为 Mapset Verifier 面板提供外部谱面检查引擎。
- [Exsper/osucatch-editor-realtimeviewer](https://github.com/Exsper/osucatch-editor-realtimeviewer)：为作图时的实时 Catch 游玩预览提供灵感。
- [Phob144/DropletDerandomizer](https://github.com/Phob144/DropletDerandomizer)：为水滴去随机化与 Catch 滑条编排提供灵感。

## 许可

FruitsAtelier 的原创源代码采用 [MIT 许可证](LICENSE)。第三方代码与资源保留各自许可，署名与保留的许可文本详见[第三方声明](THIRD_PARTY_NOTICES.md)。其中，随项目提供的 CC BY-NC 4.0 osu! 资源仍有非商业限制，SoundTouch.Net 仍采用 LGPL-2.1-or-later。
