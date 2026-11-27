// Temporary runtime probe; compile separately, remove after testing. No microphone or remote LLM use.
using System;
using System.Collections;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
[BepInPlugin("local.satone.commandprobe","Game command regression","1.0.0")]
public class GameCommandProbe:BaseUnityPlugin {
 object owner;Type parser;string report;int failures;string response;
 object Call(object o,string n,params object[] a) {return AccessTools.Method(o.GetType(),n).Invoke(o,a);}
 object F(object o,string n) {return AccessTools.Field(o.GetType(),n).GetValue(o);}
 object P(object o,string n) {return AccessTools.Property(o.GetType(),n).GetValue(o,null);}
 object Parse(string s) {return AccessTools.Method(parser,"Parse").Invoke(null,new object[]{s});}
 object Resolve(string s) {return Call(owner,"GResolve",s);}
 void Check(bool ok,string s) {File.AppendAllText(report,(ok?"PASS ":"FAIL ")+s+"\n");if(!ok)failures++;}
 IEnumerator Run(string s) {response=null;yield return (IEnumerator)Call(owner,"ExecuteGameCommand",Parse(s),(Action<string>)delegate(string r){response=r;});File.AppendAllText(report,"RESULT "+s+": "+response+"\n");}
 IEnumerator Start() {
  report=Path.Combine(Paths.GameRootPath,"ModIntegration/command-probe.txt");File.WriteAllText(report,"Game commands runtime regression\n");
  float until=Time.realtimeSinceStartup+150;
  while(Time.realtimeSinceStartup<until) {
   foreach(var p in Chainloader.PluginInfos.Values) if(p.Metadata.GUID=="local.satone.studysupervisor") owner=p.Instance;
   if(owner!=null&&(bool)Call(owner,"CanStartWindowCommand")) break;yield return null;
  }
  if(owner==null||!(bool)Call(owner,"CanStartWindowCommand")) {Check(false,"room ready");yield break;}
  parser=owner.GetType().Assembly.GetType("StudySupervisor.GameCommandParser");
  foreach(string s in new[]{"聪音，帮我把窗户关上吧","打开窗户","音乐小一点","把音乐调到百分之三十","开始专注二十五分钟","开始一个25分钟的专注","暂停专注","继续专注","音乐静音","取消音乐静音"}) Check(Parse(s)!=null,"parse "+s);
  foreach(string s in new[]{"不要关窗","你能解释一下关窗吗","如果下雨就关窗","他说关窗","关窗然后删除文件","音乐不好听","暂停专注是什么意思","\"关窗\"","窗外声音小一点"}) Check(Parse(s)==null,"reject "+s);
  Check((int)F(Parse("把音乐调到百分之三十"),"Value")==30,"Chinese percentage");
  Check((int)F(Parse("开始专注二十五分钟"),"Value")==25,"Chinese duration");
  Call(owner,"BeginGameCommand","关窗","StudySupervisor");Check(F(F(owner,"commandSession"),"Current")==null,"internal source excluded");Call(owner,"EndGameCommand");
  var setting=Resolve("Bulbul.SettingService");var music=Enum.Parse(AccessTools.TypeByName("Bulbul.AudioMixerType"),"Music");
  var save=AccessTools.Property(AccessTools.TypeByName("Bulbul.SaveDataManager"),"Instance").GetValue(null,null);
  var info=Call(P(save,"SettingData"),"GetVolumeInfo",music);float volume=Convert.ToSingle(P(P(info,"RawValue"),"Value"));bool mute=(bool)P(F(info,"IsMute"),"Value");
  try {
   yield return Run("把音乐调到30%");Check(Math.Abs(Convert.ToSingle(P(info,"Value"))-.3f)<.001,"native music 30 percent");
   yield return Run("音乐小一点");Check(Math.Abs(Convert.ToSingle(P(info,"Value"))-.2f)<.001,"native music relative decrease");
   yield return Run("音乐静音");Check((bool)P(F(info,"IsMute"),"Value"),"native mute");
   yield return Run("取消音乐静音");Check(!(bool)P(F(info,"IsMute"),"Value"),"native unmute");
  } finally {Call(setting,"ChangeAudioMixerVolume",music,volume);Call(setting,mute?"ActivateAudioMixerMute":"DeactivateAudioMixerMute",music);}
  var pom=Resolve("Bulbul.PomodoroService");var data=P(save,"PomodoroData");int duration=(int)P(F(data,"WorkMinutes"),"Value");string state=F(pom,"_mainState").ToString();
  if(state=="Idle") {
   try {
    yield return Run("开始专注1分钟");Check(F(pom,"_mainState").ToString()=="Work","native focus starts");
    yield return Run("开始专注25分钟");Check((int)P(F(data,"WorkMinutes"),"Value")==1,"repeat start does not overwrite duration");
    yield return Run("暂停专注");Check(F(pom,"_mainState").ToString()=="Pause","native pause");
    yield return Run("继续专注");Check(F(pom,"_mainState").ToString()=="Work","native resume");
   } finally {Call(pom,"ResetTimer");Call(pom,"SetWorkMinutes",duration);}
  } else File.AppendAllText(report,"SKIP timer mutation: existing user timer\n");
  until=Time.realtimeSinceStartup+60;while(!(bool)Call(owner,"CanStartWindowCommand")&&Time.realtimeSinceStartup<until)yield return null;
  var window=Call(owner,"FindCommandWindow");string initial=P(window,"CurrentWindowState").ToString();
  yield return Run(initial=="Open"?"关窗":"开窗");Check(P(window,"CurrentWindowState").ToString()!=initial,"native window action changes physical window");
  Check(!(bool)Call(owner,"IsAwayAction",Call(owner,"CurrentSpeechState").ToString()),"window returns to normal activity");
  yield return Run(initial=="Open"?"开窗":"关窗");Check(P(window,"CurrentWindowState").ToString()==initial,"native window action restores original state");
  float gain=Convert.ToSingle(Call(owner,"WindowGain"));Check(Math.Abs(gain-(initial=="Open"?1f:.25f))<.001,"window gain follows actual state");
  var ambient=Resolve("Bulbul.RoomAmbientSoundService");var rain=Enum.Parse(AccessTools.TypeByName("Bulbul.AmbientSoundType"),"LightRain");
  float saved=Convert.ToSingle(Call(ambient,"CurrentVolume",rain));Call(ambient,"ChangeVolume",rain,.51f);
  Check(Math.Abs(Convert.ToSingle(Call(ambient,"CurrentVolume",rain))-saved)<.001,"attenuation never writes saved ambience preference");
  Call(ambient,"ChangeVolume",rain,saved);
  Check(!(bool)Call(owner,"OutdoorSound","Fireplace")&&!(bool)Call(owner,"OutdoorSound","RoomNoise")&&(bool)Call(owner,"OutdoorSound","LightRain"),"outdoor-only classification");
  File.AppendAllText(report,"DONE failures="+failures+"\n");
 }
}
