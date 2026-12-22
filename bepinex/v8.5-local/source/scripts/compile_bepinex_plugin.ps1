$ErrorActionPreference='Stop'
$root='D:\U3d\HFF_HairMod'
$g='E:\steam\steamapps\common\Human Fall Flat'
$managed=Join-Path $g 'Human_Data\Managed'
$mono='D:\U3d\Unity\Editor\Data\MonoBleedingEdge\bin\mono.exe'
$mcs='D:\U3d\Unity\Editor\Data\MonoBleedingEdge\lib\mono\4.5\mcs.exe'
$core=Join-Path $root 'tools\bepinex\extracted_5.4.21_x86\BepInEx\core'
$outDir=Join-Path $root 'build\bepinex'
New-Item -ItemType Directory -Force -Path (Join-Path $outDir 'core'),(Join-Path $outDir 'plugins') | Out-Null
# --- chain bootstrap ---
$chain=Join-Path $outDir 'core\HFFMomoChain.dll'
$argList=@($mcs,'-nologo','-target:library','-sdk:4.5',('-out:"'+$chain+'"'),'-r:System.dll',(Join-Path $root 'patch\bepinex\HFFMomoChain.cs'))
$p=Start-Process -FilePath $mono -ArgumentList $argList -NoNewWindow -PassThru -Wait -RedirectStandardOutput (Join-Path $root 'logs\mcs_bepinex_chain.out') -RedirectStandardError (Join-Path $root 'logs\mcs_bepinex_chain.err')
Write-Output ('chain_mcs_exit='+$p.ExitCode); Get-Content -Encoding UTF8 (Join-Path $root 'logs\mcs_bepinex_chain.out'),(Join-Path $root 'logs\mcs_bepinex_chain.err') -ErrorAction SilentlyContinue | Select-Object -Last 12
if($p.ExitCode -ne 0){ throw 'chain compile failed' }
# --- plugin ---
$plug=Join-Path $outDir 'plugins\HFFMomo.Plugin.dll'
$orig=Join-Path $root 'backup\Assembly-CSharp.original.dll'
$refs=@((Join-Path $core 'BepInEx.dll'),(Join-Path $core '0Harmony.dll'),(Join-Path $managed 'System.Core.dll'),$orig,(Join-Path $managed 'HumanAPI.dll'),(Join-Path $managed 'UnityEngine.CoreModule.dll'),(Join-Path $managed 'UnityEngine.UI.dll'),(Join-Path $managed 'UnityEngine.dll'),(Join-Path $managed 'UnityEngine.AssetBundleModule.dll'),(Join-Path $managed 'UnityEngine.IMGUIModule.dll'),(Join-Path $managed 'UnityEngine.TextRenderingModule.dll'))
foreach($r in $refs){ if(-not (Test-Path -LiteralPath $r)){ Write-Output ('MISSING '+$r) } }
$argList=@($mcs,'-nologo','-target:library','-sdk:4.5',('-out:"'+$plug+'"'),('-lib:"'+$managed+'"'))
foreach($r in $refs){ $argList += ('-r:"'+$r+'"') }
$argList += (Join-Path $root 'patch\bepinex\HFFMomoBepInExPlugin.cs')
$argList += (Join-Path $root 'patch\HFFHairPatch.cs')
$argList += (Join-Path $root 'patch\AutoUpdateHook.cs')
$argList += (Join-Path $root 'patch\SkinFallback.cs')
$outLog=Join-Path $root 'logs\mcs_bepinex_plugin.out'; $errLog=Join-Path $root 'logs\mcs_bepinex_plugin.err'
$p=Start-Process -FilePath $mono -ArgumentList $argList -NoNewWindow -PassThru -Wait -RedirectStandardOutput $outLog -RedirectStandardError $errLog
Write-Output ('plugin_mcs_exit='+$p.ExitCode); Get-Content -Encoding UTF8 $outLog,$errLog -ErrorAction SilentlyContinue | Select-Object -Last 25
foreach($f in @($chain,$plug)){ if(Test-Path -LiteralPath $f){ Write-Output ((Get-FileHash $f -Algorithm SHA256).Hash.ToLower()+' '+(Get-Item $f).Length+' '+$f) } }