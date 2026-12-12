#requires -Version 5.1
<#
    CAS 视觉辅助 — 打包脚本（仅客户端，不含源码）

    产物：
      dist\CAS.VisionHelper-<完整版本>.zip
      完整版本取自 csproj 的 InformationalVersion，例如 0.3.0+build.1

    压缩包内部结构（解压到游戏根目录即可）：
      BepInEx\plugins\CAS.VisionHelper\CAS.VisionHelper.Client.dll
      README.md
      ChangeSet.txt

    用法：
      powershell -NoProfile -ExecutionPolicy Bypass -File package.ps1
      powershell -NoProfile -ExecutionPolicy Bypass -File package.ps1 -NoBuild
#>
param(
    [string]$Version = '',
    [string]$GameDir = 'D:\01Programs\03Games\09SPT\SPT5',
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
$csproj = Join-Path $root 'src\CAS.VisionHelper.Client\CAS.VisionHelper.Client.csproj'

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$project = Get-Content $csproj -Raw
    $groups = $project.Project.PropertyGroup

    $info = @($groups.InformationalVersion | Where-Object { $_ })[0]
    if (-not [string]::IsNullOrWhiteSpace($info)) {
        $Version = $info
    }
    else {
        $Version = @($groups.Version | Where-Object { $_ })[0]
    }
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    throw '无法从 csproj 读取版本号，请用 -Version 指定。'
}

Write-Host "=== 版本 $Version ===" -ForegroundColor Cyan

if (-not $NoBuild) {
    & (Join-Path $root 'build.ps1') -GameDir $GameDir -NoDeploy
}

$clientDll = Join-Path $root 'src\CAS.VisionHelper.Client\bin\Release\CAS.VisionHelper.Client.dll'
if (-not (Test-Path $clientDll)) {
    throw "缺少构建产物：$clientDll（先跑 build.ps1）"
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null

$name = "CAS.VisionHelper-$Version"
$stage = Join-Path $dist $name
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }

$pluginDir = Join-Path $stage 'BepInEx\plugins\CAS.VisionHelper'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null

Copy-Item $clientDll (Join-Path $pluginDir 'CAS.VisionHelper.Client.dll') -Force
Copy-Item (Join-Path $root 'packaging\README.md') (Join-Path $stage 'README.md') -Force
Copy-Item (Join-Path $root 'ChangeSet.txt') (Join-Path $stage 'ChangeSet.txt') -Force

$zip = Join-Path $dist "$name.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
Remove-Item $stage -Recurse -Force

Write-Host ''
Write-Host '打包完成：' -ForegroundColor Green
Get-Item $zip | ForEach-Object {
    Write-Host ("  {0}   {1:N1} KB" -f $_.Name, ($_.Length / 1KB))
}
Write-Host ''
Write-Host '压缩包内容（解压到游戏根目录即可）：' -ForegroundColor Cyan
Write-Host '  BepInEx\plugins\CAS.VisionHelper\CAS.VisionHelper.Client.dll'
Write-Host '  README.md'
Write-Host '  ChangeSet.txt'
