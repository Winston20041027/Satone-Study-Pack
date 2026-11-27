// Temporary runtime test plugin. Uses a synthetic silent clip; no microphone or LLM calls.
using System;
using System.Collections;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
[BepInPlugin("local.satone.readingprobe","Reading speech regression","1.0.0")]
public class ReadingSpeechProbe:BaseUnityPlugin {
 object owner,chat,heroine,ai;string report;int failures;static bool observe;static int bodyChanges,beginCalls,endCalls;
 Harmony patch;AudioClip clip;Coroutine running;
 object F(object o,string n){return AccessTools.Field(o.GetType(),n).GetValue(o);}
 object Call(object o,string n,params object[] a){return AccessTools.Method(o.GetType(),n).Invoke(o,a);}
 void Check(bool b,string s){File.AppendAllText(report,(b?"PASS ":"FAIL ")+s+"\n");if(!b)failures++;}
 static void Body(){if(observe)bodyChanges++;}
 static void Begin(){if(observe)beginCalls++;}
 static void End(){if(observe)endCalls++;}
 bool Ready(){try{return owner!=null&&chat!=null&&(bool)Call(owner,"CanStartWindowCommand");}catch{return false;}}
 bool Own(){return (bool)Call(owner,"OwnsSpeech");}
 void Speak(){running=((MonoBehaviour)chat).StartCoroutine((IEnumerator)Call(chat,"PlayNativeAnimation","Happy",clip));}
 IEnumerator Start(){
  report=Path.Combine(Paths.GameRootPath,"ModIntegration/reading-speech-probe.txt");File.WriteAllText(report,"Native reading, computer and writing + mouth-only speech\n");
  float deadline=Time.realtimeSinceStartup+150;
  while(Time.realtimeSinceStartup<deadline){foreach(var p in Chainloader.PluginInfos.Values){if(p.Metadata.GUID=="local.satone.studysupervisor")owner=p.Instance;if(p.Metadata.GUID=="com.username.chillaimod")chat=p.Instance;}if(Ready())break;yield return null;}
  if(!Ready()){Check(false,"desk ready");yield break;}
  heroine=F(F(owner,"lookService"),"_heroineService");ai=F(heroine,"_heroineAI");
  var change=AccessTools.Method(ai.GetType(),"ChangeState");var original=Enum.Parse(change.GetParameters()[0].ParameterType,Call(heroine,"GetCurrentAIState").ToString());
  var voice=F(ai,"_heroineVoiceController");var animator=(Animator)F(voice,"_heroineAnimater");int mouth=(int)AccessTools.Field(voice.GetType(),"EnableTalkParameter").GetValue(null);
  var audio=(AudioSource)F(chat,"_audioSource");var oldClip=audio.clip;
  clip=AudioClip.Create("ReadingSpeechTest",48000,1,16000,false);
  patch=new Harmony("local.satone.readingprobe");
  patch.Patch(AccessTools.Method(heroine.GetType(),"ChangeAnimation"),prefix:new HarmonyMethod(typeof(ReadingSpeechProbe),"Body"));
  patch.Patch(AccessTools.Method(heroine.GetType(),"OnStartClickHeroineReaction"),prefix:new HarmonyMethod(typeof(ReadingSpeechProbe),"Begin"));
  patch.Patch(AccessTools.Method(heroine.GetType(),"OnEndClickHeroineReaction"),prefix:new HarmonyMethod(typeof(ReadingSpeechProbe),"End"));
  try {
   foreach(string state in new[]{"WorkBook","BreakReadBook","WorkPC","WorkReport"}){
    Call(ai,"ChangeState",Enum.Parse(change.GetParameters()[0].ParameterType,state));
    deadline=Time.realtimeSinceStartup+15;while(!Ready()&&Time.realtimeSinceStartup<deadline)yield return null;
    yield return new WaitForSecondsRealtime(1);
    Check(Call(heroine,"GetCurrentAIState").ToString()==state,"native activity state entered: "+state);
    var look=F(owner,"lookService");var requestField=(System.Reflection.FieldInfo)F(owner,"requestIdField");long gaze=(long)requestField.GetValue(look);
    bodyChanges=beginCalls=endCalls=0;observe=true;float time=animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
    Speak();yield return new WaitForSecondsRealtime(.4f);
    Check(Own()&&audio.isPlaying&&animator.GetBool(mouth),"activity voice and mouth active: "+state);
    Check(Call(heroine,"GetCurrentAIState").ToString()==state&&bodyChanges==0&&beginCalls==0,"activity preserved without click/base pose: "+state);
    Check((long)requestField.GetValue(look)==gaze,"no forced player gaze: "+state);
    Check(animator.GetCurrentAnimatorStateInfo(0).normalizedTime!=time,"body animation clock continues: "+state);
    yield return new WaitForSecondsRealtime(3);
    Check(!Own()&&!audio.isPlaying&&!animator.GetBool(mouth),"normal end stops mouth: "+state);
    Check(endCalls==0,"no synthetic return/restart of reading state: "+state);observe=false;
   }
   Speak();yield return new WaitForSecondsRealtime(.3f);Call(chat,"InterruptCurrentConversation");yield return null;
   Check(!Own()&&!audio.isPlaying&&!animator.GetBool(mouth),"interrupt releases mouth and audio");
   AccessTools.Field(chat.GetType(),"_abortCurrentConversation").SetValue(chat,false);
   Speak();yield return new WaitForSecondsRealtime(.3f);Call(heroine,"OnStartClickHeroineReaction");yield return null;
   Check(!Own()&&!audio.isPlaying&&!animator.GetBool(mouth)&&Call(heroine,"GetCurrentAIState").ToString()=="ClickHeroine","native interaction preempts reading speech");
   Call(heroine,"OnEndClickHeroineReaction");
   Check((bool)Call(owner,"PreserveActivityPose","BedWorkReadBook")&&!(bool)Call(owner,"PreserveActivityPose","WildCloseWindow"),"bed book included; moving window action excluded");
   Check((bool)Call(owner,"PreserveActivityPose","BedWorkLaptop")&&!(bool)Call(owner,"PreserveActivityPose","LeaveChairGoFar"),"bed laptop included; away movement excluded");
  } finally {
   observe=false;if(running!=null)((MonoBehaviour)chat).StopCoroutine(running);Call(owner,"ReleaseSpeech");patch.UnpatchSelf();audio.clip=oldClip;Destroy(clip);
   Call(ai,"ChangeState",original);File.AppendAllText(report,"DONE failures="+failures+"\n");
  }
 }
}
