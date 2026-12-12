#requires -Version 5.1
<#
    CAS 视觉辅助 — 构建 & 部署脚本（仅客户端）

    用法：
      powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1            # 构建 + 部署
      powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -NoDeploy  # 只构建

    部署目标：
      <GameDir>\BepInEx\plugins\CAS.VisionHelper\CAS.VisionHelper.Client.dll
#>
param(
    [string]$GameDir = 'D:\01Programs\03Games\09SPT\SPT5',
    [switch]$NoDeploy
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$projectDir = Join-Path $root 'src\CAS.VisionHelper.Client'

# 生成构建信息（打包时间 / 目标版本）
$buildTime = Get-Date -Format 'yyyy/MM/dd-HH:mm:ss'
$buildInfo = @"
namespace CAS.VisionHelper.Client
{
    internal static class BuildInfo
    {
        internal const string BuildTime = "$buildTime";
        internal const string SptLabel = "SPT-5.0.0-BEM-20261203";
        internal const string ClientVersion = "1.3.5.1.48982";
    }
}
"@
Set-Content -Path (Join-Path $projectDir 'BuildInfo.cs') -Value $buildInfo -Encoding UTF8
Write-Host "构建时间：$buildTime" -ForegroundColor DarkGray

Push-Location $projectDir
try {
    & dotnet build -c Release -v m --nologo "-p:GameDir=$GameDir"
    if ($LASTEXITCODE -ne 0) {
        throw "构建失败：$projectDir"
    }
}
finally {
    Pop-Location
}

$clientDll = Join-Path $projectDir 'bin\Release\CAS.VisionHelper.Client.dll'
if (-not (Test-Path $clientDll)) {
    throw "缺少构建产物：$clientDll"
}

if ($NoDeploy) {
    Write-Host "构建完成（未部署）。客户端：$clientDll" -ForegroundColor Green
    return
}

$clientDstDir = Join-Path $GameDir 'BepInEx\plugins\CAS.VisionHelper'
New-Item -ItemType Directory -Force -Path $clientDstDir | Out-Null
Copy-Item $clientDll -Destination (Join-Path $clientDstDir 'CAS.VisionHelper.Client.dll') -Force

# 字体（HarmonyOS Sans TC）
$fontSrc = Join-Path $root 'assets\fonts'
if (Test-Path $fontSrc) {
    $fontDst = Join-Path $clientDstDir 'fonts'
    New-Item -ItemType Directory -Force -Path $fontDst | Out-Null
    Copy-Item (Join-Path $fontSrc '*') $fontDst -Force
}

# 旧名目录（SLL.SceneMarker / SLL.EnemyMarker）已废弃：避免新旧插件同时加载
foreach ($legacyName in @('SLL.SceneMarker', 'SLL.EnemyMarker')) {
    $legacyDir = Join-Path $GameDir "BepInEx\plugins\$legacyName"
    if (Test-Path $legacyDir) {
        Remove-Item $legacyDir -Recurse -Force
        Write-Host "  已移除旧版本目录  $legacyDir" -ForegroundColor Yellow
    }
}

# 配置迁移：旧 GUID 的配置复制成新 GUID（新文件不存在时）
$oldCfg = Join-Path $GameDir 'BepInEx\config\com.sll.scenemarker.cfg'
$newCfg = Join-Path $GameDir 'BepInEx\config\com.cas.visionhelper.cfg'
if ((Test-Path $oldCfg) -and -not (Test-Path $newCfg)) {
    Copy-Item $oldCfg $newCfg -Force
    Write-Host "  已迁移旧配置  com.sll.scenemarker.cfg -> com.cas.visionhelper.cfg" -ForegroundColor Yellow
}

Write-Host ''
Write-Host '部署完成：' -ForegroundColor Green
Write-Host "  客户端  $clientDstDir"
