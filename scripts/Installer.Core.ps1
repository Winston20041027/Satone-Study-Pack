Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
function Resolve-InRoot([string]$Root,[string]$Relative) {
 $base=[IO.Path]::GetFullPath($Root).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
 $full=[IO.Path]::GetFullPath((Join-Path $base $Relative))
 if(-not $full.StartsWith($base,[StringComparison]::OrdinalIgnoreCase)) {throw "Path leaves installation directory: $Relative"}
 $parent=$full
 while($parent.Length -ge $base.TrimEnd('\').Length) {
  if(Test-Path -LiteralPath $parent) {
   if((Get-Item -LiteralPath $parent -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {throw 'Installation paths must not contain junctions or symbolic links.'}
  }
  $parent=Split-Path $parent -Parent
  if(-not $parent) {break}
 }
 return $full
}
function Find-Game {
 $libraries=New-Object 'System.Collections.Generic.List[string]'
 foreach($key in @('HKCU:\Software\Valve\Steam','HKLM:\SOFTWARE\WOW6432Node\Valve\Steam')) {
  if(Test-Path $key) {
   $v=Get-ItemProperty $key
   foreach($field in @('SteamPath','InstallPath')) {if($v.PSObject.Properties[$field] -and $v.$field) {$libraries.Add($v.$field)}}
  }
 }
 foreach($steam in @($libraries.ToArray())) {
  $vdf=Join-Path $steam 'steamapps/libraryfolders.vdf'
  if(Test-Path $vdf) {foreach($m in [regex]::Matches([IO.File]::ReadAllText($vdf),'"path"\s+"([^"]+)"')) {$libraries.Add($m.Groups[1].Value.Replace('\\','\'))}}
 }
 return @($libraries | Select-Object -Unique | ForEach-Object {Join-Path $_ 'steamapps/common/Chill with You Lo-Fi Story'} | Where-Object {Test-Path (Join-Path $_ 'Chill With You.exe')})
}
function Assert-Game([string]$GamePath) {
 if(-not (Test-Path -LiteralPath (Join-Path $GamePath 'Chill With You.exe')) -or -not (Test-Path -LiteralPath (Join-Path $GamePath 'Chill With You_Data/Managed/UnityEngine.dll'))) {throw 'Select the installed Windows game folder containing Chill With You.exe and Chill With You_Data.'}
 foreach($p in @(Get-Process 'Chill With You' -ErrorAction SilentlyContinue)) {
  if(-not $p.Path -or $p.Path -eq (Join-Path $GamePath 'Chill With You.exe')) {throw 'Please close the game before installing. Your focus session will not be interrupted automatically.'}
 }
}
function Get-LockedDownload($Spec,[string]$Cache) {
 New-Item -ItemType Directory -Path $Cache -Force | Out-Null
 $dest=Resolve-InRoot $Cache $Spec.file
 if(Test-Path -LiteralPath $dest) {
  if((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -ieq $Spec.sha256) {return $dest}
  throw "Cached file failed SHA256 verification: $dest. Rename it and retry."
 }
 if(-not $Spec.url.StartsWith('https://') -or $Spec.sha256 -notmatch '^[0-9a-fA-F]{64}$') {throw 'Invalid locked download entry.'}
 Write-Host "Downloading $($Spec.file) ..."
 $partial=$dest+'.partial'
 $curl=Get-Command curl.exe -ErrorAction SilentlyContinue
 if($curl) {
  & $curl.Source --fail --location --retry 3 --connect-timeout 30 --continue-at - --output $partial $Spec.url
  if($LASTEXITCODE -ne 0) {throw 'Download interrupted. Run the installer again to resume.'}
 } else {
  [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
  Invoke-WebRequest -UseBasicParsing -Uri $Spec.url -OutFile $partial
 }
 if((Get-FileHash -LiteralPath $partial -Algorithm SHA256).Hash -ine $Spec.sha256) {throw "SHA256 verification failed: $partial. No downloaded code was executed."}
 Move-Item -LiteralPath $partial -Destination $dest
 return $dest
}
function Expand-SafeZip([string]$Archive,[string]$Destination) {
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 New-Item -ItemType Directory -Path $Destination -Force | Out-Null
 $zip=[IO.Compression.ZipFile]::OpenRead($Archive)
 try {
  foreach($entry in $zip.Entries) {
   if([string]::IsNullOrWhiteSpace($entry.FullName)) {continue}
   $target=Resolve-InRoot $Destination $entry.FullName
   if(-not $entry.Name) {New-Item -ItemType Directory -Path $target -Force | Out-Null;continue}
   New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
   [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$target,$true)
  }
 } finally {$zip.Dispose()}
}
function Start-InstallTransaction([string]$GamePath) {
 $script:InstallRoot=[IO.Path]::GetFullPath($GamePath)
 $script:Journal=New-Object 'System.Collections.Generic.List[object]'
 $script:Backup=Resolve-InRoot $GamePath ('.satone-study-pack/backups/'+(Get-Date -Format yyyyMMdd-HHmmss)+'-'+[guid]::NewGuid().ToString('N').Substring(0,6))
 New-Item -ItemType Directory -Path $script:Backup -Force | Out-Null
}
function Save-BeforeWrite([string]$Relative) {
 $target=Resolve-InRoot $script:InstallRoot $Relative
 if(@($script:Journal | Where-Object {$_.path -eq $Relative}).Count -eq 0) {
  $exists=Test-Path -LiteralPath $target
  if($exists) {$backupFile=Resolve-InRoot $script:Backup $Relative;New-Item -ItemType Directory -Path (Split-Path $backupFile) -Force | Out-Null;Copy-Item -LiteralPath $target -Destination $backupFile}
  $script:Journal.Add([pscustomobject]@{path=$Relative;existed=$exists})
  @($script:Journal.ToArray()) | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $script:Backup 'journal.json') -Encoding UTF8
 }
 New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
 return $target
}
function Install-File([string]$Source,[string]$Relative,[switch]$KeepExisting) {
 $target=Resolve-InRoot $script:InstallRoot $Relative
 if($KeepExisting -and (Test-Path -LiteralPath $target)) {return}
 if((Test-Path -LiteralPath $target) -and (Get-FileHash -LiteralPath $Source).Hash -eq (Get-FileHash -LiteralPath $target).Hash) {return}
 $target=Save-BeforeWrite $Relative
 Copy-Item -LiteralPath $Source -Destination $target -Force
}
function Set-PackConfig([string]$Relative,[string]$Section,[string]$Key,[string]$Value,[switch]$OnlyMissing) {
 if($Value -match '[\r\n]') {throw 'Configuration values must be one line.'}
 $target=Resolve-InRoot $script:InstallRoot $Relative
 $lines=New-Object 'System.Collections.Generic.List[string]'
 if(Test-Path -LiteralPath $target) {$lines.AddRange([string[]][IO.File]::ReadAllLines($target))}
 $start=-1;$end=$lines.Count
 for($i=0;$i -lt $lines.Count;$i++) {
  if($lines[$i].Trim() -eq "[$Section]") {$start=$i;continue}
  if($start -ge 0 -and $lines[$i] -match '^\[') {$end=$i;break}
 }
 if($start -lt 0) {$lines.Add('');$lines.Add("[$Section]");$start=$lines.Count-1;$end=$lines.Count}
 $found=-1
 for($i=$start+1;$i -lt $end;$i++) {if($lines[$i] -match ('^\s*'+[regex]::Escape($Key)+'\s*=')) {$found=$i;break}}
 if($found -ge 0) {if($OnlyMissing) {return};$lines[$found]="$Key = $Value"} else {$lines.Insert($end,"$Key = $Value")}
 $target=Save-BeforeWrite $Relative
 [IO.File]::WriteAllLines($target,$lines.ToArray(),(New-Object Text.UTF8Encoding($true)))
}
function Undo-InstallTransaction {
 for($i=$script:Journal.Count-1;$i -ge 0;$i--) {
  $entry=$script:Journal[$i];$target=Resolve-InRoot $script:InstallRoot $entry.path
  if($entry.existed) {Copy-Item -LiteralPath (Resolve-InRoot $script:Backup $entry.path) -Destination $target -Force}
  elseif(Test-Path -LiteralPath $target) {Remove-Item -LiteralPath $target -Force}
 }
}
