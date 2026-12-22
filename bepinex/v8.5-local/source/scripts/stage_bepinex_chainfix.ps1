$ErrorActionPreference='Stop'
$root='D:\U3d\HFF_HairMod'
$game='E:\steam\steamapps\common\Human Fall Flat'
$managed=Join-Path $game 'Human_Data\Managed'
$bak=Join-Path $root 'backup\bepinex_attempt_20261222'
$stage=Join-Path $root 'build\bepinex\deploy'
$newSnap=Join-Path $root 'backup\working_v85_local_restored_20261222_2005'
if(Get-Process Human -ErrorAction SilentlyContinue){ throw 'Human.exe is running; refusing to swap files' }
# 0) snapshot current restored old loader before touching anything
if(-not (Test-Path $newSnap)){ New-Item -ItemType Directory -Force -Path $newSnap | Out-Null; Copy-Item (Join-Path $game 'winhttp.dll') $newSnap; Copy-Item (Join-Path $game 'YxModDll.dll') $newSnap; Copy-Item (Join-Path $managed 'Assembly-CSharp.dll') $newSnap; Copy-Item (Join-Path $managed 'HFFHairPatch.dll') $newSnap }
# 1) build clean staging tree from previous BepInEx install, swapping in the fixed chain and plugin
if(Test-Path $stage){ Remove-Item -Recurse -Force -LiteralPath $stage }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item -Recurse (Join-Path $bak 'game_BepInEx') (Join-Path $stage 'BepInEx')
$sBep=Join-Path $stage 'BepInEx'
Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $sBep 'HFFMomoChain.log'); Remove-Item -Recurse -Force -ErrorAction SilentlyContinue (Join-Path $sBep 'cache')
Copy-Item -Force (Join-Path $root 'build\bepinex\core\HFFMomoChain.dll') (Join-Path $sBep 'core\HFFMomoChain.dll')
Copy-Item -Force (Join-Path $root 'build\bepinex\plugins\HFFMomo.Plugin.dll') (Join-Path $sBep 'plugins\HFFMomo.Plugin.dll')
Copy-Item -Force (Join-Path $bak 'game_doorstop_config.ini') (Join-Path $stage 'doorstop_config.ini')
Copy-Item -Force (Join-Path $bak 'game_.doorstop_version') (Join-Path $stage '.doorstop_version')
Copy-Item -Force (Join-Path $root 'tools\bepinex\extracted_x86\winhttp.dll') (Join-Path $stage 'winhttp.dll')
# sanity of staged entry config
$cfg=Get-Content -Raw -Encoding UTF8 (Join-Path $stage 'doorstop_config.ini'); if($cfg -notmatch 'target_assembly\s*=\s*BepInEx\\core\\HFFMomoChain\.dll'){ throw 'doorstop target mismatch' }
# 2) deploy to game: remove old static loader, restore original Assembly-CSharp, install BepInEx
if(Test-Path (Join-Path $game 'BepInEx')){ throw 'unexpected pre-existing game BepInEx dir' }
Copy-Item -Recurse $sBep (Join-Path $game 'BepInEx')
Copy-Item -Force (Join-Path $stage 'doorstop_config.ini') (Join-Path $game 'doorstop_config.ini')
Copy-Item -Force (Join-Path $stage '.doorstop_version') (Join-Path $game '.doorstop_version')
Copy-Item -Force (Join-Path $stage 'winhttp.dll') (Join-Path $game 'winhttp.dll')
Copy-Item -Force (Join-Path $root 'backup\Assembly-CSharp.original.dll') (Join-Path $managed 'Assembly-CSharp.dll')
$oldPatch=Join-Path $managed 'HFFHairPatch.dll'; if(Test-Path -LiteralPath $oldPatch){ Remove-Item -Force -LiteralPath $oldPatch }
# 3) print hashes
foreach($f in @((Join-Path $game 'winhttp.dll'),(Join-Path $game 'BepInEx\core\HFFMomoChain.dll'),(Join-Path $game 'BepInEx\plugins\HFFMomo.Plugin.dll'),(Join-Path $managed 'Assembly-CSharp.dll'))){ $h=(Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLower(); Write-Output ('{0} {1} {2}' -f $h,(Get-Item -LiteralPath $f).Length,$f) }
Write-Output 'DEPLOY_STAGE_OK'