// Temporary in-game regression probe. Compile separately; never include in the release payload.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
[BepInPlugin("local.satone.speechprobe","Speech regression probe","1.0.0")]
public class SpeechAnimationProbe:BaseUnityPlugin {
 static bool blocked,away; object supervisor,chat,heroine; Type type; Harmony patch;
 AudioClip clip,previousClip; AudioSource audio; Coroutine running;
 string report; int failures;
 object Field(object obj,string name) {return AccessTools.Field(obj.GetType(),name).GetValue(obj);}
 object Call(object obj,string name,params object[] args) {return AccessTools.Method(obj.GetType(),name).Invoke(obj,args);}
 void Check(bool ok,string name) {File.AppendAllText(report,(ok?"PASS ":"FAIL ")+name+Environment.NewLine);if(!ok) failures++;}
 static bool Gate(ref bool __result) {if(!blocked)return true;__result=false;return false;}
 static bool AwayState(ref string __result) {if(!away)return true;__result="WildOpenWindow";return false;}
 bool Ready() {
  try {return (bool)AccessTools.PropertyGetter(type,"HudSceneReady").Invoke(supervisor,null) && !(bool)Call(supervisor,"NativeScenarioBusy") && !(bool)Field(chat,"_isProcessing") && (bool)Call(heroine,"IsPossibleClickHeroineReaction") && Call(supervisor,"SpeechPose",Call(heroine,"GetCurrentAIState").ToString())!=null;}catch{return false;}
 }
 void Begin() {running=((MonoBehaviour)chat).StartCoroutine((IEnumerator)Call(chat,"PlayNativeAnimation","Happy",clip));}
 bool Owned() {return (bool)Call(supervisor,"OwnsSpeech");}
 IEnumerator Start() {
  report=Path.Combine(Paths.GameRootPath,"ModIntegration","speech-animation-probe.txt");File.WriteAllText(report,"Speech animation runtime regression\n");
  float readyDeadline=Time.realtimeSinceStartup+120;
  while(Time.realtimeSinceStartup<readyDeadline) {
   foreach(var p in Chainloader.PluginInfos.Values) {
    if(p.Metadata.GUID=="local.satone.studysupervisor") supervisor=p.Instance;
    if(p.Metadata.GUID=="com.username.chillaimod") chat=p.Instance;
   }
   if(supervisor!=null && chat!=null) {
    type=supervisor.GetType();var look=Field(supervisor,"lookService");
    if(look!=null) heroine=Field(look,"_heroineService");
    if(heroine!=null && Ready()) break;
   }
   yield return null;
  }
  if(heroine==null || !Ready()) {Check(false,"ready within 120 seconds");yield break;}
  patch=new Harmony("local.satone.speechprobe");patch.Patch(AccessTools.Method(heroine.GetType(),"IsPossibleClickHeroineReaction"),prefix:new HarmonyMethod(typeof(SpeechAnimationProbe),"Gate"));
  audio=(AudioSource)Field(chat,"_audioSource");previousClip=audio.clip;clip=AudioClip.Create("SpeechProbeSilent",32000,1,16000,false);
  try {
   string before=Call(heroine,"GetCurrentAIState").ToString();
   blocked=true;Begin();yield return new WaitForSecondsRealtime(1f);
   Check(!Owned() && !audio.isPlaying,"busy native action delays playback without taking ownership");
   blocked=false;float deadline=Time.realtimeSinceStartup+8;
   while(!audio.isPlaying && Time.realtimeSinceStartup<deadline) yield return null;
   Check(Owned() && audio.isPlaying,"safe action acquires interaction and plays voice");
   Check((bool)Call(heroine,"GetHeroineAIUse"),"native AI enabled flag remains untouched");
   yield return new WaitForSecondsRealtime(3f);
   Check(!Owned() && !audio.isPlaying && Call(heroine,"GetCurrentAIState").ToString()!="ClickHeroine","normal end resumes native state");
   File.AppendAllText(report,"State before="+before+" after="+Call(heroine,"GetCurrentAIState")+"\n");
   Begin();deadline=Time.realtimeSinceStartup+8;
   while(!audio.isPlaying && Time.realtimeSinceStartup<deadline) yield return null;
   Check(Owned(),"second reply acquires interaction");Call(chat,"InterruptCurrentConversation");
   yield return null;
   Check(!Owned() && !audio.isPlaying && Call(heroine,"GetCurrentAIState").ToString()!="ClickHeroine","interrupt stops audio and returns native control");
   AccessTools.Field(chat.GetType(),"_abortCurrentConversation").SetValue(chat,false);
   blocked=true;Begin();yield return new WaitForSecondsRealtime(.3f);Call(chat,"InterruptCurrentConversation");blocked=false;
   yield return new WaitForSecondsRealtime(1.2f);
   Check(!Owned() && !audio.isPlaying,"cancelled waiting reply never starts later");
   AccessTools.Field(chat.GetType(),"_abortCurrentConversation").SetValue(chat,false);
   Begin();deadline=Time.realtimeSinceStartup+8;
   while(!audio.isPlaying && Time.realtimeSinceStartup<deadline) yield return null;
   Check(Owned(),"reply after cancellation recovers");
   Call(heroine,"OnStartClickHeroineReaction");yield return null;
   Check(!Owned() && !audio.isPlaying && Call(heroine,"GetCurrentAIState").ToString()=="ClickHeroine","native interaction preempts speech without being overwritten");
   Call(heroine,"OnEndClickHeroineReaction");
   // Exercise the new input/response hooks without sending a prompt to the LLM.
   patch.Patch(AccessTools.Method(type,"CurrentSpeechState"),prefix:new HarmonyMethod(typeof(SpeechAnimationProbe),"AwayState"));
   Check((bool)Call(supervisor,"IsAwayAction","WildOpenWindow") && (bool)Call(supervisor,"IsAwayAction","WildCloseWindow") && (bool)Call(supervisor,"IsAwayAction","LeaveChairGoFar") && !(bool)Call(supervisor,"IsAwayAction","WorkPC"),"away actions classified without normal-work acknowledgement");
   deadline=Time.realtimeSinceStartup+90;
   while(Field(supervisor,"waitVoiceClip")==null && Time.realtimeSinceStartup<deadline) yield return null;
   Check(Field(supervisor,"waitVoiceClip")!=null,"Japanese wait voice generated and cached using configured TTS");
   if(Field(supervisor,"waitVoiceClip")!=null) {
    string nativeState=Call(heroine,"GetCurrentAIState").ToString();
    away=true;Call(supervisor,"MarkWaitRequest",chat,"SatoneWeather");yield return null;
    Check(!(bool)Field(supervisor,"waitArmed"),"automatic weather messages do not acknowledge a player");
    Call(supervisor,"MarkWaitRequest",chat,"SatoneChatComposer");
    deadline=Time.realtimeSinceStartup+5;
    while(!(bool)Field(supervisor,"waitPlaying") && Time.realtimeSinceStartup<deadline) yield return null;
    Check((bool)Field(supervisor,"waitPlaying") && audio.isPlaying && !Owned() && Call(heroine,"GetCurrentAIState").ToString()==nativeState,"acknowledgement plays without taking native action ownership");
    running=((MonoBehaviour)chat).StartCoroutine((IEnumerator)Call(chat,"ShowReply","Happy",clip,"正式回复测试"));
    yield return new WaitForSecondsRealtime(((AudioClip)Field(supervisor,"waitVoiceClip")).length+1);
    Check((bool)Field(supervisor,"waitArmed") && (bool)Field(supervisor,"waitSaid") && !(bool)Field(supervisor,"waitPlaying") && !audio.isPlaying && !Owned(),"one acknowledgement only; prepared full reply waits without overlapping audio");
    away=false;deadline=Time.realtimeSinceStartup+8;
    while(!Owned() && Time.realtimeSinceStartup<deadline) yield return null;
    Check(Owned(),"return from away action releases prepared full reply");
    yield return new WaitForSecondsRealtime(4);
    Check(!Owned() && !audio.isPlaying,"deferred full reply completes and restores native action");
    away=true;Call(supervisor,"MarkWaitRequest",chat,"SatoneChatComposer");
    running=((MonoBehaviour)chat).StartCoroutine((IEnumerator)Call(chat,"ShowReply","Happy",clip,"取消回复测试"));
    yield return null;Call(chat,"InterruptCurrentConversation");away=false;
    yield return new WaitForSecondsRealtime(1.2f);
    Check(!(bool)Field(supervisor,"waitArmed") && !audio.isPlaying && !Owned(),"interrupt cancels both acknowledgement and queued full reply");
    AccessTools.Field(chat.GetType(),"_abortCurrentConversation").SetValue(chat,false);
   }
  } finally {
   blocked=away=false;if(running!=null)((MonoBehaviour)chat).StopCoroutine(running);
   Call(supervisor,"CancelWaitSpeech");
   Call(supervisor,"ReleaseSpeech");audio.clip=previousClip;Destroy(clip);patch.UnpatchSelf();
   File.AppendAllText(report,"COMPLETE failures="+failures+"\n");
  }
 }
}
