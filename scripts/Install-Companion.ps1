param([Parameter(Mandatory=$true)][string]$GamePath,[switch]$EnableForThisUser,[string]$DependencyPath,[switch]$RepairDependencies)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Installer.Core.ps1"
Assert-Game $GamePath
$pack=Split-Path $PSScriptRoot -Parent
$target=Resolve-InRoot $GamePath 'SatoneStudyPack-Companion'
New-Item -ItemType Directory -Force $target | Out-Null
$python=Join-Path $target 'runtime/python.exe'
 . "$PSScriptRoot/Dependency.Core.ps1"
$manifest=Get-Content "$pack/dependencies.lock.json" -Raw | ConvertFrom-Json
$markerPath=Join-Path $target 'environment.json'
$marker=Read-DependencyMarker $markerPath
$reuse=$false
if(!$RepairDependencies -and (Test-Path $python)) {
 if($marker -and $marker.PSObject.Properties['id']) {$reuse=$marker.id -eq $manifest.environments.companion.id}
 elseif(!(Test-Path $markerPath)) {$reuse=(Test-Path (Join-Path $target 'service.py')) -and $manifest.environments.companion.id -eq $manifest.legacy_offline.companion_id}
}
$offlineReady=$false
if(!$reuse) {
 $source=Get-DependencySource $pack $DependencyPath $manifest 'companion'
 if($source){Copy-DependencyFiles $source $target 'companion';$offlineReady=$true}
} else {Write-Host 'Reusing installed companion runtime; updating service scripts only.'}
if(!$reuse -and !$offlineReady) {
 $archive=Join-Path $target 'python-3.12.10-embed-amd64.zip'
 Invoke-WebRequest 'https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip' -OutFile $archive -UseBasicParsing
 if((Get-FileHash $archive).Hash -ine '4acbed6dd1c744b0376e3b1cf57ce906f9dc9e95e68824584c8099a63025a3c3') {throw 'Python archive hash mismatch'}
 Expand-SafeZip $archive (Join-Path $target 'runtime')
 [IO.File]::WriteAllText((Join-Path $target 'runtime/python312._pth'),"python312.zip`n.`nLib/site-packages`n..`nimport site`n")
 Invoke-WebRequest https://bootstrap.pypa.io/get-pip.py -OutFile (Join-Path $target 'get-pip.py') -UseBasicParsing
 & $python (Join-Path $target 'get-pip.py') --disable-pip-version-check
 if($LASTEXITCODE -ne 0) {throw 'pip setup failed'}
}
if(-not $offlineReady -and !$reuse) {
 & $python -m pip install --disable-pip-version-check -r "$pack/src/Companion/requirements.lock.txt"
 if($LASTEXITCODE -ne 0) {throw 'Companion dependency installation failed'}
}
$env:MEM0_TELEMETRY='false'
Invoke-DependencyPython $python @("$pack/scripts/verify_environment.py",'companion',"$pack/src/Companion/requirements.lock.txt")
@{id=$manifest.environments.companion.id;updated_by=$manifest.version} | ConvertTo-Json | Set-Content $markerPath -Encoding UTF8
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
