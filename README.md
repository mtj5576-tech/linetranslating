<div align="center">

<img src="./images/linetranslating-logo.png" width="128" alt="LineTranslating Logo" />

<h1>LineTranslating</h1>

<p>Windows Global Mouse-Selection Instant Translation &amp; Neural Human Voice (TTS) Tool</p>

<p>
  <strong>English</strong> | <a href="./README_ZH.md">简体中文</a>
</p>

<p>
  Customized from the open-source <a href="https://github.com/STranslate/STranslate">STranslate</a> (MIT License).
</p>

</div>

## Overview

LineTranslating is a lightweight Windows desktop translator built on WPF (.NET 10). Highlight any sentence in any Windows application (browsers, PDF readers, Word, IDEs, chat apps) and release the mouse button to pop up an instant translation right next to your cursor, with one-click natural human voice pronunciation powered directly by Microsoft Edge Neural TTS.

## Key Enhancements Over Upstream STranslate

1. **Direct Cursor-Following Selection Popup**
   - Defaults to direct mouse-selection translation (`IsMouseSelectionTranslationEnabled = true`) with cursor-following placement (`WindowScreen = FollowMouse`).
   - In follow-mouse mode, the popup no longer locks permanent topmost pinning: every text highlight pops up right beside your cursor, and clicking outside or pressing `Esc` dismisses it cleanly. You can still pin it manually with the pin button.
   - Automatically ignores text selection inside the translator's own popup window to avoid self-triggering when copying translated text.
   - Defaults to safe clipboard-restore capture (`PreferUiaForSelectedText = false`) and bounds UIA `GetText` reads to prevent native `0xc0000005` (`RawTextRange_GetText`) access violations under .NET 10 in Electron/Chromium apps.

2. **Direct Microsoft Edge Neural TTS (Free, No API Key, No Third-Party Relay)**
   - Replaces the broken third-party relay in `STranslate.Plugin.Tts.MicrosoftEdge` with a direct WebSocket client (`EdgeTtsClient.cs`) connecting to Microsoft's official Edge Read Aloud endpoint using v2 `Sec-MS-GEC` authentication and automatic server clock-skew recovery.
   - Built-in automatic language voice routing (`Voice = "auto"`):
     - English / Latin scripts -> `en-US-AvaMultilingualNeural`
     - Chinese -> `zh-CN-XiaoxiaoNeural`
     - Japanese -> `ja-JP-NanamiNeural`
     - Korean -> `ko-KR-SunHiNeural`
     - Russian / Cyrillic -> `ru-RU-SvetlanaNeural`
   - Supports overriding to any Microsoft Edge neural voice or a custom HTTP TTS endpoint in plugin settings.

3. **Zero-Config Portable Preset**
   - Includes a setup script (`scripts/setup-portable.ps1`) that pre-configures Microsoft Built-in Translate, Google Built-in Direct Translate, and Direct Microsoft Edge Neural TTS in `PortableConfig` so it works immediately with zero API keys.

## Quick Start (Build from Source)

### Prerequisites

- Windows 10 (19041+) or Windows 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (or install locally via Microsoft's `dotnet-install.ps1`)

### Build & Run

```powershell
# 1. Clone this repository
git clone https://github.com/mtj5576-tech/linetranslating.git
cd linetranslating

# 2. Build plugins and publish self-contained win-x64 executable (works with Windows AutoStartup without global .NET 10 runtime)
dotnet build .\src\STranslate.slnx -c Release
dotnet publish .\src\STranslate\STranslate.csproj -c Release -r win-x64 --self-contained true -o .\src\.artifacts\Release

# 3. Clean redundant plugin copies and initialize zero-config PortableConfig
powershell -ExecutionPolicy Bypass -File .\scripts\setup-portable.ps1

# 4. Launch
.\scripts\start.bat
```

## Usage & Shortcuts

- **Highlight to Translate**: Drag your mouse over any text in any Windows app and release the left button; the translation popup appears next to your cursor.
- **Human Voice Pronunciation**: Click the speaker icon next to either the original text or the translated text to hear natural Microsoft Edge neural speech.
- **Toggle Global Mouse Selection**: Press `Alt + Shift + D` anytime to enable or pause instant mouse-selection translation.
- **Dismiss Popup**: Click outside the popup window or press `Esc`.
- **Settings**: Right-click the system tray icon to change TTS voice, speed, pitch, hotkeys, or add LLM / API translators (OpenAI, DeepL, Baidu, Youdao, etc.).

## Project Structure (Core Modifications)

- `src/Plugins/STranslate.Plugin.Tts.MicrosoftEdge/EdgeTtsClient.cs` — Direct Microsoft Edge WebSocket TTS client with v2 `Sec-MS-GEC` auth and auto language voice selection.
- `src/Plugins/STranslate.Plugin.Tts.MicrosoftEdge/Main.cs` & `Settings.cs` — Defaults to `edge-direct` and `auto` voice while keeping custom HTTP endpoint compatibility.
- `src/STranslate/Core/Settings.cs` — Defaults to direct mouse-selection translation and `FollowMouse` popup positioning.
- `src/STranslate/ViewModels/MainWindowViewModel.cs` — Non-pinning cursor-following popup lifecycle for mouse-selection translation.
- `src/STranslate/Services/MouseSelectionService.cs` & `src/STranslate/Helpers/Win32Helper.cs` — Self-process foreground window guard to prevent recursive triggers inside the popup.
- `scripts/setup-portable.ps1` & `scripts/start.bat` — One-command portable configuration initializer and launcher.

## Credits & License

- Built on top of [STranslate](https://github.com/STranslate/STranslate) by [@zggsong](https://github.com/zggsong) and contributors.
- Released under the [MIT License](./LICENSE).
