param([Parameter(Mandatory=$true)][string]$GamePath)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$managed=Join-Path $GamePath 'Chill With You_Data/Managed'
$argsList=@('/nologo','/noconfig','/target:library','/optimize+','/nostdlib+',('/out:'+(Join-Path $root 'payload/StudySupervisor.dll')))
foreach($name in @('mscorlib.dll','System.dll','System.Core.dll','System.Drawing.dll','netstandard.dll','Unity.TextMeshPro.dll')) {if(Test-Path (Join-Path $managed $name)) {$argsList+=('/reference:'+(Join-Path $managed $name))}}
Get-ChildItem $managed -Filter 'UnityEngine*.dll' | ForEach-Object {$argsList+=('/reference:'+ $_.FullName)}
foreach($p in @('BepInEx/core/BepInEx.dll','BepInEx/core/0Harmony.dll','BepInEx/plugins/AIChat.dll','BepInEx/plugins/Newtonsoft.Json.dll')) {$argsList+=('/reference:'+(Join-Path $GamePath $p))}
Get-ChildItem "$root/src/StudySupervisor" -Filter '*.cs' | ForEach-Object {$argsList+=$_.FullName}
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" @argsList
if($LASTEXITCODE -ne 0) {throw 'Build failed'}
$lock=Get-Content "$root/dependencies.lock.json" -Raw | ConvertFrom-Json
$lock.payload_sha256=(Get-FileHash "$root/payload/StudySupervisor.dll").Hash.ToLowerInvariant()
$lock | ConvertTo-Json -Depth 6 | Set-Content "$root/dependencies.lock.json" -Encoding UTF8
Write-Host 'Built plugin from local game references; updated payload checksum.'
