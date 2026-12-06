<#
.SYNOPSIS
    构建 native/metasec-signer 的全平台原生动态库，并拷贝到 PhoenixReadApi/runtimes/<rid>/native/。

.EXAMPLE
    .\scripts\build-all.ps1
    .\scripts\build-all.ps1 -Rids win-x64,osx-arm64,linux-x64
    .\scripts\build-all.ps1 -Clean
#>
[CmdletBinding()]
param(
    [string[]]$Rids = @(
        'win-x64',
        'win-arm64',
        'linux-x64',
        'linux-arm64',
        'osx-x64',
        'osx-arm64'
    ),
    [ValidateSet('Release', 'RelWithDebInfo', 'Debug')]
    [string]$Configuration = 'Release',
    [switch]$Clean,
    [switch]$AllTargets,
    [string]$OutputRoot
)

$ErrorActionPreference = 'Stop'

$ProjectRoot = Split-Path -Parent $PSScriptRoot
if (-not $OutputRoot) {
    $OutputRoot = [System.IO.Path]::GetFullPath((Join-Path $ProjectRoot '..\..\PhoenixReadApi\runtimes'))
}

function Find-VsDevShell {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path $vswhere)) {
        throw "未找到 vswhere.exe: $vswhere"
    }
    $installPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if ($LASTEXITCODE -ne 0 -or -not $installPath) {
        throw '未找到已安装的 Visual Studio C++ 工具链'
    }
    $devShell = Join-Path $installPath 'Common7\Tools\Launch-VsDevShell.ps1'
    if (-not (Test-Path $devShell)) {
        throw "未找到 Launch-VsDevShell.ps1: $devShell"
    }
    return $devShell
}

$PlatformMap = @{
    'win-x64'     = @{ Type = 'msvc'; Arch = 'amd64'; Artifact = 'metasec_signer.dll' }
    'win-arm64'   = @{ Type = 'msvc'; Arch = 'arm64'; Artifact = 'metasec_signer.dll' }
    'linux-x64'   = @{ Type = 'zig';  Toolchain = 'cmake/Toolchain-zig-linux-x64.cmake';   Artifact = 'libmetasec_signer.so' }
    'linux-arm64' = @{ Type = 'zig';  Toolchain = 'cmake/Toolchain-zig-linux-arm64.cmake'; Artifact = 'libmetasec_signer.so' }
    'osx-x64'     = @{ Type = 'zig';  Toolchain = 'cmake/Toolchain-zig-osx-x64.cmake';     Artifact = 'libmetasec_signer.dylib' }
    'osx-arm64'   = @{ Type = 'zig';  Toolchain = 'cmake/Toolchain-zig-osx-arm64.cmake';   Artifact = 'libmetasec_signer.dylib' }
}

$VsDevShell = $null
$HostArch = switch ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture) {
    'X64'   { 'amd64' }
    'Arm64' { 'arm64' }
    'X86'   { 'x86' }
    default { 'amd64' }
}
$ShellExe = (Get-Process -Id $PID).Path
$Results = [System.Collections.Generic.List[object]]::new()

Push-Location $ProjectRoot
try {
    foreach ($rid in $Rids) {
        if (-not $PlatformMap.ContainsKey($rid)) {
            throw "不支持的 RID: $rid。可选值: $($PlatformMap.Keys -join ', ')"
        }

        $cfg = $PlatformMap[$rid]
        $buildDir = Join-Path $ProjectRoot "build/$rid"
        if ($Clean -and (Test-Path $buildDir)) {
            Write-Host "[$rid] 清理构建目录 $buildDir ..." -ForegroundColor DarkGray
            Remove-Item -Recurse -Force $buildDir
        }

        Write-Host "`n=== [$rid] 开始构建 ($Configuration) ===" -ForegroundColor Cyan

        $targetArgs = if ($AllTargets) { @() } else { @('--target', 'metasec_signer') }

        if ($cfg.Type -eq 'msvc') {
            if (-not $VsDevShell) {
                $VsDevShell = Find-VsDevShell
            }
            $arch = $cfg.Arch
            $targetArgStr = ($targetArgs -join ' ')
            # 在独立子进程中加载对应架构的 VsDevShell，避免多架构连续构建时 INCLUDE/LIB/PATH 串扰。
            $cmd = @"
`$ErrorActionPreference = 'Stop'
& '$VsDevShell' -Arch $arch -HostArch $HostArch -SkipAutomaticLocation | Out-Null
cmake -S '$ProjectRoot' -B '$buildDir' -G Ninja -DCMAKE_BUILD_TYPE=$Configuration -DMETASEC_EMBED_ASSETS=ON
if (`$LASTEXITCODE -ne 0) { exit `$LASTEXITCODE }
cmake --build '$buildDir' $targetArgStr
exit `$LASTEXITCODE
"@
            & $ShellExe -NoProfile -Command $cmd
            if ($LASTEXITCODE -ne 0) {
                throw "[$rid] 构建失败（退出码 $LASTEXITCODE）"
            }
        }
        else {
            $toolchain = Join-Path $ProjectRoot $cfg.Toolchain
            & cmake -S $ProjectRoot -B $buildDir -G Ninja "-DCMAKE_TOOLCHAIN_FILE=$toolchain" "-DCMAKE_BUILD_TYPE=$Configuration" "-DMETASEC_EMBED_ASSETS=ON"
            if ($LASTEXITCODE -ne 0) {
                throw "[$rid] CMake 配置失败（退出码 $LASTEXITCODE）"
            }
            & cmake --build $buildDir @targetArgs
            if ($LASTEXITCODE -ne 0) {
                throw "[$rid] 构建失败（退出码 $LASTEXITCODE）"
            }
        }

        $srcArtifact = Join-Path $buildDir $cfg.Artifact
        if (-not (Test-Path $srcArtifact)) {
            throw "[$rid] 未找到构建产物: $srcArtifact"
        }

        $destDir = Join-Path $OutputRoot "$rid\native"
        New-Item -ItemType Directory -Force -Path $destDir | Out-Null
        $destArtifact = Join-Path $destDir $cfg.Artifact
        Copy-Item -Force -Path $srcArtifact -Destination $destArtifact

        $size = (Get-Item $destArtifact).Length
        Write-Host "[$rid] 已拷贝 -> $destArtifact ($size 字节)" -ForegroundColor Green
        $Results.Add([pscustomobject]@{
            RID      = $rid
            Artifact = $destArtifact
            Size     = $size
        })
    }
}
finally {
    Pop-Location
}

Write-Host "`n=== 全部完成 ===" -ForegroundColor Green
$Results | Format-Table -AutoSize
