[CmdletBinding()]
param(
    [string]$StateRoot = '',
    [string]$GameDir = '',
    [switch]$CheckOnly,
    [switch]$SkipProcessCheck,
    [switch]$Elevated
)

$ErrorActionPreference = 'Stop'

function Write-Step([string]$Message, [string]$Color = 'Gray') { Write-Host ('[HFF-momo] ' + $Message) -ForegroundColor $Color }
function Get-Prop($Object, [string]$Name, $Default = $null) {
    if ($null -eq $Object) { return $Default }
    $p = $Object.PSObject.Properties[$Name]
    if ($null -eq $p) { return $Default }
    return $p.Value
}
function Get-Sha256([string]$Path) { return (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash.ToUpperInvariant() }
function Get-FullDir([string]$Path) { return [IO.Path]::GetFullPath($Path).TrimEnd('\') }
function Get-GameProcesses([string]$Dir) {
    $found = @(); $norm = Get-FullDir $Dir
    foreach ($p in @(Get-Process -Name 'Human' -ErrorAction SilentlyContinue)) {
        try { $path = $p.Path; if ($path -and ((Get-FullDir (Split-Path -Parent $path)) -ieq $norm)) { $found += $p } } catch { }
    }
    return $found
}
function Test-IsAdmin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $p = New-Object Security.Principal.WindowsPrincipal($id)
    return $p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
function Test-DirWritable([string]$Dir) {
    $probeDir = $Dir; $guard = 0
    while (-not (Test-Path -LiteralPath $probeDir)) {
        $parent = Split-Path -Parent $probeDir
        if (-not $parent -or $parent -eq $probeDir -or $guard -gt 32) { return $false }
        $probeDir = $parent; $guard++
    }
    try {
        $probe = Join-Path $probeDir ('.hffmomo_probe_' + [guid]::NewGuid().ToString('N') + '.tmp')
        [IO.File]::WriteAllBytes($probe, [byte[]](1)); Remove-Item -LiteralPath $probe -Force; return $true
    } catch { return $false }
}
function Copy-FileVerified([string]$Source, [string]$Destination, [string]$Sha256) {
    $dir = Split-Path -Parent $Destination
    [void][IO.Directory]::CreateDirectory($dir)
    $tmp = Join-Path $dir ('.hffmomo_' + [guid]::NewGuid().ToString('N') + '.tmp')
    try {
        [IO.File]::Copy($Source, $tmp, $true)
        if ((Get-Sha256 $tmp) -ne $Sha256) { throw ('备份副本哈希异常：' + $Destination) }
        [IO.File]::Copy($tmp, $Destination, $true)
    } finally { if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue } }
}
function Quote-Arg([string]$Value) { return '"' + ($Value -replace '"', '\"') + '"' }

function Invoke-Uninstall {
    if (-not $StateRoot) { $StateRoot = Join-Path $env:LOCALAPPDATA 'HFFMomo' }
    $StateRoot = Get-FullDir $StateRoot
    $stateFile = Join-Path $StateRoot 'state.json'
    if (-not (Test-Path -LiteralPath $stateFile)) {
        Write-Step '没有找到新启动器的安装记录（state.json），未做任何修改。旧版一键包请使用旧版卸载器。' 'Yellow'
        return 0
    }
    try { $state = [IO.File]::ReadAllText($stateFile, [Text.Encoding]::UTF8) | ConvertFrom-Json } catch { throw ('state.json 无法解析：' + $stateFile) }
    if ([int](Get-Prop $state 'schema' 0) -ne 1) { throw 'state.json schema 不受支持。' }
    if (-not $GameDir) { $GameDir = [string](Get-Prop $state 'gameDir' '') }
    if (-not $GameDir -or -not (Test-Path -LiteralPath (Join-Path $GameDir 'Human.exe'))) { throw '找不到游戏目录，请用 -GameDir 指定包含 Human.exe 的目录。' }
    $GameDir = Get-FullDir $GameDir
    $stateGameDir = [string](Get-Prop $state 'gameDir' '')
    if ($stateGameDir -and ((Get-FullDir $stateGameDir) -ine $GameDir)) { throw '指定游戏目录与 state.json 记录不符，未做任何修改。' }
    if (-not $CheckOnly -and -not $SkipProcessCheck) {
        $running = @(Get-GameProcesses $GameDir)
        if ($running.Count -gt 0) { throw ('游戏正在运行（PID ' + $running[0].Id + '），请先正常退出游戏再卸载。') }
    }
    $backupDir = [string](Get-Prop $state 'backupDir' '')
    $managed = @(Get-Prop $state 'managed' @())
    $oa = Get-Prop $state 'originalAssembly' $null
    $origSha = ([string](Get-Prop $oa 'sha256' '')).ToUpperInvariant()
    $origFile = [string](Get-Prop $oa 'backupFile' '')
    $asmRel = 'Human_Data\Managed\Assembly-CSharp.dll'
    $asmFull = [IO.Path]::GetFullPath((Join-Path $GameDir $asmRel))
    $asmRecord = @($managed | Where-Object { (([string](Get-Prop $_ 'target' '')) -replace '/', '\') -ieq $asmRel })
    $origBackupFull = ''
    if ($asmRecord.Count -gt 0) {
        if (-not $origSha -or -not $origFile -or -not $backupDir) { throw '状态缺少原版 Assembly-CSharp.dll 的备份记录，无法安全卸载；未做任何修改。' }
        $origBackupFull = Join-Path $backupDir $origFile
        if (-not (Test-Path -LiteralPath $origBackupFull)) { throw ('找不到原版备份：' + $origBackupFull + '；未做任何修改。') }
        if ((Get-Sha256 $origBackupFull) -ne $origSha) { throw '原版备份哈希不匹配；未做任何修改。' }
    }

    # 预检所有操作，任何一个需要的备份缺失都在写入前终止
    $ops = @()
    foreach ($rec in $managed) {
        $tRaw = [string](Get-Prop $rec 'target' '')
        if (-not $tRaw) { continue }
        $t = $tRaw -replace '/', '\'
        if ($t.StartsWith('\') -or $t -match '^[A-Za-z]:' -or $t -notmatch '^Human_Data\\' -or $t -match '(?i)(^|\\)(\.\.|yxmod|winhttp|doorstop|bepinex)') { throw ('state.json 中存在不安全的目标路径，已停止：' + $tRaw) }
        $full = [IO.Path]::GetFullPath((Join-Path $GameDir $t))
        if (-not $full.StartsWith($GameDir + '\', [StringComparison]::OrdinalIgnoreCase)) { throw ('目标路径越出游戏目录：' + $tRaw) }
        $current = $null
        if (Test-Path -LiteralPath $full -PathType Leaf) { $current = Get-Sha256 $full }
        $installed = ([string](Get-Prop $rec 'installedSha256' '')).ToUpperInvariant()
        if ($full -ieq $asmFull) {
            if ($current -eq $installed) { $ops += [pscustomobject]@{ Kind = 'restore'; Target = $t; FullPath = $full; Source = $origBackupFull; Sha = $origSha; Reason = '' } }
            else { $ops += [pscustomobject]@{ Kind = 'skip'; Target = $t; FullPath = $full; Source = ''; Sha = ''; Reason = '当前文件不是本工具安装的版本（可能被游戏更新或其他模组改动），保留不动。' } }
            continue
        }
        if (-not $current) { $ops += [pscustomobject]@{ Kind = 'skip'; Target = $t; FullPath = $full; Source = ''; Sha = ''; Reason = '文件已不存在，无需处理。' }; continue }
        if ($current -ne $installed) { $ops += [pscustomobject]@{ Kind = 'skip'; Target = $t; FullPath = $full; Source = ''; Sha = ''; Reason = '文件被其它程序改动，保留不动。' }; continue }
        $existed = [bool](Get-Prop $rec 'existedBefore' $false)
        $bf = [string](Get-Prop $rec 'backupFile' '')
        if ($existed) {
            if (-not $bf -or -not $backupDir) { throw ('缺少 ' + $t + ' 的原始备份记录；未做任何修改。') }
            $src = Join-Path $backupDir $bf
            if (-not (Test-Path -LiteralPath $src)) { throw ('缺少 ' + $t + ' 的原始备份文件：' + $src + '；未做任何修改。') }
            $ops += [pscustomobject]@{ Kind = 'restore'; Target = $t; FullPath = $full; Source = $src; Sha = ''; Reason = '' }
        } else {
            $ops += [pscustomobject]@{ Kind = 'delete'; Target = $t; FullPath = $full; Source = ''; Sha = ''; Reason = '' }
        }
    }

    foreach ($op in $ops) {
        if ($op.Kind -eq 'restore') { Write-Step ('将恢复  ' + $op.Target) 'Yellow' }
        elseif ($op.Kind -eq 'delete') { Write-Step ('将删除  ' + $op.Target) 'Yellow' }
        else { Write-Step ('跳过    ' + $op.Target + '（' + $op.Reason + '）') 'DarkGray' }
    }
    if ($CheckOnly) { Write-Step '仅检查模式：未恢复、未删除任何文件。' 'Green'; return 0 }

    if (-not $Elevated -and -not (Test-IsAdmin)) {
        $need = $false
        foreach ($op in $ops) { if ($op.Kind -ne 'skip' -and -not (Test-DirWritable (Split-Path -Parent $op.FullPath))) { $need = $true; break } }
        if ($need) {
            Write-Step '恢复游戏目录需要管理员权限，正在弹出 UAC 请求提权...' 'Yellow'
            $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Quote-Arg $PSCommandPath), '-Elevated', '-SkipProcessCheck', '-StateRoot', (Quote-Arg $StateRoot), '-GameDir', (Quote-Arg $GameDir))
            try { $proc = Start-Process -FilePath 'powershell.exe' -ArgumentList ($argList -join ' ') -Verb RunAs -Wait -PassThru } catch { throw ('未能提权（UAC 被取消或启动失败）：' + $_.Exception.Message) }
            if ($proc.ExitCode -ne 0) { throw ('提权卸载失败，退出码 ' + $proc.ExitCode + '。') }
            return 0
        }
    }

    $done = 0; $errors = @()
    foreach ($op in $ops) {
        if ($op.Kind -eq 'skip') { continue }
        try {
            if ($op.Kind -eq 'restore') {
                Copy-FileVerified $op.Source $op.FullPath $op.Sha
                Write-Step ('已恢复  ' + $op.Target) 'Green'
            } else {
                Remove-Item -LiteralPath $op.FullPath -Force
                Write-Step ('已删除  ' + $op.Target) 'Green'
                # 清理 Workshop\Models 下变空的 HFF-momo 模型文件夹（不会动 Models 根目录或其它目录）
                $modelsRoot = Join-Path $GameDir 'Human_Data\Workshop\Models'
                $dir = Split-Path -Parent $op.FullPath
                while ($dir.StartsWith($modelsRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
                    if (@(Get-ChildItem -LiteralPath $dir -Force -ErrorAction SilentlyContinue).Count -eq 0) { Remove-Item -LiteralPath $dir -Force -ErrorAction SilentlyContinue; $dir = Split-Path -Parent $dir } else { break }
                }
            }
            $done++
        } catch { $errors += ($op.Target + ': ' + $_.Exception.Message) }
    }
    if ($errors.Count -gt 0) { throw ('卸载部分失败（state.json 已保留，修复后可重试）：' + ($errors -join ' | ')) }

    # 保留恢复后的状态文件作记录
    $archiveState = Join-Path $StateRoot ('state.restored_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.json')
    Move-Item -LiteralPath $stateFile -Destination $archiveState -Force
    Write-Step ('卸载完成：处理 ' + $done + ' 个文件。未改动 winhttp.dll、YxMod* 或任何未由本工具管理的文件。') 'Green'
    Write-Step ('原版备份与状态记录保留在：' + $StateRoot) 'Gray'
    return 0
}

$exitCode = 0
try { $exitCode = Invoke-Uninstall } catch { Write-Host ('[HFF-momo] 错误：' + $_.Exception.Message) -ForegroundColor Red; $exitCode = 1 }
exit $exitCode
