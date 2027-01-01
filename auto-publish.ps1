# 自动同步与发布：每天定时检查本机改动 → 有代码改动就编译 → 提交推送 → 打 tag → 发 Release
#
# 用法：
#   powershell -ExecutionPolicy Bypass -File auto-publish.ps1            # 正常执行
#   powershell -ExecutionPolicy Bypass -File auto-publish.ps1 -DryRun    # 只报告将做什么，不动仓库
#
# 规则：
#   1) 无改动 → 直接退出
#   2) 只有文档改动（README/LICENSE/脚本） → 只提交推送，不发 Release
#   3) 有代码或资源改动（.cs / .csproj / .simc / 报告模板） → 先编译，编译不过就中止；
#      编译通过则提交推送，打新 tag（沿用 v26.12.31.1 这种「v+年月日+当日序号」格式），发 Release 并附三个 zip
#
# 发布 Release 需要本目录下有 publish.config.local.ps1（已在 .gitignore 中），内容见 publish.config.example.ps1

[CmdletBinding()]
param(
    [switch]$DryRun
)

# 用 Continue：git 会把进度写到 stderr，5.1 下 Stop 会把 stderr 当成致命错误误中断
$ErrorActionPreference = 'Continue'
$root = $PSScriptRoot
$git = 'git'

# ---------- 日志 ----------
$logDir = Join-Path $root '_logs'
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
$logFile = Join-Path $logDir ('publish-' + (Get-Date -Format 'yyyyMMdd') + '.log')

function Log {
    param([string]$Msg)
    $line = '[' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '] ' + $Msg
    Add-Content -LiteralPath $logFile -Value $line -Encoding utf8
    Write-Host $line
}

# 跑一条 git 命令，把输出一并写进日志，返回「退出码 + 输出」供上层判断
function Run-Git {
    param([string[]]$GitArgs)
    $tmp = Join-Path $env:TEMP ('git_' + [guid]::NewGuid().ToString('N') + '.log')
    & $git @GitArgs *> $tmp
    $code = $LASTEXITCODE
    $out = ''
    if (Test-Path -LiteralPath $tmp) {
        $out = [IO.File]::ReadAllText($tmp)
        if ($out.Trim()) { Add-Content -LiteralPath $logFile -Value $out.TrimEnd() -Encoding utf8 }
        Remove-Item -LiteralPath $tmp -Force
    }
    return [pscustomobject]@{ Code = $code; Out = $out }
}

# 判断输出是否属于「连不上 GitHub」这类网络故障（可重试），而不是仓库状态问题
function Test-NetworkFailure {
    param([string]$Text)
    return ($Text -match 'Could not connect|Connection was reset|unable to access|timed out|Timeout|RPC failed|early EOF|Connection reset')
}

# 把文件清单归类：哪些子项目有代码/资源改动；根级公共文件单独标记
$script:CodePatterns = @('\.cs$', '\.csproj$', '\.simc$', '\.sln$', 'html_head\.txt$', 'html_tail\.txt$')
$script:AllSuites = @('arcane', 'fire', 'frost')

function Get-CodeScope {
    param([string[]]$Paths)
    $hitSuites = @()
    $rootLevel = $false
    foreach ($c in $Paths) {
        $isCode = $false
        foreach ($p in $script:CodePatterns) { if ($c -match $p) { $isCode = $true; break } }
        if (-not $isCode) { continue }
        $norm = $c -replace '\\', '/'
        $hit = $false
        foreach ($s in $script:AllSuites) {
            if ($norm -like ($s + '/*')) { if ($hitSuites -notcontains $s) { $hitSuites += $s }; $hit = $true; break }
        }
        if (-not $hit) { $rootLevel = $true }
    }
    return [pscustomobject]@{ HasCode = (($hitSuites.Count -gt 0) -or $rootLevel); Suites = $hitSuites; RootLevel = $rootLevel }
}

