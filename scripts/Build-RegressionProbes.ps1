param([Parameter(Mandatory=$true)][string]$GamePath)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot -Parent
$out=Join-Path $GamePath 'ModIntegration/RegressionAudit/runtime'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$names=@('VoicePrerollProbe','UiDeviceProbe','SpeechAnimationProbe','ReadingSpeechProbe','GameCommandProbe','GameCommandAudioProbe','NaturalCommandProbe')
$files=@()
for($i=0;$i -lt $names.Count;$i++) {
 $source=[IO.File]::ReadAllText((Join-Path $repo ('tests/'+$names[$i]+'.cs')))
 $source=$source.Replace('IEnumerator Start()', 'IEnumerator RunSuite()')
 $offset=$source.LastIndexOf('}')
 $wrapper="`n IEnumerator Start() {while(AuditSequence.Turn!=$i)yield return null;yield return AuditSequence.Run(RunSuite(),$i);}`n"
 $source=$source.Insert($offset,$wrapper)
 $path=Join-Path $out ($names[$i]+'.cs');[IO.File]::WriteAllText($path,$source);$files+=$path
}
$coordinator=@'
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
internal static class AuditSequence {
 internal static int Turn;
 static HarmonyLib.Harmony isolation;
 static bool NoRemember() {return false;}
 internal static IEnumerator Run(IEnumerator root,int index) {
  string path=Path.Combine(BepInEx.Paths.GameRootPath,"ModIntegration/RegressionAudit/runtime-suite.txt");
  if(index==0) {
   File.WriteAllText(path,"Started "+DateTime.UtcNow.ToString("o")+"\n");
   isolation=new HarmonyLib.Harmony("local.satone.audit.memory-isolation");
   isolation.Patch(HarmonyLib.AccessTools.Method(HarmonyLib.AccessTools.TypeByName("StudySupervisor.Companion"),"Completed"),prefix:new HarmonyLib.HarmonyMethod(typeof(AuditSequence),"NoRemember"));
  }
  var stack=new Stack<IEnumerator>();stack.Push(root);float deadline=Time.realtimeSinceStartup+300;
  try {
   while(stack.Count>0) {
    bool more=false;Exception error=null;
    if(Time.realtimeSinceStartup>deadline){File.AppendAllText(path,"ERROR timeout suite="+index+"\n");break;}
    try {more=stack.Peek().MoveNext();}catch(Exception ex){error=ex;}
    if(error!=null){File.AppendAllText(path,"ERROR suite="+index+" "+error+"\n");break;}
    if(!more){var d=stack.Pop() as IDisposable;if(d!=null)d.Dispose();continue;}
    var nested=stack.Peek().Current as IEnumerator;
    if(nested!=null)stack.Push(nested);else yield return stack.Peek().Current;
   }
  } finally {while(stack.Count>0){try {var d=stack.Pop() as IDisposable;if(d!=null)d.Dispose();}catch{}}
   File.AppendAllText(path,"FINISHED suite="+index+"\n");if(index==6&&isolation!=null)isolation.UnpatchSelf();Turn=index+1;}
 }
}
'@
$path=Join-Path $out 'AuditSequence.cs';[IO.File]::WriteAllText($path,$coordinator);$files+=$path
$managed=Join-Path $GamePath 'Chill With You_Data/Managed'
$argsList=@('/nologo','/noconfig','/nostdlib+','/target:library',('/out:'+(Join-Path $out 'RegressionProbes.dll')))
foreach($name in @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll')) {$argsList+=('/reference:'+(Join-Path $managed $name))}
Get-ChildItem $managed -Filter 'UnityEngine*.dll' | ForEach-Object {$argsList+=('/reference:'+ $_.FullName)}
foreach($p in @('BepInEx/core/BepInEx.dll','BepInEx/core/0Harmony.dll','BepInEx/plugins/AIChat.dll','BepInEx/plugins/Newtonsoft.Json.dll')) {$argsList+=('/reference:'+(Join-Path $GamePath $p))}
$argsList+=$files
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" @argsList
if($LASTEXITCODE -ne 0){throw 'Regression probe build failed'}
Write-Host 'Built sequential test-only probes. Do not include this DLL in a release.'
