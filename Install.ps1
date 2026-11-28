param([string]$GamePath,[string]$CachePath=(Join-Path $env:LOCALAPPDATA 'SatoneStudyPack/cache'),[switch]$WithVoice,[switch]$WithCompanion,[switch]$NoPrompt,[switch]$PlanOnly,[string]$DependencyPath,[switch]$RepairDependencies)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/scripts/Installer.Core.ps1"
if(-not $PSBoundParameters.ContainsKey('CachePath') -and (Test-Path "$PSScriptRoot/offline/dependencies")) {$CachePath=Join-Path $PSScriptRoot 'offline/dependencies'}
try {
 if(-not $GamePath) {
  $found=@(Find-Game)
  if($found.Count -eq 1) {$GamePath=$found[0]}
  elseif($NoPrompt) {throw 'Supply -GamePath when no unique Steam installation is found.'}
  else {Add-Type -AssemblyName System.Windows.Forms;$dialog=New-Object Windows.Forms.FolderBrowserDialog;$dialog.Description='Select the game folder containing Chill With You.exe';if($dialog.ShowDialog() -ne 'OK') {exit 0};$GamePath=$dialog.SelectedPath}
 }
 $GamePath=[IO.Path]::GetFullPath($GamePath)
 if($PlanOnly) {
  if(-not (Test-Path (Join-Path $GamePath 'Chill With You.exe'))) {throw 'Game folder not found.'}
  Write-Host "Plan only: $GamePath"
  Write-Host 'Install BepInEx 5 (if missing), AIChat 1.11.0, iGPUSavior 1.9.3, StudySupervisor 0.5.0.'
  Write-Host 'Preserve existing configuration; new supervision/camera/screen settings are OFF.'
  Write-Host "Optional voice download: $WithVoice. No files changed."
  exit 0
 }
 Assert-Game $GamePath
 if(-not [Environment]::Is64BitProcess) {throw 'Run the installer in 64-bit Windows PowerShell.'}
 $manifest=Get-Content "$PSScriptRoot/dependencies.lock.json" -Raw | ConvertFrom-Json
 if((Get-FileHash "$PSScriptRoot/payload/StudySupervisor.dll").Hash -ine $manifest.payload_sha256) {throw 'Bundled plugin checksum mismatch. Download a fresh release.'}
 $apiKey=$null;$modelName=$null
 Write-Host "Satone Study Pack $($manifest.version)`nGame: $GamePath"
 Write-Host 'Existing mod files are backed up before replacement. Existing settings are retained.'
 if(-not $NoPrompt) {
  if((Read-Host 'Install here? [Y/n]') -match '^[nN]') {exit 0}
  if(-not $WithVoice -and !(Test-Path (Join-Path $GamePath 'SatoneStudyPack-Voice/run_api.bat'))) {$WithVoice=(Read-Host 'Also install Japanese voice + Chinese/Japanese/English ASR? First install needs about 10 GB, or an extracted offline dependency pack. [y/N]') -match '^[yY]'}
  if(-not $WithCompanion -and !(Test-Path (Join-Path $GamePath 'SatoneStudyPack-Companion/service.py'))) {$WithCompanion=(Read-Host 'Also install optional memory and weather service? Disabled until you enable it in settings. [y/N]') -match '^[yY]'}
  if(-not (Test-Path (Join-Path $GamePath 'BepInEx/config/com.username.chillaimod.cfg'))) {
   Write-Host 'Optional: enter your own OpenAI API key locally (hidden). Enter skips; configure it in F9 later. No key is sent by the installer.'
   $secure=Read-Host -AsSecureString 'API key'
   $ptr=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
   try {$apiKey=[Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)} finally {[Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr);$secure.Dispose()}
   $modelName=Read-Host 'Vision/chat model [gpt-4.1-mini]'
   if(-not $modelName) {$modelName='gpt-4.1-mini'}
  }
 }
 $aichat=Get-LockedDownload $manifest.downloads.aichat $CachePath
 $window=Get-LockedDownload $manifest.downloads.window $CachePath
 $stage=Join-Path $CachePath ('stage-'+[guid]::NewGuid().ToString('N'))
 Expand-SafeZip $aichat (Join-Path $stage 'aichat')
 $core=Join-Path $GamePath 'BepInEx/core/BepInEx.dll'
 $needCore=-not (Test-Path $core)
 if($needCore) {
  if(Test-Path (Join-Path $GamePath 'winhttp.dll')) {throw 'An unrecognized loader is installed. Resolve it before installing BepInEx.'}
  $bep=Get-LockedDownload $manifest.downloads.bepinex $CachePath
  Expand-SafeZip $bep (Join-Path $stage 'bepinex')
 } elseif([Reflection.AssemblyName]::GetAssemblyName($core).Version.Major -ne 5) {throw 'This pack requires BepInEx 5 Mono. Existing loader was not changed.'}
 # Complete large optional downloads/setup before modifying the core installation.
 $voiceRoot=$null
 if($WithVoice -or (Test-Path (Join-Path $GamePath 'SatoneStudyPack-Voice/run_api.bat'))) {
  . "$PSScriptRoot/scripts/Voice.ps1"
  $voiceRoot=Install-VoiceEnvironment $GamePath $CachePath $manifest (Join-Path $stage 'aichat') $PSScriptRoot $DependencyPath $RepairDependencies
 }
 Start-InstallTransaction $GamePath
 try {
  if($needCore) {
   $bepRoot=Join-Path $stage 'bepinex'
   foreach($file in Get-ChildItem $bepRoot -Recurse -File) {
    $rel=$file.FullName.Substring($bepRoot.Length+1)
    if($rel -eq 'LICENSE') {$rel='.satone-study-pack/licenses/BepInEx.txt'}
    elseif($rel -eq 'changelog.txt') {$rel='.satone-study-pack/BepInEx-changelog.txt'}
    Install-File $file.FullName $rel
   }
  }
  foreach($name in @('AIChat.dll','Newtonsoft.Json.dll','Newtonsoft.Json.LICENSE.md')) {Install-File (Join-Path $stage "aichat/$name") "BepInEx/plugins/$name"}
  Install-File $window 'BepInEx/plugins/iGPU.Savior.dll'
  Install-File "$PSScriptRoot/payload/StudySupervisor.dll" 'BepInEx/plugins/StudySupervisor/StudySupervisor.dll'
  foreach($file in Get-ChildItem "$PSScriptRoot/licenses" -File) {Install-File $file.FullName ('.satone-study-pack/licenses/'+$file.Name)}
  $chat='BepInEx/config/com.username.chillaimod.cfg'
  Set-PackConfig $chat '1. LLM' 'API_URL' 'https://api.openai.com/v1/chat/completions' -OnlyMissing
  Set-PackConfig $chat '1. LLM' 'API_Key' '' -OnlyMissing
  Set-PackConfig $chat '1. LLM' 'ModelName' 'gpt-4.1-mini' -OnlyMissing
  Set-PackConfig $chat '1. LLM' 'LogApiRequestBody' 'false' -OnlyMissing
  if($apiKey) {Set-PackConfig $chat '1. LLM' 'API_Key' $apiKey}
  if($modelName) {Set-PackConfig $chat '1. LLM' 'ModelName' $modelName}
  foreach($key in @('EnableTTS','LaunchTTSService')) {Set-PackConfig $chat '2. TTS' $key 'false' -OnlyMissing}
  if($voiceRoot -and $WithVoice) {
   foreach($key in @('EnableTTS','LaunchTTSService','QuitTTSServiceOnQuit')) {Set-PackConfig $chat '2. TTS' $key 'true'}
   Set-PackConfig $chat '2. TTS' 'TTS_Service_URL' 'http://127.0.0.1:9880'
   Set-PackConfig $chat '2. TTS' 'TTS_Service_Script_Path' (Join-Path $voiceRoot 'run_api.bat')
   Set-PackConfig $chat '2. TTS' 'Audio_File_Path' (Join-Path $voiceRoot 'Voice_MainScenario_27_016.wav')
   Set-PackConfig $chat '2. TTS' 'TargetLang' 'ja'
   Set-PackConfig $chat '2. TTS' 'PromptLang' 'ja'
  }
  $super='BepInEx/config/local.satone.studysupervisor.cfg'
  Set-PackConfig $super 'Supervision' 'Enabled' 'false' -OnlyMissing
  Set-PackConfig $super 'Capture' 'Camera' 'false' -OnlyMissing
  Set-PackConfig $super 'Capture' 'Screen' 'false' -OnlyMissing
  Set-PackConfig $super 'Limits' 'MinimumCheckSeconds' '90' -OnlyMissing
  Set-PackConfig $super 'Limits' 'ReminderCooldownSeconds' '60' -OnlyMissing
  $small='BepInEx/config/chillwithyou.potatomode.cfg'
  foreach($key in @('PotatoModeKey','CameraMirrorKey','PortraitModeKey')) {Set-PackConfig $small 'Hotkeys' $key 'None' -OnlyMissing}
  Set-PackConfig $small 'Performance' 'EnableBackgroundOptimization' 'false' -OnlyMissing
  Set-PackConfig 'BepInEx/config/BepInEx.cfg' 'Chainloader' 'HideManagerGameObject' 'true' -OnlyMissing
  @($script:Journal.ToArray()) | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $script:Backup 'journal.json') -Encoding UTF8
  Write-Host "Installation complete. Backup: $script:Backup" -ForegroundColor Green
 } catch {
  Write-Warning 'Installation failed; restoring changed core files.'
  Undo-InstallTransaction
  throw
 } finally {$apiKey=$null}
 if($WithCompanion -or (Test-Path (Join-Path $GamePath 'SatoneStudyPack-Companion/service.py'))) {
  & "$PSScriptRoot/scripts/Install-Companion.ps1" -GamePath $GamePath -DependencyPath $DependencyPath -RepairDependencies:$RepairDependencies
 }
 Write-Host 'Start the game with Steam. F6: unified mod settings. F3: small window. Chat/voice buttons are in the game HUD.'
 Write-Host 'In F6, choose camera and/or screen, then enable supervision. Selected images are sent to your configured vision API provider and may incur charges. All extended displays are included. Images are not saved by this plugin.'
 Write-Host 'Local config/backups may contain your key. Never upload them. The installer never uploads your files.'
} catch {Write-Host ('Install failed: '+$_.Exception.Message) -ForegroundColor Red;exit 1}
