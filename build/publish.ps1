param(
    [string]$Version = "1.0.0",
    [string]$DotnetPath = "",
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if ([string]::IsNullOrWhiteSpace($DotnetPath)) {
    $local = Join-Path $env:USERPROFILE ".dotnet10\dotnet.exe"
    $DotnetPath = if (Test-Path $local) { $local } else { "dotnet" }
}

function Invoke-Dotnet {
    param([string[]]$Arguments)
    & $DotnetPath @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed: $($Arguments -join ' ')" }
}

$dist = Join-Path $root "dist"
$appDir = Join-Path $dist "app"
$personalStage = Join-Path $dist "_stage_personal"
$friendStage = Join-Path $dist "_stage_friend"
$sourceStage = Join-Path $dist "_stage_source"

Write-Host "== MicBoard publish ==" -ForegroundColor Cyan
Write-Host "dotnet: $DotnetPath"

if (-not $SkipBuild) {
    if (Test-Path $appDir) { Remove-Item $appDir -Recurse -Force }
    New-Item -ItemType Directory -Path $appDir -Force | Out-Null

    Invoke-Dotnet @(
        "publish", "src\MicBoard\MicBoard.csproj",
        "-c", "Release",
        "-r", "win-x64",
        "--self-contained", "true",
        "-p:PublishSingleFile=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:EnableCompressionInSingleFile=true",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
        "-p:Version=$Version",
        "-o", $appDir
    )
}

if (-not (Test-Path (Join-Path $appDir "MicBoard.exe"))) {
    throw "没有找到发布产物：$appDir\MicBoard.exe"
}

foreach ($stage in @($personalStage, $friendStage, $sourceStage)) {
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage -Force | Out-Null
}

function Copy-PackageCommon {
    param([string]$Stage, [switch]$IncludeSource)
    Copy-Item (Join-Path $appDir "*") $Stage -Recurse -Force
    Copy-Item (Join-Path $root "README.md") $Stage -Force
    if (Test-Path (Join-Path $root "LICENSE")) { Copy-Item (Join-Path $root "LICENSE") $Stage -Force }
    if (Test-Path (Join-Path $root "THIRD_PARTY_NOTICES.md")) { Copy-Item (Join-Path $root "THIRD_PARTY_NOTICES.md") $Stage -Force }
    Copy-Item (Join-Path $root "assets\快速上手.md") $Stage -Force
    Copy-Item (Join-Path $root "assets\VB-CABLE说明.txt") $Stage -Force

    $licenses = Join-Path $Stage "licenses"
    New-Item -ItemType Directory -Path $licenses -Force | Out-Null
    Copy-Item (Join-Path $root "assets\licenses\*") $licenses -Force

    $tools = Join-Path $Stage "tools\VB-CABLE"
    New-Item -ItemType Directory -Path $tools -Force | Out-Null
    Copy-Item (Join-Path $root "assets\vbcable\*") $tools -Recurse -Force

    $starter = Join-Path $Stage "示例音效包"
    New-Item -ItemType Directory -Path $starter -Force | Out-Null
    Copy-Item (Join-Path $root "assets\Starter.mbpack") $starter -Force

    if ($IncludeSource) {
        $source = Join-Path $Stage "source"
        New-Item -ItemType Directory -Path $source -Force | Out-Null
        Copy-Item (Join-Path $root "src\MicBoard") (Join-Path $source "MicBoard") -Recurse -Force
        Get-ChildItem (Join-Path $source "MicBoard") -Directory | Where-Object { $_.Name -in @("bin", "obj", ".vs") } | Remove-Item -Recurse -Force
        Copy-Item (Join-Path $root "MicBoard.slnx") $source -Force
        Copy-Item (Join-Path $root "build\publish.ps1") $source -Force
    }
}

Write-Host "== 组装个人整合包 ==" -ForegroundColor Cyan
Copy-PackageCommon -Stage $personalStage -IncludeSource
@"
MicBoard $Version · 个人整合包
================================

这个包包含：
- MicBoard.exe（自包含，无需安装 .NET）
- tools\VB-CABLE\ 官方 VB-CABLE 安装包（离线安装）
- 示例音效包
- 使用说明 / 快速上手 / 许可
- source\ 完整源码

首次使用请按《快速上手.md》操作。
"@ | Set-Content (Join-Path $personalStage "个人整合包说明.txt") -Encoding UTF8

Write-Host "== 组装解压直接使用版 ==" -ForegroundColor Cyan
Copy-PackageCommon -Stage $friendStage
@"
MicBoard $Version · 解压直接使用版
================================

这是一个可以直接发给朋友的完整运行包：
- 解压后双击 MicBoard.exe
- 先安装 tools\VB-CABLE\VBCABLE_Setup_x64.exe（管理员运行 + 重启）
- 游戏 / Discord 麦克风选 CABLE Output
- 详细步骤看《快速上手.md》

VB-CABLE 是 VB-Audio 的 Donationware，来源与捐赠说明见 tools\VB-CABLE\VB-CABLE说明.txt。
祝开黑愉快。
"@ | Set-Content (Join-Path $friendStage "解压直接使用版说明.txt") -Encoding UTF8

Write-Host "== 组装源码包 ==" -ForegroundColor Cyan
robocopy (Join-Path $root "src\MicBoard") (Join-Path $sourceStage "src\MicBoard") /E /XD bin obj .vs /NFL /NDL /NJH /NJS /NP | Out-Null
Copy-Item (Join-Path $root "MicBoard.slnx") $sourceStage -Force
Copy-Item (Join-Path $root "README.md") $sourceStage -Force
Copy-Item (Join-Path $root "LICENSE") $sourceStage -Force
Copy-Item (Join-Path $root "THIRD_PARTY_NOTICES.md") $sourceStage -Force
New-Item -ItemType Directory -Path (Join-Path $sourceStage "build") -Force | Out-Null
Copy-Item (Join-Path $root "build\publish.ps1") (Join-Path $sourceStage "build") -Force
Copy-Item (Join-Path $root "build\make_icon.py") (Join-Path $sourceStage "build") -Force
Copy-Item (Join-Path $root "build\make_samples.py") (Join-Path $sourceStage "build") -Force
Copy-Item (Join-Path $root "assets\licenses") (Join-Path $sourceStage "assets") -Recurse -Force
Copy-Item (Join-Path $root "assets\快速上手.md") (Join-Path $sourceStage "assets") -Force
Copy-Item (Join-Path $root "assets\VB-CABLE说明.txt") (Join-Path $sourceStage "assets") -Force
Copy-Item (Join-Path $root "assets\Starter.mbpack") (Join-Path $sourceStage "assets") -Force
Copy-Item (Join-Path $root "assets\vbcable") (Join-Path $sourceStage "assets") -Recurse -Force

$personalZip = Join-Path $dist "MicBoard-v$Version-win-x64-个人整合包.zip"
$friendZip = Join-Path $dist "MicBoard-v$Version-win-x64-解压直接使用版.zip"
$sourceZip = Join-Path $dist "MicBoard-v$Version-source.zip"
foreach ($zip in @($personalZip, $friendZip, $sourceZip)) {
    if (Test-Path $zip) { Remove-Item $zip -Force }
}

# 把运行文件的校验值放进包内（在压缩前写入）
$exeHash = (Get-FileHash (Join-Path $appDir "MicBoard.exe") -Algorithm SHA256).Hash
"$exeHash  MicBoard.exe" | Set-Content (Join-Path $personalStage "SHA256.txt") -Encoding UTF8
"$exeHash  MicBoard.exe" | Set-Content (Join-Path $friendStage "SHA256.txt") -Encoding UTF8
"# 源码包不包含 MicBoard.exe，请按 README 从源码构建。" | Set-Content (Join-Path $sourceStage "SHA256.txt") -Encoding UTF8

Write-Host "== 压缩 ==" -ForegroundColor Cyan
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($personalStage, $personalZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
[System.IO.Compression.ZipFile]::CreateFromDirectory($friendStage, $friendZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
[System.IO.Compression.ZipFile]::CreateFromDirectory($sourceStage, $sourceZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

$hashes = @()
foreach ($file in @(
    (Join-Path $appDir "MicBoard.exe"),
    $personalZip, $friendZip, $sourceZip
)) {
    if (Test-Path $file) {
        $hash = (Get-FileHash $file -Algorithm SHA256).Hash
        $hashes += "$hash  $(Split-Path $file -Leaf)"
    }
}
$hashes | Set-Content (Join-Path $dist "SHA256.txt") -Encoding UTF8

foreach ($stage in @($personalStage, $friendStage, $sourceStage)) {
    Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host ""
Write-Host "完成：" -ForegroundColor Green
Get-Item $personalZip, $friendZip, $sourceZip | Select-Object Name, @{n='MB';e={[math]::Round($_.Length/1MB,1)}} | Format-Table -AutoSize
Write-Host "SHA256: $dist\SHA256.txt"
