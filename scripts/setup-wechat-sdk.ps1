param(
    [string]$SdkSource = "D:\Doomsday\Client\Assets\WX-WASM-SDK-V2",
    [string]$ProjectPath = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($ProjectPath)) {
    $ProjectPath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\CrazyCarClient"))
}

$editorSource = Join-Path $SdkSource "Editor\WXConvertCore.cs"
if (-not (Test-Path $editorSource)) {
    throw "WeChat SDK not found at '$SdkSource'. Set -SdkSource to a folder containing Editor\WXConvertCore.cs."
}

$destination = Join-Path $ProjectPath "Assets\WX-WASM-SDK-V2"
if (Test-Path $destination) {
    Write-Host "WeChat SDK already present: $destination"
    exit 0
}

Write-Host "Copying WeChat SDK (about 130 MB) ..."
Copy-Item -LiteralPath $SdkSource -Destination $destination -Recurse -Force

$config = Join-Path $destination "Editor\MiniGameConfig.asset"
if (-not (Test-Path $config)) {
    throw "Copied SDK is incomplete: Editor\MiniGameConfig.asset missing."
}

# Tuanjie 2022.3 does not emit a `_main` symbol into GameAssembly.a; exporting it
# fails the final emcc link. The minigame bootstrap does not call _main explicitly.
$convertCore = Join-Path $destination "Editor\WXConvertCore.cs"
if (Test-Path $convertCore) {
    $text = [IO.File]::ReadAllText($convertCore)
    $patched = $text.Replace('-s EXPORTED_FUNCTIONS=_main,_sbrk', '-s EXPORTED_FUNCTIONS=_sbrk')
    if ($patched -ne $text) {
        [IO.File]::WriteAllText($convertCore, $patched, (New-Object System.Text.UTF8Encoding($false)))
        Write-Host "Patched WXConvertCore: removed _main from EXPORTED_FUNCTIONS."
    }
}

# The SDK ships LitJson.dll; this project already compiles LitJson from source,
# which causes CS0433 duplicate type errors. Keep the project's source version.
$litJson = Join-Path $destination "Runtime\Plugins\LitJson.dll"
if (Test-Path $litJson) {
    Remove-Item -LiteralPath $litJson -Force
    Remove-Item -LiteralPath "$litJson.meta" -Force -ErrorAction SilentlyContinue
    Write-Host "Removed duplicate SDK LitJson.dll (project already has LitJson source)."
}

Write-Host "Done: $destination"
Write-Host "Next: open the project with $env:CRAZYCAR_EDITOR (Tuanjie 2022.3.62t22) and switch target to WeixinMiniGame."
