$ErrorActionPreference='Stop'
$root='D:\U3d\HFF_HairMod'
$g='E:\steam\steamapps\common\Human Fall Flat'
$managed=Join-Path $g 'Human_Data\Managed'
$mono='D:\U3d\Unity\Editor\Data\MonoBleedingEdge\bin\mono.exe'
$mcs='D:\U3d\Unity\Editor\Data\MonoBleedingEdge\lib\mono\4.5\mcs.exe'
$core=Join-Path $root 'build\bepinex_x64_4.0\stage\BepInEx\core'
$outDir=Join-Path $root 'build\bepinex_x64_4.0\plugins'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$plug=Join-Path $outDir 'HFFMomo.Plugin.dll'
$orig=Join-Path $root 'backup\Assembly-CSharp.original.dll'
$refs=@((Join-Path $core 'BepInEx.dll'),(Join-Path $core '0Harmony.dll'),(Join-Path $managed 'System.Core.dll'),$orig,(Join-Path $managed 'HumanAPI.dll'),(Join-Path $managed 'UnityEngine.CoreModule.dll'),(Join-Path $managed 'UnityEngine.UI.dll'),(Join-Path $managed 'UnityEngine.dll'),(Join-Path $managed 'UnityEngine.AssetBundleModule.dll'),(Join-Path $managed 'UnityEngine.IMGUIModule.dll'),(Join-Path $managed 'UnityEngine.TextRenderingModule.dll'),(Join-Path $managed 'Assembly-CSharp-firstpass.dll'))
foreach($r in $refs){ if(-not (Test-Path -LiteralPath $r)){ throw ('MISSING '+$r) } }
$argList=@($mcs,'-nologo','-target:library','-sdk:4.5',('-out:"'+$plug+'"'),('-lib:"'+$managed+'"'))
foreach($r in $refs){ $argList += ('-r:"'+$r+'"') }
$argList += (Join-Path $root 'patch\bepinex\HFFMomoBepInExPlugin.cs')
$argList += (Join-Path $root 'patch\HFFHairPatch.cs')
$argList += (Join-Path $root 'patch\AutoUpdateHook.cs')
$argList += (Join-Path $root 'patch\SkinFallback.cs')
$argList += (Join-Path $root 'patch\ModelAutoInstaller.cs')
$argList += (Join-Path $root 'patch\ExpressionSync.cs')
$outLog=Join-Path $root 'logs\mcs_bepinex_x64_plugin.out'; $errLog=Join-Path $root 'logs\mcs_bepinex_x64_plugin.err'
$p=Start-Process -FilePath $mono -ArgumentList $argList -NoNewWindow -PassThru -Wait -RedirectStandardOutput $outLog -RedirectStandardError $errLog
Write-Output ('plugin_mcs_exit='+$p.ExitCode); Get-Content -Encoding UTF8 $outLog,$errLog -ErrorAction SilentlyContinue | Select-Object -Last 25
if($p.ExitCode -ne 0){ throw 'x64 plugin compile failed' }
$f=Get-Item -LiteralPath $plug; Write-Output ((Get-FileHash $f.FullName -Algorithm SHA256).Hash.ToLower()+' '+$f.Length+' '+$f.FullName)