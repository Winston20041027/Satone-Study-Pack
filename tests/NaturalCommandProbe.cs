// Compile separately: first classification uses configured live transport; normal dialogue is mocked.
using System;
using System.Collections;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using AIChat.Utils;
using AIChat.Services;
using AIChat.Interop;
using UnityEngine;
using Newtonsoft.Json.Linq;
[BepInPlugin("local.satone.naturalprobe","Natural command regression","1.0.0")]
public class NaturalCommandProbe:BaseUnityPlugin {
 object owner,chat;Harmony patches;string report;int failures;
 static bool mock;static int intentCalls,replyCalls;static string resultContext;static bool cleanContext;
 object Call(object o,string n,params object[] a) {return AccessTools.Method(o.GetType(),n).Invoke(o,a);}
 object F(object o,string n) {return AccessTools.Field(o.GetType(),n).GetValue(o);}
 object P(object o,string n) {return AccessTools.Property(o.GetType(),n).GetValue(o,null);}
 void Check(bool b,string s) {File.AppendAllText(report,(b?"PASS ":"FAIL ")+s+"\n");if(!b)failures++;}
 static IEnumerator Reply(Action<string> done,string s) {done(new JObject(new JProperty("choices",new JArray(new JObject(new JProperty("message",new JObject(new JProperty("content",s))))))).ToString());yield break;}
 static bool Mock(LLMRequestContext __0,Action<string> __1,ref IEnumerator __result) {
  if(!mock)return true;
  if(__0.LogHeader=="SatoneGameIntent") {
   intentCalls++;cleanContext=__0.HierarchicalMemory==null&&!__0.UseStructuredResponse&&!__0.LogApiRequestBody;
   if(intentCalls==1)return true;
   __result=Reply(__1,__0.UserPrompt.Contains("如果")?"{\"kind\":\"none\",\"value\":0,\"explicit\":false,\"confidence\":1}":"{\"kind\":\"volumeDelta\",\"value\":-10,\"explicit\":true,\"confidence\":0.99}");return false;
  }
  if(!(bool)AccessTools.Field(AccessTools.TypeByName("StudySupervisor.Companion"),"passthrough").GetValue(null))return true;
  resultContext=__0.SystemPrompt;replyCalls++;
  __result=Reply(__1,"{\"emotion\":\"Agree\",\"voice_text\":\"うん。\",\"subtitle_text\":\"嗯。\"}");return false;
 }
 IEnumerator Send(string s) {
  string error;Check(((IAIChatPublicApi)chat).TryStartTextConversation(s,"SatoneChatComposer",out error),"accepted "+s);
  float until=Time.realtimeSinceStartup+50;while(((IAIChatPublicApi)chat).IsBusy&&Time.realtimeSinceStartup<until)yield return null;
  Check(!((IAIChatPublicApi)chat).IsBusy,"conversation completes");
 }
 IEnumerator Start() {
  report=Path.Combine(Paths.GameRootPath,"ModIntegration/natural-command-probe.txt");File.WriteAllText(report,"Natural commands real AIChat integration with mocked transport\n");
  float until=Time.realtimeSinceStartup+150;
  while(Time.realtimeSinceStartup<until) {
   foreach(var p in Chainloader.PluginInfos.Values){if(p.Metadata.GUID=="local.satone.studysupervisor")owner=p.Instance;if(p.Metadata.GUID=="com.username.chillaimod")chat=p.Instance;}
   if(owner!=null&&chat!=null&&(bool)Call(owner,"CanStartWindowCommand"))break;yield return null;
  }
  if(owner==null||chat==null||!(bool)Call(owner,"CanStartWindowCommand")){Check(false,"ready");yield break;}
  var decode=AccessTools.Method(owner.GetType().Assembly.GetType("StudySupervisor.GameIntent"),"Decode");
  foreach(string raw in new[]{"{}","[]","{\"kind\":\"volume\",\"value\":101,\"explicit\":true,\"confidence\":1}","{\"kind\":\"window\",\"value\":0,\"explicit\":false,\"confidence\":1}","{\"kind\":\"window\",\"value\":0,\"explicit\":true,\"confidence\":0.4}","{\"kind\":\"shell\",\"value\":0,\"explicit\":true,\"confidence\":1}","{\"kind\":\"start\",\"value\":-1,\"explicit\":true,\"confidence\":1}"})Check(decode.Invoke(null,new object[]{raw})==null,"reject malformed/unsafe classifier output");
  var setting=Call(owner,"GResolve","Bulbul.SettingService");var music=Enum.Parse(AccessTools.TypeByName("Bulbul.AudioMixerType"),"Music");
  var save=AccessTools.Property(AccessTools.TypeByName("Bulbul.SaveDataManager"),"Instance").GetValue(null,null);
  var info=Call(P(save,"SettingData"),"GetVolumeInfo",music);float before=Convert.ToSingle(P(P(info,"RawValue"),"Value"));bool muted=(bool)P(F(info,"IsMute"),"Value");
  patches=new Harmony("local.satone.naturalprobe");patches.Patch(AccessTools.Method(typeof(LLMClient),"SendLLMRequest"),prefix:new HarmonyMethod(typeof(NaturalCommandProbe),"Mock"){priority=Priority.Last});
  try {
   mock=true;Call(setting,"ChangeAudioMixerVolume",music,.5f);
   yield return Send("聪音，这首歌声音有点大，麻烦稍微给它压低一些好吗");
   Check(intentCalls==1&&replyCalls==1,"one semantic request then one normal response");
   Check(cleanContext,"intent request has no memory/persona response schema");
   Check(Math.Abs(Convert.ToSingle(P(info,"Value"))-.4f)<.001,"paraphrase changes native music once");
   Check(resultContext!=null&&resultContext.Contains("音乐音量实际为40%"),"verified result reaches normal persona response");
   yield return Send("如果等一下音乐太响你再帮我调小");
   Check(intentCalls==2&&Math.Abs(Convert.ToSingle(P(info,"Value"))-.4f)<.001,"conditional request leaves native music unchanged");
   yield return Send("音乐小一点");
   Check(intentCalls==2&&Math.Abs(Convert.ToSingle(P(info,"Value"))-.3f)<.001,"simple command retains zero extra request fast path");
   Check(F(F(owner,"commandSession"),"Current")==null,"request state cleaned up");
  } finally {mock=false;Call(setting,"ChangeAudioMixerVolume",music,before);Call(setting,muted?"ActivateAudioMixerMute":"DeactivateAudioMixerMute",music);patches.UnpatchSelf();}
  File.AppendAllText(report,"DONE failures="+failures+"\n");
 }
}
