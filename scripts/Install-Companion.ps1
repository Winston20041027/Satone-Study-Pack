param([Parameter(Mandatory=$true)][string]$GamePath,[switch]$EnableForThisUser)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Installer.Core.ps1"
Assert-Game $GamePath
$pack=Split-Path $PSScriptRoot -Parent
$target=Resolve-InRoot $GamePath 'SatoneStudyPack-Companion'
New-Item -ItemType Directory -Force $target | Out-Null
$python=Join-Path $target 'runtime/python.exe'
$offline=Join-Path $pack 'offline/companion'
$offlineReady=Test-Path (Join-Path $offline 'files.sha256.json')
if($offlineReady) {
 foreach($file in (Get-Content (Join-Path $offline 'files.sha256.json') -Raw | ConvertFrom-Json)) {
  $source=Resolve-InRoot $offline $file.path
  if((Get-FileHash -LiteralPath $source).Hash -ine $file.sha256) {throw ('Companion checksum failed: '+$file.path)}
  $dest=Resolve-InRoot $target $file.path
  New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
  Copy-Item -LiteralPath $source -Destination $dest -Force
 }
}
if(-not (Test-Path $python)) {
 $archive=Join-Path $target 'python-3.12.10-embed-amd64.zip'
 Invoke-WebRequest 'https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip' -OutFile $archive -UseBasicParsing
 if((Get-FileHash $archive).Hash -ine '4acbed6dd1c744b0376e3b1cf57ce906f9dc9e95e68824584c8099a63025a3c3') {throw 'Python archive hash mismatch'}
 Expand-SafeZip $archive (Join-Path $target 'runtime')
 [IO.File]::WriteAllText((Join-Path $target 'runtime/python312._pth'),"python312.zip`n.`nLib/site-packages`n..`nimport site`n")
 Invoke-WebRequest https://bootstrap.pypa.io/get-pip.py -OutFile (Join-Path $target 'get-pip.py') -UseBasicParsing
 & $python (Join-Path $target 'get-pip.py') --disable-pip-version-check
 if($LASTEXITCODE -ne 0) {throw 'pip setup failed'}
}
if(-not $offlineReady) {
 & $python -m pip install --disable-pip-version-check -r "$pack/src/Companion/requirements.lock.txt"
 if($LASTEXITCODE -ne 0) {throw 'Companion dependency installation failed'}
}
$env:MEM0_TELEMETRY='false'
& $python -c "import mem0; import importlib.metadata; assert importlib.metadata.version('mem0ai') == '2.2.1'; print('Mem0 import verified')"
if($LASTEXITCODE -ne 0) {throw 'Mem0 import verification failed'}
Start-InstallTransaction $GamePath
try {
 Install-File "$pack/src/Companion/service.py" 'SatoneStudyPack-Companion/service.py'
 Install-File "$pack/src/Companion/requirements.lock.txt" 'SatoneStudyPack-Companion/requirements.lock.txt'
 Install-File "$pack/payload/StudySupervisor.dll" 'BepInEx/plugins/StudySupervisor/StudySupervisor.dll'
 $cfg='BepInEx/config/local.satone.studysupervisor.cfg'
 foreach($key in @('LongTermMemory','Weather','WeatherSmallTalk')) {
  if($EnableForThisUser) {Set-PackConfig $cfg 'Companion' $key 'true'} else {Set-PackConfig $cfg 'Companion' $key 'false' -OnlyMissing}
 }
 Set-PackConfig $cfg 'Companion' 'CityOverride' '' -OnlyMissing
 @($script:Journal.ToArray()) | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $script:Backup 'journal.json') -Encoding UTF8
 Write-Host 'Companion installed. Open F6 > Memory and Weather. Personal data stays in SatoneStudyPack-Companion/personal.'
} catch {Undo-InstallTransaction;throw}
