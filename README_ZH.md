<div align="center">

<img src="./images/linetranslating-logo.png" width="128" alt="LineTranslating Logo" />

<h1>LineTranslating</h1>

<p>Windows 全局鼠标划词直出翻译弹窗 + 微软 Edge 神经网络真人发音工具</p>

<p>
  <a href="./README.md">English</a> | <strong>简体中文</strong>
</p>

<p>
  基于开源项目 <a href="https://github.com/STranslate/STranslate">STranslate</a>（MIT 协议）二次开发与定制优化。
</p>

</div>

## 项目简介

LineTranslating 是一款基于 WPF（.NET 10）的 Windows 全局划词翻译工具。在任意 Windows 软件（浏览器、PDF 阅读器、Word、IDE、微信等）中用鼠标划选一段文字，松开左键即可在光标旁直接弹出译文窗口，并支持一键播放接近真人自然语调的免费微软 Edge 神经网络发音。

## 相比原版 STranslate 的核心改进

1. **鼠标划词松开直出弹窗并跟随光标**
   - 默认开启全局鼠标划词直译（`IsMouseSelectionTranslationEnabled = true`）并将弹窗位置设为跟随鼠标（`WindowScreen = FollowMouse`）。
   - 优化跟随鼠标模式下的窗口生命周期：不再强制永久置顶锁定，每次划选都在当前鼠标旁弹出；点击窗外或按 `Esc` 自动隐藏，点击标题栏图钉仍可手动固定。
   - 新增前台进程归属检查，在翻译弹窗内划选复制文本时不会误触发重新翻译。
   - 默认关闭易在部分应用中触发 .NET 10 原生 `0xc0000005`（`RawTextRange_GetText`）崩溃的 UIA 优先取词（`PreferUiaForSelectedText = false`），默认走安全的剪贴板备份还原取词链路，并为 UIA 读取增加单次长度上限兜底。

2. **直连微软官方 Edge 神经网络真人发音（免费、免密钥、免第三方中转）**
   - 替换原内置 Edge TTS 插件中失效的第三方中转接口，新增 `EdgeTtsClient.cs`，通过 WebSocket + v2 `Sec-MS-GEC` 鉴权直接连接微软官方 Edge 朗读服务，并支持 403 时自动同步服务器时钟偏差重试。
   - 支持按语种自动选声（`Voice = "auto"`）：
     - 英文 / 拉丁语系 -> `en-US-AvaMultilingualNeural`
     - 中文 -> `zh-CN-XiaoxiaoNeural`
     - 日文 -> `ja-JP-NanamiNeural`
     - 韩文 -> `ko-KR-SunHiNeural`
     - 俄文 -> `ru-RU-SvetlanaNeural`
   - 仍保留设置项，可自由指定任意微软 Edge 音色或自定义 HTTP TTS 接口。

3. **开箱即用的便携预设**
   - 提供 `scripts/setup-portable.ps1` 一键初始化脚本，自动生成便携配置 `PortableConfig`，预启用免密钥的微软内置翻译、Google 直连翻译与 Edge 真人发音，启动即用。

## 快速开始（从源码构建）

### 环境要求

- Windows 10（19041 及以上）或 Windows 11（x64）
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### 编译与启动

```powershell
# 1. 克隆仓库
git clone https://github.com/mtj5576-tech/linetranslating.git
cd linetranslating

# 2. 编译插件并发布 win-x64 独立运行版（支持开机自启动与直接双击，无需系统全局安装 .NET 10）
dotnet build .\src\STranslate.slnx -c Release
dotnet publish .\src\STranslate\STranslate.csproj -c Release -r win-x64 --self-contained true -o .\src\.artifacts\Release

# 3. 清理冗余插件副本并初始化开箱即用的便携配置
powershell -ExecutionPolicy Bypass -File .\scripts\setup-portable.ps1

# 4. 启动应用
.\scripts\start.bat
```

## 使用说明与快捷键

- **划词翻译**：在任意软件中用鼠标拖选一段话，松开左键即在鼠标旁弹出译文。
- **真人发音**：点击弹窗中原文或译文旁的喇叭图标，即可播放微软 Edge 神经网络真人语音。
- **开关划词监听**：按 `Alt + Shift + D` 可随时一键开启或暂停全局划词直译。
- **收起弹窗**：点击弹窗以外区域或按 `Esc`。
- **自定义配置**：右键系统托盘图标进入设置，可调整音色、语速、音调、快捷键，或添加 OpenAI、DeepL、百度、有道等翻译与 OCR 服务。

## 核心改动文件说明

- `src/Plugins/STranslate.Plugin.Tts.MicrosoftEdge/EdgeTtsClient.cs`：直连微软 Edge Read Aloud 的 WebSocket 客户端，实现 v2 `Sec-MS-GEC` 鉴权与多语种自动选声。
- `src/Plugins/STranslate.Plugin.Tts.MicrosoftEdge/Main.cs` 与 `Settings.cs`：默认启用直连模式与自动语种音色，同时兼容自定义 HTTP TTS 地址。
- `src/STranslate/Core/Settings.cs`：默认启用划词直译与跟随鼠标定位。
- `src/STranslate/ViewModels/MainWindowViewModel.cs`：实现跟随鼠标模式下的无锁定弹窗、失焦自动收起与 `Esc` 隐藏逻辑。
- `src/STranslate/Services/MouseSelectionService.cs` 与 `src/STranslate/Helpers/Win32Helper.cs`：屏蔽程序自身窗口内的划词自触发。
- `scripts/setup-portable.ps1` 与 `scripts/start.bat`：便携默认配置初始化脚本与一键启动脚本。

## 致谢与开源协议

- 感谢上游开源项目 [STranslate](https://github.com/STranslate/STranslate)（作者 [@zggsong](https://github.com/zggsong) 及社区贡献者）。
- 本项目遵循 [MIT License](./LICENSE) 开源。
