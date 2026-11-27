using System;
using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace StudySupervisor {
 public partial class Plugin {
  const string WaitVoiceText="うん、ちょっと待ってね。";
  const string WaitSubtitle="嗯，稍等一下哦。";
  AudioClip waitVoiceClip; AudioSource waitAudio;
  object waitChat; bool waitArmed,waitSaid,waitPlaying,waitCacheLoading,waitDisposed;
  bool waitPlayerRequest=true;
  int waitGeneration; float waitRetryAt,waitAudioUntil;
  Coroutine waitCacheCoroutine; MonoBehaviour waitCacheHost;
  FieldInfo waitOverlayField;

  void SetupSpeechWait(Type chatType) {
   waitOverlayField=AccessTools.Field(chatType,"_currentOverlayTextObj");
   var process=AccessTools.Method(chatType,"AIProcessRoutine");var reply=AccessTools.Method(chatType,"ShowReply");
   if(waitOverlayField==null || process==null || reply==null) throw new MissingMemberException("Speech wait interface changed");
   harmony.Patch(process,postfix:new HarmonyMethod(typeof(Plugin),"WrapWaitAwareProcess"));
   harmony.Patch(reply,postfix:new HarmonyMethod(typeof(Plugin),"WrapDeferredReply"));
  }
  static void WrapWaitAwareProcess(object __instance,string prompt,string inputSource,ref IEnumerator __result) {
   if(Self!=null) __result=Self.WaitAwareProcess(__instance,prompt,inputSource,__result);
  }
  static void WrapDeferredReply(object __instance,string subtitle,ref IEnumerator __result) {
   if(Self!=null) __result=Self.DeferredReply(__instance,subtitle,__result);
  }
  IEnumerator WaitAwareProcess(object chat,string prompt,string source,IEnumerator original) {
   MarkWaitRequest(chat,source);
   var commandRequest=BeginGameCommand(prompt,source);
   try {yield return original;} finally {commandSession.End(commandRequest);}
  }
  static bool IsAwayAction(string state) {
   switch(state) {
    case "WildOpenWindow":case "WildCloseWindow":case "LeaveChairPreparing":
    case "LeaveChairGoSofa":case "LeaveChairGoFar":case "MoveLocation":return true;
    default:return false;
   }
  }
  string CurrentSpeechState() {
   try {return lookService==null?"":currentState.Invoke(heroineField.GetValue(lookService),null).ToString();}
   catch {return "";}
  }
  static bool IsPlayerRequest(string source) {
   return source!="StudySupervisor" && source!="SatoneWeather" && source!="SatoneCompanion";
  }
  void MarkWaitRequest(object chat,string source) {
   CancelWaitSpeech();
   waitPlayerRequest=IsPlayerRequest(source);
   if(!waitPlayerRequest || !IsAwayAction(CurrentSpeechState())) return;
   waitChat=chat;waitArmed=true;
   Logger.LogInfo("Speech wait armed for native away action.");
  }
  Text WaitOverlay(object chat) {
   var obj=chat==null?null:waitOverlayField.GetValue(chat) as GameObject;
   return obj==null?null:obj.GetComponent<Text>();
  }
  T WaitConfig<T>(object chat,string name) {
   return ((ConfigEntry<T>)AccessTools.Field(chat.GetType(),name).GetValue(chat)).Value;
  }
  bool CanFinishSpeechWait() {
   try {
    if(!HudSceneReady || NativeScenarioBusy() || SpeechPose(CurrentSpeechState())==null) return false;
    var heroine=heroineField.GetValue(lookService);
    return (bool)speechAIEnabled.Invoke(heroine,null) && (bool)speechVoiceFinished.Invoke(heroine,null) && (bool)speechCanReact.Invoke(heroine,null);
   } catch {return false;}
  }
  void UpdateSpeechWait() {
   if(waitDisposed) return;
   var chat=AISettingsPlugin;
   // Prewarm the existing voice while idle. A separate coroutine host survives supervision Cancel().
   if(waitVoiceClip==null && !waitCacheLoading && Time.realtimeSinceStartup>=waitRetryAt && chat!=null && HudSceneReady) {
    try {
     if(WaitConfig<bool>(chat,"_enableTts") && (bool)AccessTools.Field(chat.GetType(),"_isTTSServiceReady").GetValue(chat) && (Chat==null || !Chat.IsBusy || waitArmed)) {
      waitRetryAt=Time.realtimeSinceStartup+60;waitCacheLoading=true;waitCacheHost=chat;
      waitCacheCoroutine=chat.StartCoroutine(CacheWaitVoice(chat));
     }
    } catch {waitCacheLoading=false;waitRetryAt=Time.realtimeSinceStartup+60;}
   }
   if(!waitArmed || waitChat==null) return;
   try {
    if((bool)speechAbortField.GetValue(waitChat)) {CancelWaitSpeech();return;}
    if(waitPlaying) {
     if(waitAudio==null || waitAudio.clip!=waitVoiceClip || !waitAudio.isPlaying || Time.realtimeSinceStartup>waitAudioUntil || NativeScenarioBusy()) FinishWaitAudio();
     else {var overlay=WaitOverlay(waitChat);if(overlay!=null) {overlay.text=WaitSubtitle;overlay.color=Color.white;}}
     return;
    }
    if(waitSaid || waitVoiceClip==null || !WaitConfig<bool>(waitChat,"_enableTts") || !IsAwayAction(CurrentSpeechState()) || NativeScenarioBusy()) return;
    var heroine=heroineField.GetValue(lookService);
    if(!(bool)speechVoiceFinished.Invoke(heroine,null)) return;
    var audio=speechAudioField.GetValue(waitChat) as AudioSource;
    if(audio==null || audio.isPlaying) return;
    waitAudio=audio;waitSaid=true;waitPlaying=true;waitAudioUntil=Time.realtimeSinceStartup+waitVoiceClip.length+2;
    speechSpeakingField.SetValue(waitChat,true);
    audio.clip=waitVoiceClip;audio.Play();
    var text=WaitOverlay(waitChat);if(text!=null) {text.text=WaitSubtitle;text.color=Color.white;}
    // No body, mouth, gaze or native state changes while walking/handling the window.
    Logger.LogInfo("Speech wait acknowledgement played once; native action untouched.");
   } catch(Exception ex) {Logger.LogWarning("Speech wait unavailable: "+ex.GetType().Name);CancelWaitSpeech();}
  }
  IEnumerator CacheWaitVoice(object chat) {
   try {
    var url=WaitConfig<string>(chat,"_sovitsUrlConfig").TrimEnd('/')+"/tts";
    yield return AIChat.Services.TTSClient.DownloadVoiceWithRetry(url,WaitVoiceText,"ja",WaitConfig<string>(chat,"_refAudioPathConfig"),WaitConfig<string>(chat,"_promptTextConfig"),WaitConfig<string>(chat,"_promptLangConfig"),Logger,
     delegate(AudioClip clip) {
      if(waitDisposed) {if(clip!=null) Destroy(clip);return;}
      if(clip!=null) {waitVoiceClip=clip;Logger.LogInfo("Speech wait voice cached; seconds="+clip.length.ToString("F1"));}
     },1,30f,WaitConfig<bool>(chat,"_audioPathCheckConfig"));
   } finally {waitCacheLoading=false;}
  }
  IEnumerator DeferredReply(object chat,string subtitle,IEnumerator original) {
   // Also catch an away action that began while the LLM/TTS were preparing the reply.
   if(waitPlayerRequest && !waitArmed && IsAwayAction(CurrentSpeechState())) {waitChat=chat;waitArmed=true;}
   if(!waitArmed || !ReferenceEquals(chat,waitChat)) {yield return original;yield break;}
   int generation=waitGeneration;
   var overlay=WaitOverlay(chat);string text=subtitle;
   if(overlay!=null) overlay.text=waitPlaying?WaitSubtitle:"";
   // No 30-second cutoff for leaving-chair actions: keep the already prepared reply until return.
   while(generation==waitGeneration && !(bool)speechAbortField.GetValue(chat) && (waitPlaying || !CanFinishSpeechWait())) {
    if(overlay!=null) {overlay.text=waitPlaying?WaitSubtitle:"";overlay.color=Color.white;}
    yield return null;
   }
   if(generation!=waitGeneration || (bool)speechAbortField.GetValue(chat)) yield break;
   FinishWaitAudio();waitArmed=false;waitChat=null;
   if(overlay!=null) {overlay.text=text;overlay.color=Color.white;}
   Logger.LogInfo("Speech wait complete; delivering prepared reply.");
   yield return original;
  }
  void FinishWaitAudio() {
   if(!waitPlaying) return;
   if(waitAudio!=null && waitAudio.clip==waitVoiceClip) waitAudio.Stop();
   if(waitChat!=null) {
    speechSpeakingField.SetValue(waitChat,false);
    var overlay=WaitOverlay(waitChat);if(overlay!=null && overlay.text==WaitSubtitle) overlay.text="";
   }
   waitPlaying=false;waitAudio=null;
  }
  void CancelWaitSpeech() {
   waitGeneration++;
   try {FinishWaitAudio();} catch {}
   waitArmed=waitSaid=waitPlaying=false;waitChat=null;waitAudio=null;
  }
  void DisposeSpeechWait() {
   waitDisposed=true;CancelWaitSpeech();
   if(waitCacheHost!=null && waitCacheCoroutine!=null) waitCacheHost.StopCoroutine(waitCacheCoroutine);
   if(waitVoiceClip!=null) Destroy(waitVoiceClip);waitVoiceClip=null;
  }
 }
}
