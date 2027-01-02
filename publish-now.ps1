# 主动更新（立即发布）：立刻检查本机改动 → 编译 → 提交推送 → 打 tag → 发 Release
# 跟每天 12:30 的计划任务跑的是同一套流程（auto-publish.ps1），区别只是由你手动触发。
#
# 用法（在本目录下，或在任意位置指定完整路径）：
#   powershell -NoProfile -ExecutionPolicy Bypass -File publish-now.ps1           # 先列改动，确认后立即发布
#   powershell -NoProfile -ExecutionPolicy Bypass -File publish-now.ps1 -Yes      # 不询问，直接发布
#   powershell -NoProfile -ExecutionPolicy Bypass -File publish-now.ps1 -DryRun   # 只看会提交哪些文件，不动仓库
#
# 在 PowerShell 窗口里也可以直接：  ./publish-now.ps1

[CmdletBinding()]
param(
    [switch]$Yes,
    [switch]$DryRun
)

$ErrorActionPreference = 'Continue'
$root = $PSScriptRoot
$git = 'git'
$auto = Join-Path $root 'auto-publish.ps1'

function Say {
    param([string]$Msg, [string]$Color = 'Gray')
    Write-Host $Msg -ForegroundColor $Color
}

Say '════════ 主动更新（立即发布） ════════' 'Cyan'
Say ('仓库：' + $root)

if (-not (Test-Path -LiteralPath $auto)) {
    Say '✗ 同目录下找不到 auto-publish.ps1，请把本脚本放在仓库根目录' 'Red'
    exit 1
}
$cfg = Join-Path $root 'publish.config.local.ps1'
if (-not (Test-Path -LiteralPath $cfg)) {
    Say '✗ 缺少 publish.config.local.ps1（里面是 GitHub token），发不了 Release。' 'Red'
    Say '   可复制 publish.config.example.ps1 改名为 publish.config.local.ps1 后填 token。' 'Red'
    exit 1
}

# ---------- 列出本次会提交的改动 ----------
Push-Location -LiteralPath $root
try {
    $status = @(& $git status --porcelain)
} finally {
    Pop-Location
}
$files = @($status | ForEach-Object { ($_ -replace '^.{2}\s+', '').Trim('"') })

if ($files.Count -eq 0) {
    Say '本地没有未提交的改动（若上次有积压未发版，脚本会自动补发）。' 'Yellow'
} else {
    Say ('待提交改动 ' + $files.Count + ' 个文件：')
    foreach ($f in $files) { Say ('    ' + $f) }
}

# ---------- 判定是否会编译并发版 ----------
$codePatterns = @('\.cs$', '\.csproj$', '\.simc$', '\.sln$', 'html_head\.txt$', 'html_tail\.txt$')
$suites = @('arcane', 'fire', 'frost')
$labels = @{ arcane = 'arcane（奥法）'; fire = 'fire（火法）'; frost = 'frost（冰法）' }
$hit = @()
$rootLevel = $false
foreach ($f in $files) {
    $isCode = $false
    foreach ($p in $codePatterns) { if ($f -match $p) { $isCode = $true; break } }
    if (-not $isCode) { continue }
    $norm = $f -replace '\\', '/'
    $matched = $false
    foreach ($s in $suites) {
        if ($norm -like ($s + '/*')) { if ($hit -notcontains $s) { $hit += $s }; $matched = $true; break }
    }
    if (-not $matched) { $rootLevel = $true }
}

if ($hit.Count -ge 3) {
    Say '判定：三系都有代码改动 → 编译三系 + 发新版 Release' 'Green'
} elseif ($rootLevel) {
    Say '判定：根级公共文件（sln / 构建脚本等）有改动 → 编译三系 + 发新版 Release' 'Green'
} elseif ($hit.Count -gt 0) {
    $names = @($hit | ForEach-Object { $labels[$_] })
    Say ('判定：有代码改动（' + ($names -join '、') + '）→ 编译 + 发新版 Release') 'Green'
} else {
    Say '判定：只有文档/脚本改动 → 只提交推送，不发版' 'Yellow'
}

if ($DryRun) {
    Say ''
    Say '[DryRun] 到此为止：未编译、未提交、未推送、未发版。' 'Cyan'
    exit 0
}

# ---------- 确认 ----------
if (-not $Yes) {
    Say ''
    Say '注意：上面这些改动（包括你还在改、没改完的文件）会一起提交并发布。' 'Yellow'
    $ans = Read-Host '确认继续？直接回车=继续，输入 n=取消'
    if ($ans -match '^(n|N|no|NO)$') {
        Say '已取消，未做任何改动。' 'Yellow'
        exit 0
    }
}

# ---------- 执行 ----------
Say ''
Say '──────── 开始执行 auto-publish.ps1 ────────' 'Cyan'
& $auto
$rc = $LASTEXITCODE
Say ''
if ($rc -eq 0) { Say '✓ 流程正常结束' 'Green' } else { Say ('✗ 流程失败，退出码 ' + $rc + '（看上面的输出或日志）') 'Red' }

# ---------- 结果 ----------
$log = Join-Path $root ('_logs\publish-' + (Get-Date -Format 'yyyyMMdd') + '.log')
if (Test-Path -LiteralPath $log) {
    $m = @(Select-String -LiteralPath $log -Pattern 'https://github\.com/\S+/releases/tag/\S+' | ForEach-Object { $_.Matches.Value })
    if ($m.Count -gt 0) { Say ('最新 Release：' + $m[$m.Count - 1]) 'Cyan' }
    Say ('日志：' + $log)
}

if (-not $Yes) { [void](Read-Host '按回车关闭') }
exit $rc
