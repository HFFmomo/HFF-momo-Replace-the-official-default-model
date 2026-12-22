[CmdletBinding()]
param(
    [string]$ManifestUrl = 'https://raw.githubusercontent.com/HFFmomo/HFF-momo-Replace-the-official-default-model/main/manifest-v2.json',
    [string]$ManifestPath = '',
    [string]$RepoRoot = '',
    [string]$GameDir = '',
    [string]$StateRoot = '',
    [string]$LegacyStateRoot = '',
    [switch]$CheckOnly,
    [switch]$NoLaunch,
    [switch]$SkipProcessCheck,
    [switch]$Elevated
)

$ErrorActionPreference = 'Stop'
$LauncherVersion = '1.0.0'
$script:Manifest = $null
$script:RepoRootLocal = $null
$script:StagingDir = $null

function Write-Step([string]$Message, [string]$Color = 'Gray') {
    Write-Host ('[HFF-momo] ' + $Message) -ForegroundColor $Color
}

function Get-Prop($Object, [string]$Name, $Default = $null) {
    if ($null -eq $Object) { return $Default }
    $p = $Object.PSObject.Properties[$Name]
    if ($null -eq $p) { return $Default }
    return $p.Value
}

function Get-Sha256([string]$Path) {
    return (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash.ToUpperInvariant()
}

function Get-FullDir([string]$Path) {
    return [IO.Path]::GetFullPath($Path).TrimEnd('\')
}

function Get-GameProcesses([string]$Dir) {
    $found = @()
    $norm = Get-FullDir $Dir
    foreach ($p in @(Get-Process -Name 'Human' -ErrorAction SilentlyContinue)) {
        try {
            $path = $p.Path
            if ($path -and ((Get-FullDir (Split-Path -Parent $path)) -ieq $norm)) { $found += $p }
        } catch { }
    }
    return $found
}

function Find-GameDir {
    $roots = New-Object System.Collections.Generic.List[string]
    try {
        $s = [string](Get-ItemProperty -Path 'HKCU:\SOFTWARE\Valve\Steam' -ErrorAction Stop).SteamPath
        if ($s) { $roots.Add(($s -replace '/', '\')) }
    } catch { }
    foreach ($fallback in @('C:\Program Files (x86)\Steam', 'C:\Program Files\Steam')) {
        if ((Test-Path -LiteralPath $fallback) -and -not $roots.Contains($fallback)) { $roots.Add($fallback) }
    }
    $candidates = New-Object System.Collections.Generic.List[string]
    foreach ($r in $roots) {
        $vdf = Join-Path $r 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            $txt = [IO.File]::ReadAllText($vdf)
            foreach ($m in [regex]::Matches($txt, '(?m)^\s*"path"\s*"([^"]+)"')) {
                $p = $m.Groups[1].Value -replace '\\\\', '\'
                if (-not $candidates.Contains($p)) { $candidates.Add($p) }
            }
            foreach ($m in [regex]::Matches($txt, '(?m)^\s*"\d+"\s+"([A-Za-z]:[^"]+)"')) {
                $p = $m.Groups[1].Value -replace '\\\\', '\'
                if (-not $candidates.Contains($p)) { $candidates.Add($p) }
            }
        }
        if (-not $candidates.Contains($r)) { $candidates.Add($r) }
    }
    foreach ($c in $candidates) {
        $g = Join-Path $c 'steamapps\common\Human Fall Flat'
        if (Test-Path -LiteralPath (Join-Path $g 'Human.exe')) { return Get-FullDir $g }
    }
    return $null
}

function Add-CacheBuster([string]$Url) {
    if ($Url -notmatch '^https://') { return $Url }
    $sep = '?'
    if ($Url.Contains('?')) { $sep = '&' }
    return $Url + $sep + 'cb=' + [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() + [guid]::NewGuid().ToString('N').Substring(0, 6)
}

function Get-TextFromUrl([string]$Url) {
    Add-Type -AssemblyName System.Net
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $client = New-Object System.Net.WebClient
    $client.Encoding = [Text.Encoding]::UTF8
    $client.Headers.Add('User-Agent', 'HFFMomoLauncher/' + $LauncherVersion)
    $client.CachePolicy = New-Object System.Net.Cache.RequestCachePolicy([System.Net.Cache.RequestCacheLevel]::NoCache)
    try { return $client.DownloadString((Add-CacheBuster $Url)) } finally { $client.Dispose() }
}

function Get-RemoteFile([string]$Source, [string]$Destination) {
    $dir = Split-Path -Parent $Destination
    [void][IO.Directory]::CreateDirectory($dir)
    if ($Source -notmatch '^https://') {
        if (-not (Test-Path -LiteralPath $Source)) { throw ('本地仓库缺少文件：' + $Source) }
        Copy-Item -LiteralPath $Source -Destination $Destination -Force
        return
    }
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $client = New-Object System.Net.WebClient
    $client.Headers.Add('User-Agent', 'HFFMomoLauncher/' + $LauncherVersion)
    $client.CachePolicy = New-Object System.Net.Cache.RequestCachePolicy([System.Net.Cache.RequestCacheLevel]::NoCache)
    try { $client.DownloadFile((Add-CacheBuster $Source), $Destination) } finally { $client.Dispose() }
}

function Resolve-SourcePath([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) { throw '清单资源路径为空。' }
    if ($Path -match '^https://') { return $Path }
    if ($Path -match '^[A-Za-z][A-Za-z0-9+.-]*:') { throw ('不支持的资源地址协议：' + $Path) }
    $p = $Path -replace '/', '\'
    if ($p.StartsWith('\') -or [IO.Path]::IsPathRooted($p)) { throw ('资源路径不能是绝对路径：' + $Path) }
    foreach ($seg in $p.Split('\')) {
        if ($seg -eq '' -or $seg -eq '.' -or $seg -eq '..') { throw ('资源路径含非法段：' + $Path) }
    }
    if ($script:RepoRootLocal) {
        $full = [IO.Path]::GetFullPath((Join-Path $script:RepoRootLocal $p))
        if (-not $full.StartsWith($script:RepoRootLocal + '\', [StringComparison]::OrdinalIgnoreCase)) { throw ('资源路径越出本地仓库：' + $Path) }
        return $full
    }
    $base = [string]$script:Manifest.baseUrl
    if ($base -notmatch '^https://') { throw 'manifest.baseUrl 必须是 https:// 地址。' }
    if (-not $base.EndsWith('/')) { $base += '/' }
    return $base + ($p -replace '\\', '/')
}

function Resolve-TargetPath([string]$Target) {
    if ([string]::IsNullOrWhiteSpace($Target)) { throw '清单目标路径为空。' }
    $t = $Target -replace '/', '\'
    if ($t.StartsWith('\') -or $t -match '^[A-Za-z]:' -or [IO.Path]::IsPathRooted($t)) { throw ('拒绝绝对目标路径：' + $Target) }
    foreach ($seg in $t.Split('\')) {
        if ($seg -eq '' -or $seg -eq '.' -or $seg -eq '..') { throw ('目标路径含非法段：' + $Target) }
    }
    if ($t -notmatch '^Human_Data\\') { throw ('只允许写入 Human_Data 目录内：' + $Target) }
    $lower = $t.ToLowerInvariant()
    foreach ($bad in @('\yxmod', '\winhttp', '\doorstop', '\bepinex', '\dinput8', '\version.dll')) {
        if ($lower.Contains($bad)) { throw ('目标路径与 YxMod 或代理加载文件冲突，已拒绝：' + $Target) }
    }
    $name = [IO.Path]::GetFileName($t)
    if ($name -match '^(?i:winhttp|version|dinput8|dxgi|dsound|yxmod.*)\.dll$' -or $name -match '^(?i:yxmod.*)$') {
        throw ('拒绝写入受保护文件名：' + $Target)
    }
    $full = [IO.Path]::GetFullPath((Join-Path $script:GameDirFull $t))
    $rootPrefix = $script:GameDirFull + '\'
    if (-not $full.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw ('目标路径越出游戏目录：' + $Target) }
    return $full
}

function Test-DirWritable([string]$Dir) {
    # 只探测最近一层已存在目录，不在预检/下载阶段提前创建游戏目录
    $probeDir = $Dir
    $guard = 0
    while (-not (Test-Path -LiteralPath $probeDir)) {
        $parent = Split-Path -Parent $probeDir
        if (-not $parent -or $parent -eq $probeDir -or $guard -gt 32) { return $false }
        $probeDir = $parent
        $guard++
    }
    try {
        $probe = Join-Path $probeDir ('.hffmomo_probe_' + [guid]::NewGuid().ToString('N') + '.tmp')
        [IO.File]::WriteAllBytes($probe, [byte[]](1))
        Remove-Item -LiteralPath $probe -Force
        return $true
    } catch { return $false }
}

function Copy-FileVerified([string]$Source, [string]$Destination, [string]$Sha256) {
    $dir = Split-Path -Parent $Destination
    [void][IO.Directory]::CreateDirectory($dir)
    $tmp = Join-Path $dir ('.hffmomo_' + [guid]::NewGuid().ToString('N') + '.tmp')
    try {
        [IO.File]::Copy($Source, $tmp, $true)
        $h = Get-Sha256 $tmp
        if ($h -ne $Sha256) { throw ('暂存副本哈希异常：' + $Destination) }
        [IO.File]::Copy($tmp, $Destination, $true)
    } finally {
        if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue }
    }
}

function Test-IsAdmin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $p = New-Object Security.Principal.WindowsPrincipal($id)
    return $p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Quote-Arg([string]$Value) {
    return '"' + ($Value -replace '"', '\"') + '"'
}

function Invoke-Main {
    if ($ManifestPath) { $ManifestPath = [IO.Path]::GetFullPath($ManifestPath) }
    if ($RepoRoot) { $script:RepoRootLocal = [IO.Path]::GetFullPath($RepoRoot).TrimEnd('\') }
    if (-not $StateRoot) { $StateRoot = Join-Path $env:LOCALAPPDATA 'HFFMomo' }
    $StateRoot = [IO.Path]::GetFullPath($StateRoot).TrimEnd('\')
    if (-not $LegacyStateRoot) { $LegacyStateRoot = Join-Path $env:LOCALAPPDATA 'KipfelHFF' }
    $LegacyStateRoot = [IO.Path]::GetFullPath($LegacyStateRoot).TrimEnd('\')
    $stateFile = Join-Path $StateRoot 'state.json'

    # 1. 读取仓库清单（每次带 cache-buster，确保不是旧缓存）
    try {
        if ($ManifestPath) {
            $raw = [IO.File]::ReadAllText($ManifestPath, [Text.Encoding]::UTF8)
        } else {
            $raw = Get-TextFromUrl $ManifestUrl
        }
        $manifest = $raw | ConvertFrom-Json
    } catch {
        throw ('获取仓库清单失败：' + $_.Exception.Message)
    }
    if ($null -eq $manifest) { throw '仓库清单为空。' }
    $script:Manifest = $manifest
    if ([int](Get-Prop $manifest 'schema' 0) -ne 1) { throw ('不支持的清单 schema：' + [string](Get-Prop $manifest 'schema' '空')) }
    if (-not $ManifestPath -and -not $script:RepoRootLocal -and ([string](Get-Prop $manifest 'baseUrl' '')) -notmatch '^https://') {
        throw 'manifest.baseUrl 必须是 https:// 地址。'
    }

    # 2. 找游戏并检查版本
    if (-not $GameDir) { $GameDir = Find-GameDir }
    if (-not $GameDir -or -not (Test-Path -LiteralPath (Join-Path $GameDir 'Human.exe'))) {
        throw '找不到 Human Fall Flat。请用 -GameDir 指定游戏根目录（包含 Human.exe 的目录）。'
    }
    $GameDir = Get-FullDir $GameDir
    $script:GameDirFull = $GameDir
    $buildFile = Join-Path $GameDir 'BuildVersion.txt'
    if (-not (Test-Path -LiteralPath $buildFile)) { throw ('找不到 BuildVersion.txt：' + $buildFile) }
    $localBuild = ([IO.File]::ReadAllText($buildFile)).Trim()
    $wantBuild = [string](Get-Prop $manifest 'gameBuild' '')
    if ($localBuild -ne $wantBuild) { throw ('游戏版本不匹配：本机 ' + $localBuild + '，仓库要求 ' + $wantBuild + '。为安全起见未部署，请等待仓库更新适配。') }

    # 3. 校验清单并展开文件计划
    $packages = @(Get-Prop $manifest 'packages' @())
    if ($packages.Count -eq 0) { throw '清单没有 packages。' }
    $plan = @()
    $seen = @{}
    foreach ($pkg in $packages) {
        $pkgId = [string](Get-Prop $pkg 'id' '')
        if (-not $pkgId) { throw '清单存在缺少 id 的 package。' }
        $files = @(Get-Prop $pkg 'files' @())
        if ($files.Count -eq 0) { throw ('package 没有文件：' + $pkgId) }
        foreach ($f in $files) {
            $sha = ([string](Get-Prop $f 'sha256' '')).ToUpperInvariant()
            if ($sha -notmatch '^[0-9A-F]{64}$') { throw ('文件 sha256 非 64 位十六进制：' + $pkgId) }
            $size = [int64](Get-Prop $f 'size' -1)
            if ($size -lt 0) { throw ('文件 size 非法：' + $pkgId) }
            $tgtRaw = [string](Get-Prop $f 'target' '')
            $full = Resolve-TargetPath $tgtRaw
            $tgt = $tgtRaw -replace '/', '\'
            $key = $full.ToLowerInvariant()
            if ($seen.ContainsKey($key)) { throw ('清单重复目标：' + $tgt) }
            $seen[$key] = $true
            $srcPath = [string](Get-Prop $f 'path' '')
            [void](Resolve-SourcePath $srcPath)
            $plan += [pscustomobject]@{
                PackageId = $pkgId; PackageTitle = [string](Get-Prop $pkg 'title' $pkgId); Kind = [string](Get-Prop $pkg 'kind' '');
                Target = $tgt; FullPath = $full; Sha256 = $sha; Size = $size; Path = $srcPath;
                CurrentHash = $null; Status = ''; StagedFile = $null
            }
        }
    }
    $asm = Get-Prop $manifest 'assembly' $null
    if ($null -eq $asm) { throw '清单缺少 assembly 段。' }
    $asmTargetRaw = [string](Get-Prop $asm 'target' '')
    $asmFull = Resolve-TargetPath $asmTargetRaw
    $origHash = ([string](Get-Prop $asm 'originalSha256' '')).ToUpperInvariant()
    if ($origHash -notmatch '^[0-9A-F]{64}$') { throw 'manifest.assembly.originalSha256 非法。' }
    $origUrlPath = [string](Get-Prop $asm 'originalUrl' '')
    if ($origUrlPath) { [void](Resolve-SourcePath $origUrlPath) }
    $asmEntries = @($plan | Where-Object { $_.FullPath -ieq $asmFull })
    if ($asmEntries.Count -ne 1) { throw '清单的 packages 必须且只能列出一个 assembly.target（Assembly-CSharp.dll）。' }

    # 4. 检查游戏是否正在运行
    if (-not $CheckOnly -and -not $SkipProcessCheck) {
        $running = @(Get-GameProcesses $GameDir)
        if ($running.Count -gt 0) { throw ('游戏正在运行（PID ' + ($running[0].Id) + '），请先正常退出游戏再运行启动器。') }
    }

    # 5. 读取新状态与旧版安装状态（只读）
    $prevState = $null
    if (Test-Path -LiteralPath $stateFile) {
        try { $prevState = [IO.File]::ReadAllText($stateFile, [Text.Encoding]::UTF8) | ConvertFrom-Json } catch { throw ('本地 state.json 无法解析：' + $stateFile) }
        if ([int](Get-Prop $prevState 'schema' 0) -ne 1) { throw '本地 state.json 版本不受支持。' }
        $sg = [string](Get-Prop $prevState 'gameDir' '')
        if ($sg -and ((Get-FullDir $sg) -ine $GameDir)) { throw ('本地状态属于另一个游戏目录：' + $sg + '。为避免误操作已停止；如不再使用旧目录，请备份并移走 ' + $stateFile) }
    }
    $prevManaged = @{}
    foreach ($rec in @(Get-Prop $prevState 'managed' @())) {
        if ($null -eq $rec) { continue }
        $t = ([string](Get-Prop $rec 'target' '')) -replace '/', '\'
        if ($t) { $prevManaged[$t.ToLowerInvariant()] = $rec }
    }
    $legacyState = $null
    $legacyStateFile = Join-Path $LegacyStateRoot 'current.json'
    if (Test-Path -LiteralPath $legacyStateFile) {
        try { $legacyState = [IO.File]::ReadAllText($legacyStateFile, [Text.Encoding]::UTF8) | ConvertFrom-Json } catch { $legacyState = $null }
    }
    $legacyOriginal = $null
    if ($legacyState) {
        $lbd = [string](Get-Prop $legacyState 'backupDir' '')
        $lob = [string](Get-Prop $legacyState 'originalAssemblyBackup' '')
        if ($lbd -and $lob) {
            $cand = Join-Path $lbd $lob
            if ((Test-Path -LiteralPath $cand) -and ((Get-Sha256 $cand) -eq $origHash)) { $legacyOriginal = $cand }
        }
    }

    # 6. 计算每个文件需要做什么；对 Assembly-CSharp.dll 做归属/冲突检查
    $actions = @()
    foreach ($f in $plan) {
        if (Test-Path -LiteralPath $f.FullPath) { $f.CurrentHash = Get-Sha256 $f.FullPath }
        if ($f.FullPath -ieq $asmFull -and $f.CurrentHash -and $f.CurrentHash -ne $f.Sha256 -and $f.CurrentHash -ne $origHash) {
            $allowed = $false
            $prevRec = $prevManaged[$f.Target.ToLowerInvariant()]
            if ($prevRec -and $f.CurrentHash -eq ([string](Get-Prop $prevRec 'installedSha256' '')).ToUpperInvariant()) { $allowed = $true }
            if ($legacyState) {
                $lp = [string](Get-Prop $legacyState 'patchedAssemblyHash' '')
                if ($lp -and $f.CurrentHash -eq $lp.ToUpperInvariant()) { $allowed = $true }
            }
            if (-not $allowed) {
                throw ('检测到 Assembly-CSharp.dll 被其他程序修改（不是原版、不是当前仓库版本，也不是本工具上次安装的版本，可能来自游戏更新、YxMod 或其他模组）。为防冲突已拒绝覆盖。当前哈希：' + $f.CurrentHash)
            }
        }
        if ($f.CurrentHash -eq $f.Sha256) { $f.Status = 'unchanged' } else { $f.Status = 'deploy'; $actions += $f }
    }

    $rel = [string](Get-Prop $manifest 'release' '')
    Write-Step ('仓库清单：' + [string](Get-Prop $manifest 'name' 'HFF-momo') + ' ' + $rel + '；package ' + $packages.Count + ' 个，文件 ' + $plan.Count + ' 个；游戏版本 ' + $localBuild)
    foreach ($f in $plan) {
        if ($f.Status -eq 'unchanged') { Write-Step ('  已是最新  ' + $f.Target) 'DarkGray' }
        else { Write-Step ('  需要部署  ' + $f.Target + '  (' + $f.Size + ' 字节)') 'Yellow' }
    }

    if ($CheckOnly) {
        Write-Step '仅检查模式：未下载、未修改任何文件。' 'Green'
        return 0
    }

    # 7. 检查写权限；非管理员且写不了时请求一次提权（子进程只部署，不启动游戏）
    if ($actions.Count -gt 0 -and -not $Elevated -and -not (Test-IsAdmin)) {
        $needElevate = $false
        foreach ($a in $actions) { if (-not (Test-DirWritable (Split-Path -Parent $a.FullPath))) { $needElevate = $true; break } }
        if ($needElevate) {
            Write-Step '写入游戏目录需要管理员权限，正在弹出 UAC 请求提权...' 'Yellow'
            $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Quote-Arg $PSCommandPath), '-Elevated', '-NoLaunch')
            if ($ManifestPath) { $argList += @('-ManifestPath', (Quote-Arg $ManifestPath)) } else { $argList += @('-ManifestUrl', (Quote-Arg $ManifestUrl)) }
            if ($RepoRoot) { $argList += @('-RepoRoot', (Quote-Arg $RepoRoot)) }
            $argList += @('-GameDir', (Quote-Arg $GameDir), '-StateRoot', (Quote-Arg $StateRoot), '-LegacyStateRoot', (Quote-Arg $LegacyStateRoot), '-SkipProcessCheck')
            try {
                $proc = Start-Process -FilePath 'powershell.exe' -ArgumentList ($argList -join ' ') -Verb RunAs -Wait -PassThru
            } catch { throw ('未能提权（UAC 被取消或启动失败）：' + $_.Exception.Message) }
            if ($proc.ExitCode -ne 0) { throw ('提权部署失败，退出码 ' + $proc.ExitCode + '。') }
            if (-not $NoLaunch) { Start-Process -FilePath (Join-Path $GameDir 'Human.exe') -WorkingDirectory $GameDir; Write-Step '部署完成，已启动游戏。' 'Green' } else { Write-Step '提权部署完成。' 'Green' }
            return 0
        }
    }

    # 8. 准备暂存、备份目录和状态目录
    [void][IO.Directory]::CreateDirectory($StateRoot)
    $backupDir = ''
    if ($prevState) { $backupDir = [string](Get-Prop $prevState 'backupDir' '') }
    if (-not $backupDir) {
        $backupDir = Join-Path $StateRoot ('Backup\' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
        if (Test-Path -LiteralPath $backupDir) { $backupDir = $backupDir + '_' + [guid]::NewGuid().ToString('N').Substring(0, 6) }
    }
    [void][IO.Directory]::CreateDirectory($backupDir)
    $script:StagingDir = Join-Path $StateRoot ('Staging\' + [guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($script:StagingDir)

    # 9. 只下载需要部署的文件到暂存区，全部校验通过后才碰游戏目录
    $idx = 0
    foreach ($a in $actions) {
        $dst = Join-Path $script:StagingDir ('f{0:D3}.bin' -f $idx)
        $idx++
        Write-Step ('下载/读取 ' + $a.Path) 'Cyan'
        try { Get-RemoteFile (Resolve-SourcePath $a.Path) $dst } catch { throw ('下载失败：' + $a.Path + ' -> ' + $_.Exception.Message) }
        if (-not (Test-Path -LiteralPath $dst)) { throw ('下载后文件不存在：' + $a.Path) }
        $len = (Get-Item -LiteralPath $dst).Length
        if ($a.Size -gt 0 -and $len -ne $a.Size) { throw ('文件大小校验失败：' + $a.Path + ' 期望 ' + $a.Size + '，实际 ' + $len) }
        $h = Get-Sha256 $dst
        if ($h -ne $a.Sha256) { throw ('文件 SHA256 校验失败：' + $a.Path + ' 期望 ' + $a.Sha256 + '，实际 ' + $h) }
        $a.StagedFile = $dst
    }

    # 10. 准备原版 Assembly-CSharp.dll 备份（用于回滚/卸载；来自已有备份或清单 originalUrl）
    $localAsmHash = $null
    if (Test-Path -LiteralPath $asmFull) { $localAsmHash = Get-Sha256 $asmFull }
    $origBackupName = 'Assembly-CSharp.original.dll'
    $origBackupFull = Join-Path $backupDir $origBackupName
    $origBackupOk = $false
    if (Test-Path -LiteralPath $origBackupFull) { $origBackupOk = ((Get-Sha256 $origBackupFull) -eq $origHash) }
    if (-not $origBackupOk) {
        # 10a 上一版新状态里的原版备份
        if ($prevState) {
            $oa = Get-Prop $prevState 'originalAssembly' $null
            $pbd = [string](Get-Prop $prevState 'backupDir' '')
            $pbf = [string](Get-Prop $oa 'backupFile' '')
            if ($pbd -and $pbf) {
                $cand = Join-Path $pbd $pbf
                if ((Test-Path -LiteralPath $cand) -and ((Get-Sha256 $cand) -eq $origHash)) { Copy-Item -LiteralPath $cand -Destination $origBackupFull -Force; $origBackupOk = $true }
            }
        }
        # 10b 旧版安装器的备份（只读，不修改旧目录）
        if (-not $origBackupOk -and $legacyOriginal) { Copy-Item -LiteralPath $legacyOriginal -Destination $origBackupFull -Force; $origBackupOk = $true }
        # 10c 当前游戏里就是原版
        if (-not $origBackupOk -and $localAsmHash -eq $origHash) { Copy-Item -LiteralPath $asmFull -Destination $origBackupFull -Force; $origBackupOk = $true }
        # 10d 从清单 originalUrl 下载
        if (-not $origBackupOk -and $origUrlPath) {
            $tmpOrig = Join-Path $script:StagingDir 'original_assembly.bin'
            try { Get-RemoteFile (Resolve-SourcePath $origUrlPath) $tmpOrig } catch { throw ('下载原版 Assembly-CSharp.dll 备份失败：' + $_.Exception.Message) }
            if ((Get-Sha256 $tmpOrig) -ne $origHash) { throw '清单提供的原版 Assembly-CSharp.dll 备份哈希不匹配。' }
            Copy-Item -LiteralPath $tmpOrig -Destination $origBackupFull -Force; $origBackupOk = $true
        }
        if (-not $origBackupOk) { throw '缺少原版 Assembly-CSharp.dll 的备份，且无法从清单 originalUrl 获取；为防止无法回滚，未部署任何文件。' }
    }
    if ($prevState) { Copy-Item -LiteralPath $stateFile -Destination (Join-Path $backupDir ('state.before_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.json')) -Force -ErrorAction SilentlyContinue }

    # 11. 计算新的 managed 记录（首次覆盖的非原版文件先备份）
    $newManagedByTarget = @{}
    foreach ($key in $prevManaged.Keys) {
        $r = $prevManaged[$key]
        $newManagedByTarget[$key] = [ordered]@{
            target = [string](Get-Prop $r 'target' ''); package = [string](Get-Prop $r 'package' ''); installedSha256 = [string](Get-Prop $r 'installedSha256' '');
            existedBefore = [bool](Get-Prop $r 'existedBefore' $false); backupFile = [string](Get-Prop $r 'backupFile' '')
        }
    }
    foreach ($f in $plan) {
        $key = $f.Target.ToLowerInvariant()
        $prevRec = $prevManaged[$key]
        $existedBefore = $false
        $backupFile = ''
        if ($prevRec) {
            $existedBefore = [bool](Get-Prop $prevRec 'existedBefore' $false)
            $backupFile = [string](Get-Prop $prevRec 'backupFile' '')
        } elseif ($f.Status -eq 'deploy' -and $f.CurrentHash -and ($f.FullPath -ine $asmFull)) {
            # 将被覆盖、但未被新状态记录的旧文件：先保留一份备份（已是目标哈希的文件视为旧版 HFF-momo 资产，卸载时删除）
            $safe = $f.Target -replace '[\\/:*?"<>|]', '_'
            $bf = $safe + '.' + $f.CurrentHash.Substring(0, 12) + '.bak'
            Copy-Item -LiteralPath $f.FullPath -Destination (Join-Path $backupDir $bf) -Force
            $existedBefore = $true; $backupFile = $bf
        }
        $newManagedByTarget[$key] = [ordered]@{
            target = $f.Target; package = $f.PackageId; installedSha256 = $f.Sha256; existedBefore = $existedBefore; backupFile = $backupFile
        }
    }

    # 12. 部署（失败则回滚本次写入）
    $tx = @()
    $rollbackOk = $true
    try {
        foreach ($a in $actions) {
            $existed = Test-Path -LiteralPath $a.FullPath
            $txBackup = ''
            if ($existed) {
                $txBackup = Join-Path $backupDir ('tx_' + [guid]::NewGuid().ToString('N') + '.bak')
                Copy-Item -LiteralPath $a.FullPath -Destination $txBackup -Force
            }
            $tx += [pscustomobject]@{ FullPath = $a.FullPath; Existed = $existed; Backup = $txBackup }
            Write-Step ('部署 ' + $a.Target) 'Cyan'
            Copy-FileVerified $a.StagedFile $a.FullPath $a.Sha256
        }
        # 最终整体校验
        foreach ($f in $plan) {
            if (-not (Test-Path -LiteralPath $f.FullPath)) { throw ('部署后文件缺失：' + $f.Target) }
            $h = Get-Sha256 $f.FullPath
            if ($h -ne $f.Sha256) { throw ('部署后哈希不符：' + $f.Target) }
        }
    } catch {
        $deployErr = $_.Exception.Message
        $rollbackErrors = @()
        for ($i = $tx.Count - 1; $i -ge 0; $i--) {
            $t = $tx[$i]
            try {
                if ($t.Existed -and $t.Backup -and (Test-Path -LiteralPath $t.Backup)) {
                    [IO.File]::Copy($t.Backup, $t.FullPath, $true)
                } elseif (-not $t.Existed -and (Test-Path -LiteralPath $t.FullPath)) {
                    Remove-Item -LiteralPath $t.FullPath -Force
                }
            } catch { $rollbackErrors += ($t.FullPath + ': ' + $_.Exception.Message) }
        }
        if ($rollbackErrors.Count -gt 0) {
            $rollbackOk = $false
            throw ('部署失败：' + $deployErr + '；回滚部分失败（备份目录：' + $backupDir + '）：' + ($rollbackErrors -join ' | '))
        }
        throw ('部署失败，已回滚到运行前状态：' + $deployErr)
    } finally {
        if ($rollbackOk) {
            foreach ($t in $tx) { if ($t.Backup -and (Test-Path -LiteralPath $t.Backup)) { Remove-Item -LiteralPath $t.Backup -Force -ErrorAction SilentlyContinue } }
        }
    }

    # 13. 写入新状态（原子替换）
    $managedList = @()
    foreach ($key in ($newManagedByTarget.Keys | Sort-Object)) { $managedList += $newManagedByTarget[$key] }
    $newState = [ordered]@{
        schema = 1
        tool = 'HFFMomoLauncher'
        launcherVersion = $LauncherVersion
        manifestVersion = $rel
        gameBuild = $localBuild
        gameDir = $GameDir
        updatedAt = (Get-Date).ToString('o')
        backupDir = $backupDir
        originalAssembly = [ordered]@{ sha256 = $origHash; backupFile = $origBackupName }
        managed = $managedList
    }
    $stateJson = $newState | ConvertTo-Json -Depth 8
    $stateTmp = $stateFile + '.tmp_' + [guid]::NewGuid().ToString('N')
    [IO.File]::WriteAllText($stateTmp, $stateJson, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::Copy($stateTmp, $stateFile, $true)
    Remove-Item -LiteralPath $stateTmp -Force -ErrorAction SilentlyContinue

    Write-Step ('完成：部署 ' + $actions.Count + ' 个文件，已是 ' + $rel + '；备份/状态目录 ' + $StateRoot) 'Green'
    if (-not $NoLaunch) {
        Start-Process -FilePath (Join-Path $GameDir 'Human.exe') -WorkingDirectory $GameDir
        Write-Step '已启动游戏。' 'Green'
    }
    return 0
}

$exitCode = 0
try { $exitCode = Invoke-Main } catch {
    Write-Host ('[HFF-momo] 错误：' + $_.Exception.Message) -ForegroundColor Red
    $exitCode = 1
} finally {
    if ($script:StagingDir -and (Test-Path -LiteralPath $script:StagingDir)) { Remove-Item -LiteralPath $script:StagingDir -Recurse -Force -ErrorAction SilentlyContinue }
}
exit $exitCode
