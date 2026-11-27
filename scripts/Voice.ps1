function Install-VoiceEnvironment($GamePath,$CachePath,$Manifest,$AIChatStage,$PackRoot) {
 # Separate portable environment: do not alter a user's pre-existing voice installation.
 $voice=Resolve-InRoot $GamePath 'SatoneStudyPack-Voice'
 New-Item -ItemType Directory -Path $voice -Force | Out-Null
 $marker=Join-Path $voice 'ready-0.3.0.json'
 if(Test-Path $marker) {
  $ready=Get-Content $marker -Raw | ConvertFrom-Json
  if((Test-Path (Join-Path $voice ($ready.runtimeFolder+'/runtime/python.exe'))) -and (Test-Path (Join-Path $voice 'run_api.bat'))) {return $voice}
  throw 'An incomplete existing voice setup was found. Rename SatoneStudyPack-Voice and retry.'
 }
 $offline=Join-Path $PackRoot 'offline/voice'
 $offlineReady=Test-Path (Join-Path $offline 'files.sha256.json')
 if($offlineReady) {
  Write-Host 'Installing bundled offline voice environment; no downloads or pip calls.'
  $files=Get-Content (Join-Path $offline 'files.sha256.json') -Raw | ConvertFrom-Json
  $count=0
  foreach($file in $files) {
   $source=Resolve-InRoot $offline $file.path
   if((Get-FileHash -LiteralPath $source).Hash -ine $file.sha256) {throw ('Offline voice checksum failed: '+$file.path)}
   $target=Resolve-InRoot $voice $file.path
   New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
   Copy-Item -LiteralPath $source -Destination $target -Force
   $count++;if($count % 1000 -eq 0) {Write-Host "Copied $count / $($files.Count) voice files"}
  }
 } else {
  $archive=Get-LockedDownload $Manifest.downloads.voice $CachePath
  $extractor=Get-LockedDownload $Manifest.downloads.extractor $CachePath
  Write-Host 'Extracting the official portable voice environment...'
  & $extractor x $archive "-o$voice" -y -bso0 -bsp0 | Out-Host
  if($LASTEXITCODE -ne 0) {throw 'Voice archive extraction failed. Core installation was not changed.'}
 }
 $runtimes=@(Get-ChildItem $voice -Recurse -Filter python.exe -File | Where-Object {$_.Directory.Name -eq 'runtime'})
 if($runtimes.Count -ne 1) {throw 'Unexpected voice archive layout.'}
 $python=$runtimes[0].FullName;$runtime=Split-Path $runtimes[0].Directory.FullName -Parent
 $env:PYTHONUTF8='1';$env:PYTHONIOENCODING='utf-8';$env:HF_HUB_DISABLE_TELEMETRY='1'
 if(-not $offlineReady) {
  & $python -m pip install --disable-pip-version-check --no-deps faster-whisper==1.1.1 ctranslate2==3.24.0 | Out-Host
  if($LASTEXITCODE -ne 0) {throw 'Voice Python dependency install failed. Retry the installer.'}
 }
 & $python -c 'import torch, faster_whisper, ctranslate2, av, onnxruntime; print("Voice imports OK")' | Out-Host
 if($LASTEXITCODE -ne 0) {throw 'Voice dependency check failed; no success marker written.'}
 $models=Join-Path $voice 'models/faster-whisper-large-v3-turbo'
 foreach($spec in $Manifest.asr) {$null=Get-LockedDownload $spec $models}
 Copy-Item -LiteralPath (Join-Path $AIChatStage 'api_v2_ex.py') -Destination (Join-Path $runtime 'api_v2_ex.py') -Force
 Copy-Item -LiteralPath (Join-Path $PackRoot 'scripts/asr_languages.py') -Destination (Join-Path $runtime 'asr_languages.py') -Force
 Copy-Item -LiteralPath (Join-Path $AIChatStage 'Voice_MainScenario_27_016.wav') -Destination (Join-Path $voice 'Voice_MainScenario_27_016.wav') -Force
 & $python (Join-Path $PackRoot 'scripts/configure_voice.py') $runtime $models | Out-Host
 if($LASTEXITCODE -ne 0) {throw 'Voice configuration failed.'}
 Copy-Item -LiteralPath (Join-Path $PackRoot 'scripts/Start-Voice.ps1') -Destination (Join-Path $voice 'Start-Voice.ps1') -Force
 $batch=@('@echo off','setlocal DisableDelayedExpansion','powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-Voice.ps1"','endlocal')
 [IO.File]::WriteAllLines((Join-Path $voice 'run_api.bat'),$batch,[Text.Encoding]::ASCII)
 @{version='0.3.0';runtimeFolder=$runtime.Substring($voice.Length+1);verifiedImports=$true} | ConvertTo-Json | Set-Content $marker -Encoding UTF8
 return $voice
}