# PowerShell 5.1 默认可能用旧 TLS，GitHub API 必须 TLS1.2+
try { [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 } catch { }

Log '──────── 自动发布开始 ────────'
if ($DryRun) { Log '模式：DryRun（只报告，不提交/不推送/不发版）' }

# ---------- 配置 ----------
$cfgPath = Join-Path $root 'publish.config.local.ps1'
$Owner = ''
$Repo = ''
$Token = ''
if (Test-Path -LiteralPath $cfgPath) {
    . $cfgPath
    if ($GitHubOwner) { $Owner = $GitHubOwner }
    if ($GitHubRepo) { $Repo = $GitHubRepo }
    if ($GitHubToken) { $Token = $GitHubToken }
}
if (-not $Owner) { $Owner = 'highwawa11' }
if (-not $Repo) { $Repo = 'wow-mage-apl-validator' }

# GitHub API 请求头（只在有 token 时才用得上）
$headers = @{
    'Authorization'        = 'Bearer ' + $Token
    'Accept'               = 'application/vnd.github+json'
    'X-GitHub-Api-Version' = '2022-11-28'
    'User-Agent'           = 'wow-apl-validator-autopublish'
}

Push-Location -LiteralPath $root
try {
    # ---------- 是否有改动 ----------
    $status = @(& $git status --porcelain)
    if ($LASTEXITCODE -ne 0) { throw 'git status 失败，仓库可能有问题' }

    # 先与远端对齐：远端可能有人在网页上改过文件，不对齐会导致 push 被拒
    # 网络不通时不阻断本地提交，只在日志里记一笔，等推送阶段再重试
    $rf = Run-Git @('fetch', 'origin', 'main')
    if ($rf.Code -ne 0) {
        Log '⚠ fetch 失败（连不上 GitHub），跳过远端对齐，先把本地改动处理好，推送阶段再重试'
    } else {
        $behind = (& $git rev-list --count 'HEAD..origin/main').Trim()
        if ($behind -ne '0') {
            Log ('本地落后远端 ' + $behind + ' 个提交，先 rebase 对齐…')
            $rp0 = Run-Git @('pull', '--rebase', '--autostash', 'origin', 'main')
            if ($rp0.Code -ne 0) {
                & $git rebase --abort 2>$null | Out-Null
                if (Test-NetworkFailure $rp0.Out) {
                    Log '⚠ 对齐时网络中断，已结束 rebase 流程，继续按本地状态处理'
                } else {
                    Log '✗ rebase 发生冲突，已回滚，本次中止，请手动处理冲突'
                    exit 1
                }
            } else {
                Log '✓ 已与远端对齐'
                $status = @(& $git status --porcelain)
            }
        }
    }
    $ahead = (& $git rev-list --count 'origin/main..HEAD').Trim()

    $changed = @($status | ForEach-Object { ($_ -replace '^.{2}\s+', '').Trim('"') })
    if ($changed.Count -gt 0) { Log ('检测到 ' + $changed.Count + ' 个文件改动：') ; foreach ($c in $changed) { Log ('    ' + $c) } }

    # ---------- 判断是否属于代码/资源改动，并记录是哪一系 ----------
    $allSuites = $script:AllSuites
    $scope = Get-CodeScope -Paths $changed
    if ($status.Count -eq 0) { $scope = [pscustomobject]@{ HasCode = $false; Suites = @(); RootLevel = $false } }
    $hasCode = $scope.HasCode
    $codeSuites = @($scope.Suites)
    $rootLevelCode = $scope.RootLevel

    # ---------- 补发检测：上次有代码改动却没发成版（网络断、tag/上传失败），这次自动补 ----------
    $notesChanged = $changed
    if (-not $hasCode) {
        $lastTag = (& $git describe --tags --abbrev=0 2>$null)
        if ($lastTag) {
            $pendingFiles = @(& $git diff --name-only ($lastTag + '..HEAD') 2>$null)
            $pendingScope = Get-CodeScope -Paths $pendingFiles
            if ($pendingScope.HasCode) {
                Log ('⚠ ' + $lastTag + ' 之后有代码改动还没发版，本次补发')
                $hasCode = $true
                $codeSuites = @($pendingScope.Suites)
                $rootLevelCode = $pendingScope.RootLevel
                $notesChanged = @($pendingFiles | Where-Object { $_ -match ($script:CodePatterns -join '|') })
                foreach ($f in $notesChanged) { Log ('    待补发文件：' + $f) }
            }
        }
    }

    # ---------- 再一个补发场景：tag 已推上去但 Release 没建成（比如 token 权限不足），补建同一 tag 的 Release ----------
    $reuseTag = ''
    if (-not $hasCode -and $Token) {
        $lastTag2 = (& $git describe --tags --abbrev=0 2>$null)
        if ($lastTag2) {
            $relMissing = $false
            try {
                Invoke-RestMethod -Uri ("https://api.github.com/repos/$Owner/$Repo/releases/tags/" + [uri]::EscapeDataString($lastTag2)) -Headers $headers | Out-Null
            } catch {
                $st = 0
                try { $st = [int]$_.Exception.Response.StatusCode } catch { }
                if ($st -eq 404) { $relMissing = $true } else { Log ('⚠ 查询 ' + $lastTag2 + ' 的 Release 失败（HTTP ' + $st + '），跳过补建检查') }
            }
            if ($relMissing) {
                $tagDiff = @(& $git diff --name-only ($lastTag2 + '..HEAD') 2>$null)
                $tagScope = Get-CodeScope -Paths $tagDiff
                if ($tagScope.HasCode) {
                    Log ('⚠ ' + $lastTag2 + ' 这个 tag 之后代码又变了，不适合补建旧 tag 的包；留到下次正常发版')
                } else {
                    Log ('⚠ ' + $lastTag2 + ' 有 tag 但没有 Release，本次补建同一 tag 的 Release')
                    $reuseTag = $lastTag2
                    $hasCode = $true
                }
            }
        }
    }

    if ($status.Count -eq 0 -and $ahead -eq '0' -and -not $hasCode) {
        Log '没有改动，也无需推送或补发，结束'
        return
    }
    if ($status.Count -eq 0 -and $ahead -eq '0') { Log '本地无改动，仅补发已推送但未发版的代码改动' }

    if ($reuseTag) { Log '改动类型：补建 Release（复用已有 tag）' }
    else { Log ('改动类型：' + $(if ($hasCode) { '含代码/资源（' + $(if ($rootLevelCode) { '根级公共文件' } else { $codeSuites -join '、' }) + '）' } else { '仅文档' })) }

    # ---------- 编译（仅在有代码改动时） ----------
    if ($hasCode) {
        Log '开始编译三系…'
        # 只编译，不传 -Deploy：自动化绝不覆盖桌面上的三个运行目录
        $buildOut = & (Join-Path $root 'build-all.ps1') 2>&1
        $buildOut | ForEach-Object { Add-Content -LiteralPath $logFile -Value $_ -Encoding utf8 }
        if ($LASTEXITCODE -ne 0 -or ($buildOut -join "`n") -match '编译失败') {
            Log '✗ 编译失败，已中止（未提交、未发版），请查看上面的编译输出'
            exit 1
        }
        Log '✓ 编译通过'
    }

    if ($DryRun) {
        Log '[DryRun] 将执行的下一步：git add -A → commit → push'
        if ($hasCode) {
            $dryLabel = if ($codeSuites.Count -ge 3) { '三系' } elseif ($rootLevelCode) { '根级公共文件' } else { $codeSuites -join '、' }
            Log ('[DryRun] 将打新 tag 并发 Release（三个 zip 全量上传，说明里标注：' + $dryLabel + ' 有改动）')
        }
        Log '──────── DryRun 结束 ────────'
        return
    }

    # ---------- 提交并推送 ----------
    & $git add -A
    $msg = '自动同步 ' + (Get-Date -Format 'yyyy-MM-dd HH:mm')
    if ($changed.Count -gt 0) { $msg = $msg + '（' + $changed.Count + ' 个文件）' }
    & $git commit -m $msg --quiet
    if ($LASTEXITCODE -ne 0) { Log '没有可提交的变更（可能只有未跟踪的空目录），继续' } else { Log ('✓ 已提交：' + $msg) }

    # ---------- 推送到 GitHub（网络不稳时重试 3 次，退避 20/40 秒） ----------
    $env:GIT_TERMINAL_PROMPT = '0'
    $pushed = $false
    for ($try = 1; $try -le 3; $try++) {
        $r = Run-Git @('push', 'origin', 'main')
        if ($r.Code -eq 0) { $pushed = $true; break }

        if (Test-NetworkFailure $r.Out) {
            if ($try -lt 3) {
                $wait = 20 * $try
                Log ('⚠ 第 ' + $try + ' 次推送失败：连不上 GitHub（网络问题），' + $wait + ' 秒后重试…')
                Start-Sleep -Seconds $wait
                continue
            }
            Log '✗ 连续 3 次推送失败（网络连不上 GitHub）。代码已提交在本地，下次运行会自动补推、补发版'
            return
        }

        # 不是网络问题 → 多半是远端有新提交，先对齐再重试
        Log 'push 被拒，尝试与远端对齐后重试…'
        $rf2 = Run-Git @('fetch', 'origin', 'main')
        if ($rf2.Code -ne 0) { Log '✗ 对齐失败：连不上 GitHub，本次中止，本地提交已保留'; return }
        $behind2 = (& $git rev-list --count 'HEAD..origin/main').Trim()
        if ($behind2 -eq '0') { Log '✗ 远端无新提交但 push 仍被拒（检查权限/分支保护），本地提交已保留'; return }
        $rp2 = Run-Git @('pull', '--rebase', '--autostash', 'origin', 'main')
        if ($rp2.Code -ne 0) {
            & $git rebase --abort 2>$null | Out-Null
            if (Test-NetworkFailure $rp2.Out) { Log '⚠ 对齐时网络中断，本次中止，本地提交已保留'; return }
            Log '✗ rebase 冲突，已回滚，本地提交保留，请手动处理 conflict'; return
        }
        Log '✓ 已与远端对齐，重试推送'
    }
    if (-not $pushed) { Log '✗ 推送未成功，本地提交保留'; return }
    Log '✓ 已推送到 GitHub'

    if (-not $hasCode) { Log '仅文档改动，不发 Release，结束'; return }

    if (-not $Token) {
        Log '⚠ 未配置 GitHub token（publish.config.local.ps1 里的 $GitHubToken）'
        Log '  本次只推送代码：不打 tag、不发 Release，避免出现「有 tag 却没版本」的半成品'
        Log '  填好 token 后，下次有代码改动时会自动打 tag 并发布'
        Log '──────── 结束 ────────'
        return
    }

    # ---------- 计算新版本号（沿用现有风格：v26.12.31.1 = v + 年月日 + 当日第几次） ----------
    if ($reuseTag) {
        $tag = $reuseTag
        Log ('复用已有 tag：' + $tag + '（不再新建 tag）')
    } else {
        & $git fetch origin --tags --quiet 2>$null | Out-Null
        $datePart = Get-Date -Format 'yy.MM.dd'
        $prefix = 'v' + $datePart + '.'
        $sameDay = @(& $git tag --list ($prefix + '*'))
        $n = 1
        if ($sameDay.Count -gt 0) {
            $maxN = 0
            foreach ($t in $sameDay) {
                $seg = $t.Substring($prefix.Length)
                if ($seg -match '^\d+$' -and [int]$seg -gt $maxN) { $maxN = [int]$seg }
            }
            $n = $maxN + 1
        }
        $tag = $prefix + $n
        Log ('本次版本：' + $tag)
    }

    # ---------- 打包 ----------
    $relDir = Join-Path $root '_release'
    New-Item -ItemType Directory -Path $relDir -Force | Out-Null
    $zips = @()
    foreach ($suite in @('arcane', 'fire', 'frost')) {
        $bin = Join-Path $root (Join-Path $suite 'bin\Release')
        if (-not (Test-Path -LiteralPath $bin)) { throw ('缺少编译产物目录：' + $bin) }
        $zipName = 'wow-' + $suite + '-apl-validator-' + $tag + '-win64.zip'
        $zipPath = Join-Path $relDir $zipName
        if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
        Compress-Archive -Path (Join-Path $bin '*') -DestinationPath $zipPath -Force
        $zips += $zipPath
        Log ('✓ 打包 ' + $zipName)
    }

    # ---------- 打 tag（网络不稳时重试） ----------
    if ($reuseTag) {
        Log ('跳过打 tag：复用已存在的 ' + $tag)
    } else {
        & $git tag $tag
        $tagPushed = $false
        for ($try = 1; $try -le 3; $try++) {
            $rt = Run-Git @('push', 'origin', $tag)
            if ($rt.Code -eq 0) { $tagPushed = $true; break }
            if ($try -lt 3) { Log ('⚠ tag 推送失败（第 ' + $try + ' 次），10 秒后重试…'); Start-Sleep -Seconds 10 }
        }
        if (-not $tagPushed) { Log ('✗ tag 推送失败：' + $tag + '；Release 仍会尝试创建，失败则下次补') }
    }

    # ---------- 发 Release ----------
    $suiteLabel = @{ arcane = 'arcane（奥法）'; fire = 'fire（火法）'; frost = 'frost（冰法）' }
    $changedLabels = @()
    foreach ($s in $codeSuites) { $changedLabels += $suiteLabel[$s] }
    $untouchedLabels = @()
    foreach ($s in $allSuites) { if ($codeSuites -notcontains $s) { $untouchedLabels += $suiteLabel[$s] } }

    $notes = @()
    $notes += '自动化发布：' + (Get-Date -Format 'yyyy-MM-dd HH:mm')
    $notes += ''
    if ($reuseTag) {
        $notes += ('**补建 Release**：代码状态与已存在的 tag ' + $reuseTag + ' 一致，三系包为同源码编译产物。')
    } elseif ($changedLabels.Count -ge $allSuites.Count) {
        $notes += '**本次代码改动：三系均有改动**，三系均为本次新编译产物。'
    } elseif ($rootLevelCode) {
        $notes += '**本次代码改动：根级公共文件（解决方案/构建配置）**，三系均为本次新编译产物。'
    } else {
        $notes += ('**本次代码改动：' + ($changedLabels -join '、') + '**')
        if ($untouchedLabels.Count -gt 0) {
            $notes += ($untouchedLabels -join '、') + ' 本次未改代码，包内为同源码重编产物（功能与上一版一致）。'
        }
    }
    $notes += ''
    $notes += '本次改动文件：'
    foreach ($c in $notesChanged) { $notes += ('- ' + $c) }
    $notes += ''
    $notes += '附件：三系各自的 win64 包（含 exe 与 wcl_config.ini.example）。为保持版本快照完整，三系一律全量上传。'
    $bodyJson = @{ tag_name = $tag; name = $tag; body = ($notes -join "`n"); draft = $false; prerelease = $false } | ConvertTo-Json -Depth 4

    # GitHub API 调用：网络类错误重试，凭据/参数类错误（401/403/404/422）立即失败
    function Invoke-GitHub {
        param([string]$Uri, [byte[]]$Body, [string]$ContentType, [int]$MaxTry = 3)
        for ($i = 1; $i -le $MaxTry; $i++) {
            try {
                return Invoke-RestMethod -Method Post -Uri $Uri -Headers $headers -Body $Body -ContentType $ContentType
            } catch {
                $status = 0
                try { $status = [int]$_.Exception.Response.StatusCode } catch { }
                if ($status -eq 401 -or $status -eq 403 -or $status -eq 404 -or $status -eq 422) { throw }
                if ($i -lt $MaxTry) {
                    Log ('⚠ GitHub 请求失败（第 ' + $i + ' 次）：' + $_.Exception.Message + '，' + (10 * $i) + ' 秒后重试…')
                    Start-Sleep -Seconds (10 * $i)
                } else { throw }
            }
        }
    }

    try {
        $rel = Invoke-GitHub -Uri ("https://api.github.com/repos/$Owner/$Repo/releases") `
            -Body ([Text.Encoding]::UTF8.GetBytes($bodyJson)) -ContentType 'application/json; charset=utf-8'
        Log ('✓ Release 已创建：' + $rel.html_url)
        foreach ($z in $zips) {
            $name = [uri]::EscapeDataString((Split-Path $z -Leaf))
            $bytes = [IO.File]::ReadAllBytes($z)
            Invoke-GitHub -Uri ("https://uploads.github.com/repos/$Owner/$Repo/releases/" + $rel.id + '/assets?name=' + $name) `
                -Body $bytes -ContentType 'application/zip' | Out-Null
            Log ('✓ 已上传附件：' + (Split-Path $z -Leaf))
        }
        Log '──────── 自动发布完成 ────────'
    } catch {
        $st3 = 0
        try { $st3 = [int]$_.Exception.Response.StatusCode } catch { }
        Log ('✗ Release 创建/上传失败（HTTP ' + $st3 + '）：' + $_.Exception.Message)
        if ($_.ErrorDetails) { Log ('  详情：' + $_.ErrorDetails.Message) }
        if ($st3 -eq 403 -or $st3 -eq 401) {
            Log '  这是 token 权限问题，不是脚本问题。修法二选一：'
            Log '    A. fine-grained token：打开该 token 的编辑页 → Repository access 勾选本仓库 → Repository permissions 里把 Contents 设为 Read and write'
            Log '    B. 换 classic token：Settings → Developer settings → Tokens (classic)，勾选 repo 权限'
            Log '  改完 token 后重跑本脚本即可：tag 已存在时会自动补建 Release，不会重复打 tag'
        } else {
            Log '代码与 tag 已推送，可在网页手动补发 Release'
        }
        exit 1
    }
} catch {
    Log ('✗ 异常：' + $_.Exception.Message)
    exit 1
} finally {
    Pop-Location
}
