using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace StudySupervisor {
 public partial class Plugin {
  MethodInfo speechCanReact,speechBegin,speechEnd,speechChange,speechAIEnabled,speechVoiceFinished,speechMouth;
  FieldInfo speechAudioField,speechSpeakingField,speechAbortField,speechAIField;
  object speechHeroine,speechAI,speechChat,speechLook;
  AudioSource speechAudio; AudioClip speechClip;
  long speechLookRequest; int speechGeneration; bool speechEntering;
  string speechActivityState;
  float speechHeartbeat;

  void SetupSpeechAnimation() {
   try {
    var chatType=AccessTools.TypeByName("ChillAIMod.AIMod");
    var heroineType=AccessTools.TypeByName("Bulbul.HeroineService");
    speechCanReact=AccessTools.Method(heroineType,"IsPossibleClickHeroineReaction");
    speechBegin=AccessTools.Method(heroineType,"OnStartClickHeroineReaction");
    speechEnd=AccessTools.Method(heroineType,"OnEndClickHeroineReaction");
    speechChange=AccessTools.Method(heroineType,"ChangeAnimation");
    speechAIEnabled=AccessTools.Method(heroineType,"GetHeroineAIUse");
    speechVoiceFinished=AccessTools.PropertyGetter(heroineType,"IsFinishedVoice");
    speechMouth=AccessTools.Method(heroineType,"DebugSetTalkAnimation");
    speechAIField=AccessTools.Field(heroineType,"_heroineAI");
    speechAudioField=AccessTools.Field(chatType,"_audioSource");
    speechSpeakingField=AccessTools.Field(chatType,"_isAISpeaking");
    speechAbortField=AccessTools.Field(chatType,"_abortCurrentConversation");
    var play=AccessTools.Method(chatType,"PlayNativeAnimation");
    var tick=AccessTools.Method(AccessTools.TypeByName("HeroineAI"),"UpdateHeroineAI");
    foreach(var member in new MemberInfo[]{speechCanReact,speechBegin,speechEnd,speechChange,speechAIEnabled,speechVoiceFinished,speechMouth,speechAIField,speechAudioField,speechSpeakingField,speechAbortField,play,tick})
     if(member==null) throw new MissingMemberException("Speech animation interface changed");
    harmony.Patch(tick,prefix:new HarmonyMethod(typeof(Plugin),"BeforeSpeechAITick"));
    harmony.Patch(speechBegin,prefix:new HarmonyMethod(typeof(Plugin),"BeforeNativeSpeech"));
    foreach(string name in new[]{"InterruptCurrentConversation","CleanupConversationUI","OnDestroy"}) {
     var method=AccessTools.Method(chatType,name);
     if(method!=null) harmony.Patch(method,prefix:new HarmonyMethod(typeof(Plugin),"BeforeSpeechCleanup"));
    }
    harmony.Patch(play,prefix:new HarmonyMethod(typeof(Plugin),"ReplaceSpeechAnimation"));
    SetupSpeechWait(chatType);
    Logger.LogInfo("Speech animation coordination ready: native interaction ownership, safe transitions, no random body overrides.");
   } catch(Exception ex) {Logger.LogError("Speech animation setup failed: "+ex.GetType().Name);}
  }
  static bool ReplaceSpeechAnimation(object __instance,AudioClip voiceClip,ref IEnumerator __result) {
   if(Self==null) return true;
   __result=Self.CoordinatedSpeech(__instance,voiceClip);return false;
  }
  static void BeforeSpeechCleanup() {if(Self!=null) {Self.CancelWaitSpeech();Self.ReleaseSpeech();}}
  static void BeforeNativeSpeech() {if(Self!=null && !Self.speechEntering) {Self.CancelWaitSpeech();Self.ReleaseSpeech();}}
  static bool BeforeSpeechAITick(object __instance) {
   if(Self==null || Self.speechHeroine==null || !ReferenceEquals(Self.speechAI,__instance)) return true;
   if(Self.OwnsSpeech()) return false;
   Self.ReleaseSpeech();return true;
  }
  // Only settled activity states have a known compatible seated conversation pose.
  static string SpeechPose(string state) {
   switch(state) {
    case "WorkPC":case "WorkBook":case "WorkReport":case "BreakMovie":case "BreakReadBook":
    case "BreakListenMusic":case "BreakTeaTime":case "BreakForward":return "Base001";
    case "BedWorkReadBook":case "BedWorkLaptop":case "BedBreak":return "Bed_WantTalk_Base001";
    case "StairsWork":case "StairsBreak":return "Stairs_WantTalk_Base001";
    case "SittingStairsWork":case "SittingStairsBreakDrink":return "Stairs_Middle_WantTalk_Base001";
    default:return null;
   }
  }
  static bool PreserveActivityPose(string state) {
   return state=="WorkBook" || state=="BreakReadBook" || state=="BedWorkReadBook" || state=="WorkPC" || state=="WorkReport" || state=="BedWorkLaptop";
  }
  bool NativeScenarioBusy() {
   var scenario=lookService==null?null:scenarioField.GetValue(lookService);
   return scenario==null || (bool)scenarioPlaying.Invoke(scenario,null);
  }
  bool SpeechAborted(object chat,int generation) {
   return Self!=this || generation!=speechGeneration || chat==null || (bool)speechAbortField.GetValue(chat);
  }
  bool TryBeginSpeech(object chat,AudioClip clip) {
   try {
    if(!HudSceneReady || lookService==null || NativeScenarioBusy()) return false;
    var heroine=heroineField.GetValue(lookService);
    if(heroine==null || !(bool)speechAIEnabled.Invoke(heroine,null) || !(bool)speechVoiceFinished.Invoke(heroine,null)) return false;
    string state=currentState.Invoke(heroine,null).ToString();
    string pose=SpeechPose(state);
    if(pose==null || !(bool)speechCanReact.Invoke(heroine,null)) return false;
    var audio=speechAudioField.GetValue(chat) as AudioSource;if(audio==null) return false;
    var ai=speechAIField.GetValue(heroine);
    bool preserve=PreserveActivityPose(state);
    // Do not acquire an activity pose while a native transition is already queued.
    if(preserve && Convert.ToInt32(AccessTools.Field(ai.GetType(),"_currentUpdateState").GetValue(ai))!=0) return false;
    if(preserve) {
     speechHeroine=heroine;speechAI=ai;speechChat=chat;speechAudio=audio;speechClip=clip;
     speechActivityState=state;speechHeartbeat=Time.realtimeSinceStartup;
     Logger.LogInfo("Speech animation acquired; preserve activity="+state);
     return true;
    }
    object animation=Enum.Parse(speechChange.GetParameters()[0].ParameterType,pose);
    ReleaseScheduledLook();
    speechHeroine=heroine;speechAI=speechAIField.GetValue(heroine);speechChat=chat;speechAudio=audio;speechClip=clip;
    speechEntering=true;
    try {speechBegin.Invoke(heroine,null);} finally {speechEntering=false;}
    speechChange.Invoke(heroine,new[]{animation});
    manualLook.Invoke(lookService,new object[]{1f,.8f,Enum.ToObject(manualLook.GetParameters()[2].ParameterType,0),null});
    speechLook=lookService;speechLookRequest=(long)requestIdField.GetValue(speechLook);
    speechHeartbeat=Time.realtimeSinceStartup;
    Logger.LogInfo("Speech animation acquired; pose="+pose);
    return true;
   } catch(Exception ex) {Logger.LogWarning("Speech transition unavailable: "+ex.GetType().Name);ReleaseSpeech();return false;}
  }
  bool OwnsSpeech() {
   try {return speechHeroine!=null && !NativeScenarioBusy() && currentState.Invoke(speechHeroine,null).ToString()==(speechActivityState??"ClickHeroine");}
   catch {return false;}
  }
  IEnumerator CoordinatedSpeech(object chat,AudioClip clip) {
   ReleaseSpeech();int generation=speechGeneration;
   if(clip==null) yield break;
   float deadline=Time.realtimeSinceStartup+30f;
   while(!SpeechAborted(chat,generation) && !TryBeginSpeech(chat,clip)) {
    if(Time.realtimeSinceStartup>=deadline) {Logger.LogWarning("Speech deferred past 30s; keeping subtitles without interrupting native scene.");yield break;}
    yield return null;
   }
   if(SpeechAborted(chat,generation)) yield break;
   try {
    // Let the native transition put down props before starting the voice.
    float settle=Time.realtimeSinceStartup+(speechActivityState==null?.85f:0f);
    while(Time.realtimeSinceStartup<settle && OwnsSpeech() && !SpeechAborted(chat,generation)) {
     speechHeartbeat=Time.realtimeSinceStartup;yield return null;
    }
    if(!OwnsSpeech() || SpeechAborted(chat,generation)) yield break;
    speechSpeakingField.SetValue(chat,true);speechMouth.Invoke(speechHeroine,new object[]{true});
    speechAudio.clip=clip;speechAudio.Play();
    float end=Time.realtimeSinceStartup+clip.length+5f;
    do {
     speechHeartbeat=Time.realtimeSinceStartup;yield return null;
    } while(!SpeechAborted(chat,generation) && OwnsSpeech() && speechAudio!=null && speechAudio.clip==clip && speechAudio.isPlaying && Time.realtimeSinceStartup<end);
   } finally {if(generation==speechGeneration) ReleaseSpeech();}
  }
  void UpdateSpeechAnimation() {
   if(speechHeroine!=null && (!OwnsSpeech() || Time.realtimeSinceStartup-speechHeartbeat>2f)) ReleaseSpeech();
  }
  void ReleaseSpeech() {
   speechGeneration++;
   var heroine=speechHeroine;var chat=speechChat;var audio=speechAudio;var clip=speechClip;
   bool owns=OwnsSpeech();var look=speechLook;long requestId=speechLookRequest;
   bool preserve=speechActivityState!=null;speechActivityState=null;
   speechHeroine=speechAI=speechChat=speechLook=null;speechAudio=null;speechClip=null;
   try {if(audio!=null && audio.clip==clip) audio.Stop();if(chat!=null) speechSpeakingField.SetValue(chat,false);} catch {}
   // A forced native state change may bypass the click hook. Clear our activity-speech
   // mouth flag unless a newer native voice has already taken ownership of it.
   if(preserve && !owns && heroine!=null) {
    try {if((bool)speechVoiceFinished.Invoke(heroine,null)) speechMouth.Invoke(heroine,new object[]{false});} catch {}
   }
   // Never restore a stale body/face over a newer native story or location transition.
   if(owns) {
    try {speechMouth.Invoke(heroine,new object[]{false});} catch {}
    if(!preserve) try {speechEnd.Invoke(heroine,null);} catch(Exception ex) {Logger.LogWarning("Speech state restore failed: "+ex.GetType().Name);}
   }
   try {
    if(look!=null && (long)requestIdField.GetValue(look)==requestId)
     returnLook.Invoke(look,new object[]{.8f,Enum.ToObject(returnLook.GetParameters()[1].ParameterType,0),(long?)requestId});
   } catch {}
   if(heroine!=null) Logger.LogInfo("Speech animation released; nativeOwner="+(!owns));
  }
 }
}
