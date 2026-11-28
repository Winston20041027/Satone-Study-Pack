# Installer.Core.ps1 must be loaded first. Dependency identities are independent of the mod release.
function Read-DependencyMarker([string]$Path) {
 if(Test-Path -LiteralPath $Path) {try {return Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json} catch {return $null}}
 return $null
}
function Has-DependencyFiles([string]$Root,[string[]]$Names) {
 foreach($name in $Names) {
  $path=Resolve-InRoot $Root $name
  if(!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -eq 0){return $false}
 }
 return $true
}
function Invoke-DependencyPython([string]$Python,[string[]]$Arguments) {
 & $Python @Arguments | Out-Host
 if($LASTEXITCODE -ne 0){throw 'Dependency verification/setup failed. Use -RepairDependencies to reinstall from a compatible dependency pack or download cache.'}
}
function Get-DependencySource($PackRoot,$DependencyPath,$Manifest,[string]$Component) {
 $roots=@()
 if($DependencyPath) {
  if(!(Test-Path -LiteralPath $DependencyPath -PathType Container)){throw 'DependencyPath is not a directory. Extract the dependency volumes first.'}
  $roots+=@($DependencyPath,(Join-Path $DependencyPath 'offline'),(Join-Path $DependencyPath 'Satone-Dependencies'))
 } else {
  $parent=Split-Path $PackRoot -Parent
  $roots+=@((Join-Path $PackRoot 'offline'),(Join-Path $PackRoot 'Satone-Dependencies'),(Join-Path $parent 'Satone-Dependencies'),(Join-Path $parent 'Satone-Study-Pack-Offline-0.4.0/offline'))
 }
 foreach($root in $roots) {
  if(!(Test-Path -LiteralPath $root -PathType Container)){continue}
  $names=@($Component);if($Component -eq 'asr'){$names+=@('voice')}
  foreach($name in $names) {
   $source=Resolve-InRoot $root $name
   $list=Join-Path $source 'files.sha256.json'
   if(!(Test-Path -LiteralPath $list)){continue}
   $descriptor=Read-DependencyMarker (Join-Path $source 'dependency.json')
   if($descriptor) {
    if($descriptor.component -eq $Component -and $descriptor.id -eq $Manifest.environments.$Component.id -and (Get-FileHash $list).Hash -ieq $descriptor.manifest_sha256){return $source}
   } else {
    # Only the exact, already published 0.4.0 manifests qualify for migration.
    $kind=$name; $idName=$Component+'_id';$hashName=$kind+'_manifest_sha256'
    if($Manifest.legacy_offline.PSObject.Properties[$hashName] -and $Manifest.legacy_offline.$idName -eq $Manifest.environments.$Component.id -and (Get-FileHash $list).Hash -ieq $Manifest.legacy_offline.$hashName){return $source}
   }
  }
 }
 if($DependencyPath){throw ('No compatible '+$Component+' component in DependencyPath. Check its independent dependency version.')}
 return $null
}
function Copy-DependencyFiles($Source,$Target,[string]$Component) {
 $count=0
 foreach($file in (Get-Content (Join-Path $Source 'files.sha256.json') -Raw | ConvertFrom-Json)) {
  $isModel=$file.path.Replace('\','/').StartsWith('models/')
  if(($Component -eq 'voice' -and $isModel) -or ($Component -eq 'asr' -and !$isModel)){continue}
  $from=Resolve-InRoot $Source $file.path;$to=Resolve-InRoot $Target $file.path
  if((Get-FileHash -LiteralPath $from).Hash -ine $file.sha256){throw ('Dependency checksum mismatch: '+$file.path)}
  New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
  Copy-Item -LiteralPath $from -Destination $to -Force
  $count++;if($count % 1000 -eq 0){Write-Host "Copied $count $Component dependency files"}
 }
}
function Get-VoiceReuse($Voice,$Manifest,[bool]$Repair) {
 $runtime=$Manifest.environments.voice.runtime_folder
 $model='models/'+$Manifest.environments.asr.model_folder
 $markerPath=Join-Path $Voice 'environment.json'
 $marker=Read-DependencyMarker $markerPath
 $runtimeMatch=$false;$modelMatch=$false
 if($marker -and $marker.PSObject.Properties['runtime_id'] -and $marker.PSObject.Properties['asr_id']) {
  $runtimeMatch=$marker.runtime_id -eq $Manifest.environments.voice.id
  $modelMatch=$marker.asr_id -eq $Manifest.environments.asr.id
 } elseif(!(Test-Path $markerPath)) {
  $old=Read-DependencyMarker (Join-Path $Voice 'ready-0.4.0.json')
  if($old -and $old.version -eq '0.4.0' -and $old.verifiedImports -and $old.backend -eq 'funasr-nano' -and $old.runtimeFolder -eq $runtime) {
   $runtimeMatch=$Manifest.environments.voice.id -eq $Manifest.legacy_offline.voice_id
   $modelMatch=$Manifest.environments.asr.id -eq $Manifest.legacy_offline.asr_id
  }
 }
 return [pscustomobject]@{
  runtime=(!$Repair -and $runtimeMatch -and (Has-DependencyFiles $Voice @(($runtime+'/runtime/python.exe'),($runtime+'/GPT_SoVITS/configs/tts_infer.yaml'))))
  model=(!$Repair -and $modelMatch -and (Has-DependencyFiles $Voice @(($model+'/encoder_adaptor.int8.onnx'),($model+'/llm.int8.onnx'),($model+'/embedding.int8.onnx'),($model+'/Qwen3-0.6B/tokenizer.json'))))
 }
}
