param(
    [string]$OutputDir = "$PSScriptRoot\..\src\.artifacts\Release"
)

$ErrorActionPreference = "Stop"

$resolvedOutput = [System.IO.Path]::GetFullPath($OutputDir)
$pluginsDir = Join-Path $resolvedOutput "Plugins"

if (Test-Path $pluginsDir) {
    Get-ChildItem -Path $pluginsDir -Recurse -Include "STranslate.Plugin.dll", "STranslate.Plugin.xml" |
        Remove-Item -Force -ErrorAction SilentlyContinue
}

$settingsDir = Join-Path $resolvedOutput "PortableConfig\Settings"
$pluginSettingsDir = Join-Path $settingsDir "Plugins"

$dirs = @(
    $settingsDir,
    (Join-Path $pluginSettingsDir "STranslate.Plugin.Translate.MicrosoftBuiltIn"),
    (Join-Path $pluginSettingsDir "STranslate.Plugin.Translate.GoogleBuiltIn"),
    (Join-Path $pluginSettingsDir "STranslate.Plugin.Tts.MicrosoftEdge")
)

foreach ($d in $dirs) {
    New-Item -ItemType Directory -Force -Path $d | Out-Null
}

@'
{
  "Language": "zh-cn",
  "HideOnStartup": false,
  "HideWhenDeactivated": true,
  "IsMouseSelectionTranslationEnabled": true,
  "IsMouseSelectionIconEnabled": false,
  "PreferUiaForSelectedText": false,
  "WindowScreen": "followMouse",
  "AutoCheckUpdate": false
}
'@ | Set-Content -Encoding UTF8 (Join-Path $settingsDir "Settings.json")

'{}' | Set-Content -Encoding UTF8 (Join-Path $settingsDir "HotkeySettings.json")

@'
{
  "ReplaceSvcID": "",
  "ImageTranslateSvcID": "",
  "ImageTranslateOcrSvcID": "",
  "TranSvcDatas": [
    {
      "SvcID": "ms000000000000000000000000000001",
      "Name": "微软翻译",
      "IconPath": null,
      "IsEnabled": true,
      "Options": {
        "ExecMode": "automatic",
        "AutoBackTranslation": false
      }
    },
    {
      "SvcID": "gg000000000000000000000000000002",
      "Name": "Google 翻译",
      "IconPath": null,
      "IsEnabled": true,
      "Options": {
        "ExecMode": "automatic",
        "AutoBackTranslation": false
      }
    }
  ],
  "TtsSvcDatas": [
    {
      "SvcID": "ed000000000000000000000000000003",
      "Name": "Edge 真人发音",
      "IconPath": null,
      "IsEnabled": true,
      "Options": null
    }
  ],
  "OcrSvcDatas": [],
  "VocabularySvcDatas": []
}
'@ | Set-Content -Encoding UTF8 (Join-Path $settingsDir "ServiceSettings.json")

@'
{
  "RequestMode": "default"
}
'@ | Set-Content -Encoding UTF8 (Join-Path $pluginSettingsDir "STranslate.Plugin.Translate.MicrosoftBuiltIn\ms000000000000000000000000000001.json")

@'
{
  "RequestMode": "direct",
  "ApiUrl": "https://google.stranslate.deno.net/translate"
}
'@ | Set-Content -Encoding UTF8 (Join-Path $pluginSettingsDir "STranslate.Plugin.Translate.GoogleBuiltIn\gg000000000000000000000000000002.json")

@'
{
  "Url": "edge-direct",
  "Voice": "auto",
  "Speed": 1.0,
  "Pitch": 0,
  "Style": "general"
}
'@ | Set-Content -Encoding UTF8 (Join-Path $pluginSettingsDir "STranslate.Plugin.Tts.MicrosoftEdge\ed000000000000000000000000000003.json")

Write-Host "PortableConfig initialized at: $settingsDir" -ForegroundColor Green
