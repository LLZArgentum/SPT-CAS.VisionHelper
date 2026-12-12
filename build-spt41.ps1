#requires -Version 5.1
<#
    CAS 视觉辅助 — SPT 4.1.6（Mono / BepInEx 5）构建 & 部署脚本

    用法：
      powershell -NoProfile -ExecutionPolicy Bypass -File build-spt41.ps1
      powershell -NoProfile -ExecutionPolicy Bypass -File build-spt41.ps1 -NoDeploy

    说明：
      · 目标客户端 0.16.9.40743（SPT 4.1.6）
      · BepInEx 上报版本仍是 0.3.0（ConfigurationManager 显示用）
      · 完整版本为 0.3.0A+build.N，写在新配置页面与发布包
#>
param(
    [string]$GameDir = 'D:\01Programs\03Games\09SPT\SPT41',
    [switch]$NoDeploy
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$projectDir = Join-Path $root 'src\CAS.VisionHelper.Client.Mono'

# 生成构建信息（打包时间 / 目标版本）
$buildTime = Get-Date -Format 'yyyy/MM/dd-HH:mm:ss'
$buildInfo = @"
namespace CAS.VisionHelper.Client
{
    internal static class BuildInfo
    {
        internal const string BuildTime = "$buildTime";
        internal const string SptLabel = "SPT-4.1.6-40743";
        internal const string ClientVersion = "0.16.9.40743";
    }
}
"@
Set-Content -Path (Join-Path $projectDir 'BuildInfo.cs') -Value $buildInfo -Encoding UTF8
Write-Host "构建时间：$buildTime" -ForegroundColor DarkGray

Push-Location $projectDir
try {
    & dotnet build -c Release -v m --nologo "-p:GameDir=$GameDir"
    if ($LASTEXITCODE -ne 0) {
        throw "构建失败（exit $LASTEXITCODE）"
    }
} finally {
    Pop-Location
}

$clientDll = Join-Path $projectDir 'bin\Release\CAS.VisionHelper.Client.dll'
if (-not (Test-Path $clientDll)) {
    throw "找不到构建产物：$clientDll"
}

$version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($clientDll).ProductVersion
Write-Host "构建完成：$version"

if ($NoDeploy) {
    return
}

$dstDir = Join-Path $GameDir 'BepInEx\plugins\CAS.VisionHelper'
New-Item -ItemType Directory -Force -Path $dstDir | Out-Null

Copy-Item $clientDll -Destination (Join-Path $dstDir 'CAS.VisionHelper.Client.dll') -Force

# 字体（界面用，随插件目录一起分发）
$fontsDir = Join-Path $root 'assets\fonts'
$dstFonts = Join-Path $dstDir 'fonts'
New-Item -ItemType Directory -Force -Path $dstFonts | Out-Null
Copy-Item (Join-Path $fontsDir '*.ttf') $dstFonts -Force
if (Test-Path (Join-Path $fontsDir 'LICENSE.txt')) {
    Copy-Item (Join-Path $fontsDir 'LICENSE.txt') $dstFonts -Force
}

Write-Host "部署完成：" -ForegroundColor Green
Write-Host "  客户端  $dstDir"
