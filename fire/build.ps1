# 一键编译：不依赖 .NET SDK，只用系统自带的 .NET Framework 4.8 + Visual Studio 的 Roslyn 编译器
# 用法：powershell -ExecutionPolicy Bypass -File build.ps1   （产物在 bin\Release\）
# 注意：内置 APL 取自本仓库内的 12.2火v1.simc，逻辑名 FireApl.simc

param([string]$Configuration = 'Release')

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Set-Location -LiteralPath $root

$candidates = @(
    'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe',
    'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe',
    'C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe',
    'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe',
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$csc = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $csc) { throw '找不到 csc.exe：请安装 .NET Framework 4.8 或 Visual Studio 2022' }

$ref = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath $ref)) { $ref = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }

$outDir = Join-Path $root ('bin\' + $Configuration)
New-Item -ItemType Directory -Path $outDir -Force | Out-Null
$target = Join-Path $outDir '火法循环验证器_S3.exe'

# 内置 APL：只用仓库内这份，避免两份文件漂移
$apl = Join-Path $root '12.2火v1.simc'
if (-not (Test-Path -LiteralPath $apl)) { throw '找不到 12.2火v1.simc（内置 APL 源文件）' }
# 说明：APL 唯一源就是本仓库里的这份，改了重新编译即可；工具目录下那份是给 SimulationCraft 模拟用的，不要当编译输入

$args1 = @(
    '/nologo'
    '/target:winexe'
    '/platform:anycpu'
    '/langversion:latest'
    '/codepage:65001'
    '/utf8output'
    ('/out:' + $target)
    ('/resource:' + (Join-Path $root 'html_head.txt'))
    ('/resource:' + (Join-Path $root 'html_tail.txt'))
    ('/resource:' + $apl + ',FireApl.simc')
    ('/r:' + (Join-Path $ref 'mscorlib.dll'))
    ('/r:' + (Join-Path $ref 'System.dll'))
    ('/r:' + (Join-Path $ref 'System.Core.dll'))
    ('/r:' + (Join-Path $ref 'System.Drawing.dll'))
    ('/r:' + (Join-Path $ref 'System.Windows.Forms.dll'))
    ('/r:' + (Join-Path $ref 'System.IO.Compression.dll'))
    ('/r:' + (Join-Path $ref 'System.IO.Compression.FileSystem.dll'))
)
if ($Configuration -eq 'Release') { $args1 += '/optimize+' } else { $args1 += '/optimize-' }

$sources = Get-ChildItem -LiteralPath $root -Filter *.cs -File | Sort-Object Name | ForEach-Object { $_.FullName }

Write-Host ('编译器：' + $csc)
Write-Host ('输出：' + $target)

& $csc @args1 @sources
if ($LASTEXITCODE -ne 0) { throw ('编译失败，退出码 ' + $LASTEXITCODE) }

$ini = Join-Path $root 'wcl_config.ini.example'
if (Test-Path -LiteralPath $ini) { Copy-Item -LiteralPath $ini -Destination $outDir -Force }

$exe = Get-Item -LiteralPath $target
Write-Host ('编译成功：' + $exe.FullName + '（' + [math]::Round($exe.Length / 1KB, 1) + ' KB）')
Write-Host ('SHA256: ' + (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash)
