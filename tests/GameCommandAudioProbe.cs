// Temporary in-game integration probe. Native audio chain and actual AIChat entry, with LLM transport mocked.
using System;
using System.Collections;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using AIChat.Utils;
using AIChat.Services;
using AIChat.Interop;
[BepInPlugin("local.satone.commandaudioprobe","Command audio integration regression","1.0.0")]
public class GameCommandAudioProbe:BaseUnityPlugin {
 object owner,chat;string report;int failures;Harmony patches;
 static bool mock;static string context;static float rate;static string clipName;
 object Call(object o,string n,params object[] a) {return AccessTools.Method(o.GetType(),n).Invoke(o,a);}
 object F(object o,string n) {return AccessTools.Field(o.GetType(),n).GetValue(o);}
 object P(object o,string n) {return AccessTools.Property(o.GetType(),n).GetValue(o,null);}
 object Resolve(string s) {return Call(owner,"GResolve",s);}
 void Check(bool ok,string s) {File.AppendAllText(report,(ok?"PASS ":"FAIL ")+s+"\n");if(!ok)failures++;}
 static void CaptureRate(object __instance,float __0) {var a=(AudioSource)AccessTools.Field(__instance.GetType(),"_audioSource").GetValue(__instance);if(a.clip!=null&&a.clip.name==clipName)rate=__0;}
 static bool FakeRequest(LLMRequestContext __0,Action<string> __1,ref IEnumerator __result) {
  if(!mock) return true;
  // Old Harmony runs later prefixes even after Companion replaces the outer iterator.
  // Only mock the inner transport call, after Companion has executed and enriched context.
  if(!(bool)AccessTools.Field(AccessTools.TypeByName("StudySupervisor.Companion"),"passthrough").GetValue(null)) return true;
  context=__0.SystemPrompt;__result=Reply(__1);return false;
 }
 static IEnumerator Reply(Action<string> done) {string reply="{\"emotion\":\"Agree\",\"voice_text\":\"うん。\",\"subtitle_text\":\"嗯。\"}";done("{\"choices\":[{\"message\":{\"content\":"+Newtonsoft.Json.JsonConvert.SerializeObject(reply)+"}}]}");yield break;}
 IEnumerator Start() {
  report=Path.Combine(Paths.GameRootPath,"ModIntegration/command-audio-probe.txt");File.WriteAllText(report,"Native audio + AIChat routing integration\n");
  float until=Time.realtimeSinceStartup+150;
  while(Time.realtimeSinceStartup<until) {
   foreach(var p in Chainloader.PluginInfos.Values) {if(p.Metadata.GUID=="local.satone.studysupervisor") owner=p.Instance;if(p.Metadata.GUID=="com.username.chillaimod")chat=p.Instance;}
   if(owner!=null&&chat!=null&&(bool)Call(owner,"CanStartWindowCommand"))break;yield return null;
  }
  if(owner==null||chat==null||!(bool)Call(owner,"CanStartWindowCommand")) {Check(false,"room ready");yield break;}
  patches=new Harmony("local.satone.commandaudioprobe");
  patches.Patch(AccessTools.Method(AccessTools.TypeByName("KanKikuchi.AudioManager.AudioPlayer"),"ChangeVolumeRate"),prefix:new HarmonyMethod(typeof(GameCommandAudioProbe),"CaptureRate"));
  var ambient=Resolve("Bulbul.RoomAmbientSoundService");var rain=Enum.Parse(AccessTools.TypeByName("Bulbul.AmbientSoundType"),"LightRain");
  var data=Call(ambient,"GetAmbientSoundData",rain);clipName=((AudioClip)F(data,"AudioClip")).name;
  bool playing=(bool)Call(ambient,"IsPlaying",rain);float saved=Convert.ToSingle(Call(ambient,"CurrentVolume",rain));
  try {
   if(!playing) {
    var param=Activator.CreateInstance(AccessTools.TypeByName("Bulbul.AmbientSoundParam"));
    AccessTools.Field(param.GetType(),"AmbientSound").SetValue(param,rain);AccessTools.Field(param.GetType(),"Volume").SetValue(param,.01f);
    AccessTools.Field(param.GetType(),"Pitch").SetValue(param,1f);AccessTools.Field(param.GetType(),"IsLoop").SetValue(param,true);
    Call(ambient,"Play",param);
   }
   rate=-1;Call(ambient,"ChangeVolume",rain,.4f);
   float expected=.4f*Convert.ToSingle(F(data,"Volume"))*Convert.ToSingle(Call(owner,"WindowGain"));
   Check(Math.Abs(rate-expected)<.0001,"actual AudioPlayer gain equals base times window factor: "+rate+" expected "+expected);
   Check(Math.Abs(saved-Convert.ToSingle(Call(ambient,"CurrentVolume",rain)))<.0001,"saved rain preference unchanged");
  } finally {
   if(playing)Call(ambient,"ChangeVolume",rain,saved);else AccessTools.Method(ambient.GetType(),"Stop",new[]{rain.GetType()}).Invoke(ambient,new[]{rain});
  }
  patches.Patch(AccessTools.Method(typeof(LLMClient),"SendLLMRequest"),prefix:new HarmonyMethod(typeof(GameCommandAudioProbe),"FakeRequest"){priority=Priority.Last});
  var setting=Resolve("Bulbul.SettingService");var music=Enum.Parse(AccessTools.TypeByName("Bulbul.AudioMixerType"),"Music");
  var save=AccessTools.Property(AccessTools.TypeByName("Bulbul.SaveDataManager"),"Instance").GetValue(null,null);
  var info=Call(P(save,"SettingData"),"GetVolumeInfo",music);float before=Convert.ToSingle(P(P(info,"RawValue"),"Value"));bool muted=(bool)P(F(info,"IsMute"),"Value");
  try {
   Call(setting,"ChangeAudioMixerVolume",music,.5f);mock=true;string error;
   Check(((IAIChatPublicApi)chat).TryStartTextConversation("音乐小一点","SatoneChatComposer",out error),"AIChat accepted composer command");
   until=Time.realtimeSinceStartup+15;while(context==null&&Time.realtimeSinceStartup<until)yield return null;
   Check(context!=null&&context.Contains("音乐音量实际为40%"),"LLM context receives verified result without altering user prompt");
   Check(Math.Abs(Convert.ToSingle(P(info,"Value"))-.4f)<.001,"actual chat route executes once");
   until=Time.realtimeSinceStartup+45;while(((IAIChatPublicApi)chat).IsBusy&&Time.realtimeSinceStartup<until)yield return null;
   Check(!((IAIChatPublicApi)chat).IsBusy,"chat cleanup completes");
   Check(F(F(owner,"commandSession"),"Current")==null,"command request expires after reply");
  } finally {
   mock=false;Call(setting,"ChangeAudioMixerVolume",music,before);Call(setting,muted?"ActivateAudioMixerMute":"DeactivateAudioMixerMute",music);patches.UnpatchSelf();
  }
  File.AppendAllText(report,"DONE failures="+failures+"\n");
 }
}
