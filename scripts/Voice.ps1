function Install-VoiceEnvironment($GamePath,$CachePath,$Manifest,$AIChatStage,$PackRoot,$DependencyPath,[bool]$RepairDependencies=$false) {
 # Separate portable environment: do not alter a user's pre-existing voice installation.
 $voice=Resolve-InRoot $GamePath 'SatoneStudyPack-Voice'
 New-Item -ItemType Directory -Path $voice -Force | Out-Null
 . (Join-Path $PackRoot 'scripts/Dependency.Core.ps1')
 $reuse=Get-VoiceReuse $voice $Manifest $RepairDependencies
 $runtime=Join-Path $voice $Manifest.environments.voice.runtime_folder
 $python=Join-Path $runtime 'runtime/python.exe'
 if(!$reuse.runtime) {
  $source=Get-DependencySource $PackRoot $DependencyPath $Manifest 'voice'
  if($source){Copy-DependencyFiles $source $voice 'voice'} else {
   $archive=Get-LockedDownload $Manifest.downloads.voice $CachePath
   $extractor=Get-LockedDownload $Manifest.downloads.extractor $CachePath
   & $extractor x $archive "-o$voice" -y -bso0 -bsp0 | Out-Host
   if($LASTEXITCODE -ne 0){throw 'Voice extraction failed'}
   Invoke-DependencyPython $python @('-m','pip','install','--disable-pip-version-check','--no-deps','faster-whisper==1.1.1','ctranslate2==3.24.0','sherpa-onnx==2.0.3','sherpa-onnx-core==2.0.3')
  }
 } else {Write-Host 'Reusing installed voice runtime; updating service scripts only.'}
 $env:PYTHONUTF8='1';$env:PYTHONIOENCODING='utf-8';$env:HF_HUB_DISABLE_TELEMETRY='1'
 Invoke-DependencyPython $python @((Join-Path $PackRoot 'scripts/verify_environment.py'),'voice')
 $models=Join-Path $voice ('models/'+$Manifest.environments.asr.model_folder)
 if(!$reuse.model) {
  $source=Get-DependencySource $PackRoot $DependencyPath $Manifest 'asr'
  if($source){Copy-DependencyFiles $source $voice 'asr'} else {
   $archive=Get-LockedDownload $Manifest.downloads.funasr $CachePath
   Invoke-DependencyPython $python @((Join-Path $PackRoot 'scripts/unpack_asr.py'),$archive,(Join-Path $voice 'models'))
  }
 } else {Write-Host 'Reusing installed ASR model.'}
 Copy-Item -LiteralPath (Join-Path $AIChatStage 'api_v2_ex.py') -Destination (Join-Path $runtime 'api_v2_ex.py') -Force
 foreach($name in @('asr_languages.py','asr_backend_loader.py','sensevoice_backend.py','funasr_nano_backend.py')) {
  Copy-Item -LiteralPath (Join-Path $PackRoot ('scripts/'+$name)) -Destination (Join-Path $runtime $name) -Force
 }
 [IO.File]::WriteAllText((Join-Path $voice 'asr-backend.json'),'{"backend":"funasr-nano"}')
 Copy-Item -LiteralPath (Join-Path $AIChatStage 'Voice_MainScenario_27_016.wav') -Destination (Join-Path $voice 'Voice_MainScenario_27_016.wav') -Force
 & $python (Join-Path $PackRoot 'scripts/configure_voice.py') $runtime $models | Out-Host
 if($LASTEXITCODE -ne 0) {throw 'Voice configuration failed.'}
 Copy-Item -LiteralPath (Join-Path $PackRoot 'scripts/Start-Voice.ps1') -Destination (Join-Path $voice 'Start-Voice.ps1') -Force
 Copy-Item -LiteralPath (Join-Path $PackRoot 'scripts/voice_supervisor.py') -Destination (Join-Path $voice 'voice_supervisor.py') -Force
 $batch=@('@echo off','setlocal DisableDelayedExpansion','powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-Voice.ps1"','endlocal')
 [IO.File]::WriteAllLines((Join-Path $voice 'run_api.bat'),$batch,[Text.Encoding]::ASCII)
 @{runtime_id=$Manifest.environments.voice.id;asr_id=$Manifest.environments.asr.id;runtimeFolder=$Manifest.environments.voice.runtime_folder;updated_by=$Manifest.version} | ConvertTo-Json | Set-Content (Join-Path $voice 'environment.json') -Encoding UTF8
 return $voice
}
