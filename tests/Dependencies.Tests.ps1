param([Parameter(Mandatory=$true)][string]$TestRoot)
$pack=Split-Path $PSScriptRoot -Parent
$TestRoot=[IO.Path]::GetFullPath($TestRoot)
. "$pack/scripts/Installer.Core.ps1"
. "$pack/scripts/Dependency.Core.ps1"
function Assert($ok,$why){if(!$ok){throw $why}}
$m=Get-Content "$pack/dependencies.lock.json" -Raw | ConvertFrom-Json
$root=Join-Path $TestRoot ([guid]::NewGuid().ToString('N'))
$voice=Join-Path $root 'voice'
$r=$m.environments.voice.runtime_folder;$a='models/'+$m.environments.asr.model_folder
foreach($relative in @(("$r/runtime/python.exe"),("$r/GPT_SoVITS/configs/tts_infer.yaml"),("$a/encoder_adaptor.int8.onnx"),("$a/embedding.int8.onnx"),("$a/llm.int8.onnx"),("$a/Qwen3-0.6B/tokenizer.json"))) {
 $path=Join-Path $voice $relative;New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null;Set-Content $path 'fixture'
}
$state=Get-VoiceReuse $voice $m $false
Assert (!$state.runtime -and !$state.model) 'Unmarked files were trusted'
@{version='0.4.0';verifiedImports=$true;backend='funasr-nano';runtimeFolder=$r} | ConvertTo-Json | Set-Content "$voice/ready-0.4.0.json"
$state=Get-VoiceReuse $voice $m $false
Assert ($state.runtime -and $state.model) 'Legacy migration failed'
@{runtime_id=$m.environments.voice.id;asr_id='outdated'} | ConvertTo-Json | Set-Content "$voice/environment.json"
$state=Get-VoiceReuse $voice $m $false
Assert ($state.runtime -and !$state.model) 'Model version did not isolate reinstall'
@{runtime_id='outdated';asr_id=$m.environments.asr.id} | ConvertTo-Json | Set-Content "$voice/environment.json"
$state=Get-VoiceReuse $voice $m $false
Assert (!$state.runtime -and $state.model) 'Runtime version did not isolate reinstall'
@{runtime_id=$m.environments.voice.id;asr_id=$m.environments.asr.id} | ConvertTo-Json | Set-Content "$voice/environment.json"
$state=Get-VoiceReuse $voice $m $true
Assert (!$state.runtime -and !$state.model) 'Repair was ignored'
Set-Content "$voice/environment.json" '{broken'
$state=Get-VoiceReuse $voice $m $false
Assert (!$state.runtime -and !$state.model) 'Corrupt marker fell back to legacy'
@{runtime_id=$m.environments.voice.id;asr_id=$m.environments.asr.id} | ConvertTo-Json | Set-Content "$voice/environment.json"
Set-Content (Join-Path $voice "$a/llm.int8.onnx") '' -NoNewline
$state=Get-VoiceReuse $voice $m $false
Assert ($state.runtime -and !$state.model) 'Empty model was reused'
$deps=Join-Path $root 'Satone-Dependencies';$source=Join-Path $deps 'asr'
New-Item -ItemType Directory -Force "$source/models" | Out-Null
Set-Content "$source/models/sample" 'model'
$items=@(@{path='models/sample';sha256=(Get-FileHash "$source/models/sample").Hash})
ConvertTo-Json -InputObject $items | Set-Content "$source/files.sha256.json"
@{component='asr';id=$m.environments.asr.id;manifest_sha256=(Get-FileHash "$source/files.sha256.json").Hash} | ConvertTo-Json | Set-Content "$source/dependency.json"
Assert ((Get-DependencySource $pack $deps $m 'asr') -eq $source) 'External component not found'
Copy-DependencyFiles $source "$root/copy" 'asr'
Assert ((Get-Content "$root/copy/models/sample") -eq 'model') 'Component copy failed'
Set-Content "$source/models/sample" 'tampered'
$blocked=$false;try{Copy-DependencyFiles $source "$root/copy" 'asr'}catch{$blocked=$true}
Assert $blocked 'Tampered component accepted'
# Integration reuse: fake Python calls, forbid network and large-copy operations.
Set-Content (Join-Path $voice "$a/llm.int8.onnx") 'fixture'
function Get-LockedDownload {throw 'Unexpected download during reuse'}
function Copy-DependencyFiles {throw 'Unexpected dependency copy during reuse'}
function Invoke-DependencyPython {param($Python,$Arguments);$script:checks++}
$global:dependencyChecks=0
New-Item -ItemType Directory -Force "$root/game" | Out-Null
Move-Item -LiteralPath $voice -Destination "$root/game/SatoneStudyPack-Voice"
New-Item -ItemType Directory -Force "$root/aichat" | Out-Null
Set-Content "$root/aichat/api_v2_ex.py" 'fixture'
Set-Content "$root/aichat/Voice_MainScenario_27_016.wav" 'fixture'
# Configure call is native in production. Use a mock script as the Python executable for this test.
$fake=Join-Path $root 'fake-python.ps1'
Set-Content $fake '$global:dependencyChecks++;$global:LASTEXITCODE=0'
function Join-Path {param($Path,$ChildPath);if($ChildPath -eq 'runtime/python.exe'){return $fake};Microsoft.PowerShell.Management\Join-Path $Path $ChildPath}
. "$pack/scripts/Voice.ps1"
$installed=Install-VoiceEnvironment "$root/game" "$root/cache" $m "$root/aichat" $pack $null $false
Assert ($global:dependencyChecks -eq 2) 'Reuse did not verify Python packages and configure the model'
Assert (Test-Path "$installed/voice_supervisor.py") 'Service script was not refreshed'
Assert ((Get-Content "$installed/environment.json" -Raw | ConvertFrom-Json).runtime_id -eq $m.environments.voice.id) 'Independent marker not written'
Write-Host 'PASS dependency identities, migration, repair, integrity, missing model, external source and no-download voice reuse'
