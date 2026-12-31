# 一次编译三系验证器（按顺序调用各子目录的 build.ps1）
# 用法：powershell -ExecutionPolicy Bypass -File build-all.ps1 [-Configuration Release]
# 默认只编译，不碰桌面上的运行目录；如需把 exe 复制到运行目录，显式加 -Deploy
#（-Deploy 时读取同目录 deploy.local.ps1 里的 $Deploy 映射）

param(
    [string]$Configuration = 'Release',
    [switch]$Deploy
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$suites = @('arcane', 'fire', 'frost')

$ok = @()
foreach ($s in $suites) {
    $script = Join-Path $root (Join-Path $s 'build.ps1')
    if (-not (Test-Path -LiteralPath $script)) { throw ('缺少子项目脚本：' + $script) }
    Write-Host ''
    Write-Host ('━━━ 编译 ' + $s + ' ━━━') -ForegroundColor Cyan
    & $script -Configuration $Configuration
    $ok += $s
}

# 可选：仅在显式 -Deploy 时部署到本机运行目录（默认不碰运行目录）
$deployConf = Join-Path $root 'deploy.local.ps1'
if ($Deploy -and (Test-Path -LiteralPath $deployConf)) {
    . $deployConf
    $deployMap = $DeployMap    # deploy.local.ps1 里的 $DeployMap 是「子项目名 → 运行目录」映射表
    if ($deployMap) {
        Write-Host ''
        Write-Host '━━━ 复制到运行目录 ━━━' -ForegroundColor Cyan
        foreach ($s in $ok) {
            $target = $deployMap[$s]
            if (-not $target) { continue }
            if (-not (Test-Path -LiteralPath $target)) { Write-Warning ('运行目录不存在，跳过：' + $target); continue }
            $src = Join-Path $root (Join-Path $s (Join-Path ('bin\' + $Configuration) '*.exe'))
            Copy-Item -Path $src -Destination $target -Force
            Write-Host ('  已复制 ' + $s + ' → ' + $target)
        }
    }
}

Write-Host ''
Write-Host ('全部完成：' + ($ok -join '、')) -ForegroundColor Green
