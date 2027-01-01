$src = "D:\GameCrack\Probably Stolen\Mods\baishe_all_characters_feminized\Bai She's All Original Characters Feminized 1.0.0-Beta.dll"
$bakDir = "D:\VibeCode\Probably Stolen\backups\dll_bak\baishe_all_characters_feminized"
New-Item -ItemType Directory -Path $bakDir -Force | Out-Null
$bak = Join-Path $bakDir "Bai She's All Original Characters Feminized 1.0.0-Beta.dll.bak"
Copy-Item $src $bak -Force
Write-Host "Backup created: $(Test-Path $bak)"
