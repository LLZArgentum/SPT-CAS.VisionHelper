#requires -Version 5.1
<#
    CAS 视觉辅助 — 发布打包（不含 changelog）

    产出：
      dist\CAS.VisionHelper-<版本>-SPT5.zip   （IL2CPP / 客户端 48558）
      dist\CAS.VisionHelper-<版本>-SPT41.zip  （Mono / 客户端 40743）

    包内结构：
      BepInEx\plugins\CAS.VisionHelper\CAS.VisionHelper.Client.dll
      BepInEx\plugins\CAS.VisionHelper\fonts\*.ttf
      README.md
#>
param(
    [string]$Spt5Game = 'D:\01Programs\03Games\09SPT\SPT5',
    [string]$Spt41Game = 'D:\01Programs\03Games\09SPT\SPT41',
    [string[]]$Tags = @('SPT5', 'SPT41')
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$readme = Join-Path $root 'packaging\README.md'
if (-not (Test-Path $readme)) {
    $readme = Join-Path $root 'README.md'
}

function New-Package {
    param(
        [string]$GameDir,
        [string]$Tag,
        [string]$Runtime,
        [string]$Client,
        [string]$Spt
    )

    $pluginDir = Join-Path $GameDir 'BepInEx\plugins\CAS.VisionHelper'
    $dll = Join-Path $pluginDir 'CAS.VisionHelper.Client.dll'
    if (-not (Test-Path $dll)) {
        throw "找不到已部署的插件：$dll"
    }

    $version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion
    # 去掉 .NET SDK 附加的源码版本信息（+<commit>），版本号只保留 0.4.0.3 这类主体
    if (-not [string]::IsNullOrWhiteSpace($version) -and $version.Contains('+')) {
        $version = $version.Substring(0, $version.IndexOf('+'))
    }
    $stage = Join-Path $env:TEMP ("cas-pkg-" + [guid]::NewGuid().ToString('N'))
    $pluginStage = Join-Path $stage 'BepInEx\plugins\CAS.VisionHelper'
    New-Item -ItemType Directory -Force -Path $pluginStage | Out-Null

    Copy-Item $dll $pluginStage
    $fonts = Join-Path $pluginDir 'fonts'
    if (Test-Path $fonts) {
        Copy-Item $fonts (Join-Path $pluginStage 'fonts') -Recurse -Force
    }

    $license = Join-Path $root 'assets\fonts\LICENSE.txt'
    if (Test-Path $license) {
        New-Item -ItemType Directory -Force -Path (Join-Path $pluginStage 'fonts') | Out-Null
        Copy-Item $license (Join-Path $pluginStage 'fonts\LICENSE.txt') -Force
    }

    $readmeText = Get-Content $readme -Raw -Encoding UTF8
    $readmeText = $readmeText.Replace('{{VERSION}}', $version)
    $readmeText = $readmeText.Replace('{{RUNTIME}}', $Runtime)
    $readmeText = $readmeText.Replace('{{CLIENT}}', $Client)
    $readmeText = $readmeText.Replace('{{SPT}}', $Spt)
    Set-Content -Path (Join-Path $stage 'README.md') -Value $readmeText -Encoding UTF8 -NoNewline

    $zip = Join-Path $dist ("CAS.VisionHelper-{0}-{1}.zip" -f $version, $Tag)
    if (Test-Path $zip) { Remove-Item $zip -Force }

    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
    Remove-Item $stage -Recurse -Force

    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash
    Write-Host ("[{0}] {1}" -f $Tag, $zip) -ForegroundColor Green
    Write-Host ("        版本 {0}  大小 {1:N0} 字节" -f $version, (Get-Item $zip).Length)
    Write-Host ("        SHA256 {0}" -f $hash)

    return [pscustomobject]@{ Tag = $Tag; Path = $zip; Version = $version; Sha256 = $hash }
}

$results = @()

if ($Tags -contains 'SPT5') {
    $results += New-Package -GameDir $Spt5Game -Tag 'SPT5' `
        -Runtime 'BepInEx 6（IL2CPP / .NET 10）' -Client '1.3.5.1.48982' -Spt '5.0.0'
}

if ($Tags -contains 'SPT41') {
    $results += New-Package -GameDir $Spt41Game -Tag 'SPT41' `
        -Runtime 'BepInEx 5（Mono / .NET 4.x）' -Client '0.16.9.40743' -Spt '4.1.x'
}

if ($results.Count -eq 0) {
    throw "没有匹配的打包目标：$($Tags -join ', ')"
}

$results | ConvertTo-Json -Depth 3 | Set-Content -Path (Join-Path $dist 'last-packages.json') -Encoding UTF8
Write-Host "`n已写出：" -ForegroundColor DarkGray
$results | ForEach-Object { Write-Host ("  " + $_.Path) }
