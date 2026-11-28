param([int]$GameId=0)
$ErrorActionPreference='Stop'
$gameRoot=Split-Path $PSScriptRoot -Parent
$gameExe=Join-Path $gameRoot 'Chill With You.exe'
$marker=Join-Path $PSScriptRoot 'environment.json'
if(-not (Test-Path $marker)) {$marker=Join-Path $PSScriptRoot 'ready-0.4.0.json'}
if(-not (Test-Path $marker)) {$marker=Join-Path $PSScriptRoot 'ready-0.3.0.json'}
if(Test-Path $marker) {
 $ready=Get-Content $marker -Raw | ConvertFrom-Json
 $runtime=Join-Path $PSScriptRoot $ready.runtimeFolder
} else {$runtime=Join-Path $PSScriptRoot 'GPT-SoVITS-v2pro-20250604'}
if(-not $GameId) {
 $ancestor=$PID
 for($n=0;$n -lt 8 -and $ancestor;$n++) {
  $item=Get-CimInstance Win32_Process -Filter "ProcessId=$ancestor" -ErrorAction SilentlyContinue
  if(-not $item) {break}
  if($item.ExecutablePath -ieq $gameExe) {$GameId=[int]$item.ProcessId;break}
  $ancestor=[int]$item.ParentProcessId
 }
}
if(-not $GameId) {
 $games=@(Get-Process -Name 'Chill With You' -ErrorAction SilentlyContinue | Where-Object {$_.Path -ieq $gameExe})
 if($games.Count -ne 1) {throw 'A unique running game is required to own the voice service.'}
 $GameId=$games[0].Id
}
$python=Join-Path $runtime 'runtime/python.exe'
$arguments=@(('"'+(Join-Path $PSScriptRoot 'voice_supervisor.py')+'"'),'--game-pid',"$GameId",'--game-root',('"'+$gameRoot+'"'),'--runtime',('"'+$runtime+'"'),'--voice-root',('"'+$PSScriptRoot+'"'))
# No inherited console: closing the launcher window or Ctrl+C must not kill TTS.
$supervisor=Start-Process -FilePath $python -ArgumentList $arguments -WorkingDirectory $PSScriptRoot -WindowStyle Hidden -PassThru
Wait-Process -Id $supervisor.Id -ErrorAction SilentlyContinue
