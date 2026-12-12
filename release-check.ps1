#requires -Version 5.1
<#
    SLL.SceneMarker — 发布检查（打包 + VirusTotal 查杀）

    用法：
      .\release-check.ps1
          打包（build + package），打印文件大小 / SHA256，并给出手动上传步骤。

      .\release-check.ps1 -ApiKey <你的 VirusTotal API Key>
          打包 + 通过官方 API v3 上传，等待分析完成，打印结果链接。

      .\release-check.ps1 -ApiKey $env:VT_API_KEY -NoBuild
          用 dist 里最新的 zip 直接上传（不重新打包）。

      .\release-check.ps1 -OpenUploadPage
          打包后直接用默认浏览器打开上传页（手动拖拽）。

    说明：
      · VirusTotal 公共 API 需要免费账号的 API Key（Profile → API Key）；
      · 上传后文件对 VT 社区可见（公共 API 的默认行为），本模组压缩包只含
        DLL / README / ChangeSet，不含个人信息；
      · 每次重新打包 zip 的时间戳会变，哈希也会变 —— 查杀要针对最终的发布文件。
#>
param(
    [string]$ApiKey = $env:VT_API_KEY,
    [string]$File,
    [switch]$NoBuild,
    [switch]$OpenUploadPage,
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'

function Get-LatestDistZip {
    if (-not (Test-Path $dist)) {
        return $null
    }

    return Get-ChildItem $dist -Filter '*.zip' |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
}

# ---------------------------------------------------------------- 1. 产物

if ($File) {
    if (-not (Test-Path $File)) {
        throw "文件不存在：$File"
    }

    $artifact = Get-Item $File
}
else {
    if (-not $NoBuild) {
        Write-Host '=== 打包 ===' -ForegroundColor Cyan
        & (Join-Path $root 'package.ps1')
        if ($LASTEXITCODE -ne 0) {
            throw '打包失败。'
        }
    }

    $artifact = Get-LatestDistZip
    if ($null -eq $artifact) {
        throw "dist 里没有 zip，先运行 package.ps1。"
    }
}

$sha256 = (Get-FileHash $artifact.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$sizeKb = [Math]::Round($artifact.Length / 1KB, 1)
$reportUrl = "https://www.virustotal.com/gui/file/$sha256"

Write-Host ''
Write-Host '=== 发布文件 ===' -ForegroundColor Cyan
Write-Host ("  文件    {0}" -f $artifact.Name)
Write-Host ("  大小    {0} KB" -f $sizeKb)
Write-Host ("  SHA256  {0}" -f $sha256)
Write-Host ("  报告页  {0}" -f $reportUrl)

# ---------------------------------------------------------------- 2. 无 Key：手动流程

if ([string]::IsNullOrWhiteSpace($ApiKey)) {
    Write-Host ''
    Write-Host '未提供 VirusTotal API Key，走手动上传：' -ForegroundColor Yellow
    Write-Host '  1) 打开 https://www.virustotal.com/gui/home/upload'
    Write-Host ("  2) 把 {0} 拖进页面" -f $artifact.FullName)
    Write-Host ("  3) 分析完成后，结果页地址就是 https://www.virustotal.com/gui/file/<SHA256>")
    Write-Host '  也可以直接访问上面的「报告页」：若该哈希已存在会直接显示历史结果。'
    Write-Host ''
    Write-Host '自动化方式：.\release-check.ps1 -ApiKey <API_KEY>（VT 免费账号 Profile 页可获取）'

    if ($OpenUploadPage) {
        Start-Process 'https://www.virustotal.com/gui/home/upload'
        Write-Host '已打开 VirusTotal 上传页。'
    }

    return
}

# ---------------------------------------------------------------- 3. 有 Key：API 上传

Add-Type -AssemblyName System.Net.Http

Write-Host ''
Write-Host '=== 上传到 VirusTotal ===' -ForegroundColor Cyan

$http = New-Object System.Net.Http.HttpClient
$http.Timeout = [TimeSpan]::FromSeconds(600)
$null = $http.DefaultRequestHeaders.TryAddWithoutValidation('x-apikey', $ApiKey)

$stream = [System.IO.File]::OpenRead($artifact.FullName)
$multipart = New-Object System.Net.Http.MultipartFormDataContent

try {
    $fileContent = New-Object System.Net.Http.StreamContent($stream)
    $fileContent.Headers.ContentType = [System.Net.Http.Headers.MediaTypeHeaderValue]::Parse('application/octet-stream')
    $multipart.Add($fileContent, 'file', $artifact.Name)

    $response = $http.PostAsync('https://www.virustotal.com/api/v3/files', $multipart).GetAwaiter().GetResult()
    $body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $status = [int]$response.StatusCode
}
finally {
    $multipart.Dispose()
    $stream.Dispose()
    $http.Dispose()
}

if ($status -eq 401) {
    Write-Host 'VirusTotal 返回 401：API Key 无效或未被接受。' -ForegroundColor Red
    Write-Host '请在 https://www.virustotal.com/gui/my-apikey 复制正确的 Key 后重试。'
    exit 1
}

if ($status -eq 429) {
    Write-Host 'VirusTotal 返回 429：请求过于频繁（公共 API 限制 4 次/分钟）。稍后重试。' -ForegroundColor Yellow
    exit 1
}

if ($status -lt 200 -or $status -ge 300) {
    Write-Host ("上传失败：HTTP {0}" -f $status) -ForegroundColor Red
    Write-Host $body
    exit 1
}

$json = $body | ConvertFrom-Json
$analysisId = $json.data.id
if ([string]::IsNullOrWhiteSpace($analysisId)) {
    Write-Host '上传成功但未拿到分析 ID，响应：' -ForegroundColor Red
    Write-Host $body
    exit 1
}

Write-Host ("  已提交，分析 ID：{0}" -f $analysisId)
Write-Host '  等待分析完成...' -NoNewline

$headers = @{ 'x-apikey' = $ApiKey }
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$analysis = $null

while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 5
    Write-Host '.' -NoNewline

    try {
        $analysis = Invoke-RestMethod -Uri "https://www.virustotal.com/api/v3/analyses/$analysisId" -Headers $headers -Method Get -TimeoutSec 30
    }
    catch {
        continue
    }

    if ($analysis.data.attributes.status -eq 'completed') {
        break
    }
}

Write-Host ''

if ($null -eq $analysis -or $analysis.data.attributes.status -ne 'completed') {
    Write-Host '分析尚未完成（可稍后打开报告页查看）：' -ForegroundColor Yellow
    Write-Host ("  {0}" -f $reportUrl)
    return
}

$stats = $analysis.data.attributes.stats

Write-Host ''
Write-Host '=== 查杀结果 ===' -ForegroundColor Cyan
Write-Host ("  恶意      {0}" -f $stats.malicious) -ForegroundColor $(if ($stats.malicious -gt 0) { 'Red' } else { 'Green' })
Write-Host ("  可疑      {0}" -f $stats.suspicious) -ForegroundColor $(if ($stats.suspicious -gt 0) { 'Yellow' } else { 'Green' })
Write-Host ("  无害      {0}" -f $stats.harmless)
Write-Host ("  未检出    {0}" -f $stats.undetected)
Write-Host ''
Write-Host ("结果链接：{0}" -f $reportUrl) -ForegroundColor Green

if ($stats.malicious -gt 0) {
    Write-Host ''
    Write-Host '存在恶意判定，发布前请逐个核对引擎名称 —— BepInEx 类模组常见的是' -ForegroundColor Yellow
    Write-Host '通用启发式（如 "ILPack"/"BepInEx" 家族）误报，但也可能是真的被感染。'
    exit 2
}
