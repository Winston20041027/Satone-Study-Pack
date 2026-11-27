param([Parameter(Mandatory=$true)][string]$CachePath,[Parameter(Mandatory=$true)][string]$TestRoot)
$ErrorActionPreference='Stop'
$pack=Split-Path $PSScriptRoot -Parent
. "$pack/scripts/Installer.Core.ps1"
function Assert($condition,$message) {if(-not $condition) {throw $message}}
New-Item -ItemType Directory -Path $TestRoot -Force | Out-Null
$game=Join-Path $TestRoot ('mock-game-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path "$game/Chill With You_Data/Managed" -Force | Out-Null
# Fixture markers only; no proprietary game binaries are distributed.
[IO.File]::WriteAllText("$game/Chill With You.exe",'fixture')
[IO.File]::WriteAllText("$game/Chill With You_Data/Managed/UnityEngine.dll",'fixture')
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$pack/Install.ps1" -GamePath $game -CachePath $CachePath -NoPrompt
Assert ($LASTEXITCODE -eq 0) 'Clean install failed'
Assert (Test-Path "$game/BepInEx/plugins/StudySupervisor/StudySupervisor.dll") 'Missing plugin'
$super=[IO.File]::ReadAllText("$game/BepInEx/config/local.satone.studysupervisor.cfg")
Assert ($super -match 'Camera = false' -and $super -match 'Screen = false' -and $super -match 'Enabled = false') 'Capture enabled without opt-in'
$cfg="$game/BepInEx/config/com.username.chillaimod.cfg"
$text=[IO.File]::ReadAllText($cfg).Replace('API_Key = ','API_Key = test-placeholder').Replace('gpt-4.1-mini','custom-existing-model')
[IO.File]::WriteAllText($cfg,$text)
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$pack/Install.ps1" -GamePath $game -CachePath $CachePath -NoPrompt
Assert ($LASTEXITCODE -eq 0) 'Repeat install failed'
Assert ([IO.File]::ReadAllText($cfg) -eq $text) 'Existing config was overwritten'
$original=[IO.File]::ReadAllText($cfg)
Start-InstallTransaction $game
Set-PackConfig 'BepInEx/config/com.username.chillaimod.cfg' '1. LLM' 'ModelName' 'temporary-test-model'
$new=Save-BeforeWrite 'test-new.txt';[IO.File]::WriteAllText($new,'test')
Undo-InstallTransaction
Assert ([IO.File]::ReadAllText($cfg) -eq $original) 'Rollback failed to restore file'
Assert (-not (Test-Path $new)) 'Rollback failed to remove new file'
$blocked=$false
try {Resolve-InRoot $game '../outside.txt' | Out-Null} catch {$blocked=$true}
Assert $blocked 'Traversal was accepted'
$spec=[pscustomobject]@{url='https://example.invalid/test';sha256=('0'*64);file='bad-checksum.txt'}
[IO.File]::WriteAllText((Join-Path $CachePath $spec.file),'fixture')
$blocked=$false
try {Get-LockedDownload $spec $CachePath | Out-Null} catch {$blocked=$true}
Assert $blocked 'Corrupt cached download accepted'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$zipPath=Join-Path $TestRoot ('traversal-'+[guid]::NewGuid().ToString('N')+'.zip')
$zip=[IO.Compression.ZipFile]::Open($zipPath,[IO.Compression.ZipArchiveMode]::Create)
try {$entry=$zip.CreateEntry('../escaped.txt');$writer=New-Object IO.StreamWriter($entry.Open());$writer.Write('test');$writer.Dispose()} finally {$zip.Dispose()}
$blocked=$false
try {Expand-SafeZip $zipPath (Join-Path $TestRoot 'zip-test')} catch {$blocked=$true}
Assert $blocked 'ZIP traversal accepted'
Write-Host 'PASS: clean install, repeat install, config preservation, rollback, path/ZIP traversal, download hash validation.'
