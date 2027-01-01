$targetDir = "D:\GameCrack\Probably Stolen\Mods\LocGapCatcher"
if (!(Test-Path $targetDir)) { New-Item -ItemType Directory -Path $targetDir | Out-Null }
Copy-Item "D:\VibeCode\Probably Stolen\custom_mods\LocGapCatcher\LocGapCatcher.dll" $targetDir -Force
Copy-Item "D:\VibeCode\Probably Stolen\custom_mods\LocGapCatcher\manifest.xml" $targetDir -Force
Get-ChildItem $targetDir | Select-Object Name, Length, LastWriteTime
