using System;
using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
namespace StudySupervisor {
 public partial class Plugin {
  readonly GameCommandSession commandSession=new GameCommandSession();


  static object GField(object o,string name) {return NativeGameAccess.Field(o,name);}
  static object GCall(object o,string name,params object[] args) {return NativeGameAccess.Call(o,name,args);}
  static object GProperty(object o,string name) {return NativeGameAccess.Property(o,name);}
  static object GResolve(string name) {return NativeGameAccess.Resolve(name);}
  void SetupGameCommands() {
   closedWindowGain=Config.Bind("GameCommands","ClosedWindowOutdoorGain",0.25f,"关窗后的室外环境音比例，0到1；不会修改环境音滑块或存档音量。");
   try {
    harmony.Patch(AccessTools.Method(AccessTools.TypeByName("Bulbul.RoomAmbientSoundService"),"ChangeVolume"),prefix:new HarmonyMethod(typeof(Plugin),"WindowAmbientVolume"));
    harmony.Patch(AccessTools.Method(AccessTools.TypeByName("Bulbul.RoomAmbientSoundService"),"Play"),postfix:new HarmonyMethod(typeof(Plugin),"WindowAmbientPlay"));
    Logger.LogInfo("Game commands ready: music, focus timer, native window and outdoor attenuation.");
   } catch(Exception ex) {Logger.LogError("Window audio hooks unavailable: "+ex.GetType().Name);}
  }
  GameCommandRequest BeginGameCommand(string prompt,string source) {return commandSession.Begin(prompt,source);}
  void EndGameCommand() {commandSession.Cancel();}
  internal IEnumerator ApplyGameCommand(string prompt,Action<string> result) {
   var request=commandSession.Current;
   if(request==null||request.Consumed||prompt!=request.Prompt) yield break;
   if(request.Command==null) {if(request.ResolutionNote!=null) result(request.ResolutionNote);yield break;}
   request.Consumed=true;var c=request.Command;
   string response=null;IEnumerator routine=ExecuteGameCommand(c,delegate(string r){response=r;});
   // Catch reflection failures without interrupting the regular chat cleanup path.
   try {
    while(true) {
     bool more=false;Exception error=null;
     try {more=routine.MoveNext();} catch(Exception ex) {error=ex;}
     if(error!=null) {Logger.LogWarning("Game command failed: "+error.GetType().Name);response="操作未能完成，不要声称成功";break;}
     if(!more) break;yield return routine.Current;
    }
   } finally {var d=routine as IDisposable;if(d!=null)d.Dispose();}
   result(response??"操作未完成");
  }
  IEnumerator ExecuteGameCommand(GameCommand c,Action<string> result) {
   if(!HudSceneReady) {result("还未进入房间，操作未执行");yield break;}
   if(c.Kind=="invalidVolume"||c.Kind=="invalidTimer") {result(c.Kind=="invalidVolume"?"音乐音量需要在0到100之间，未修改":"专注时长需要在1到999分钟之间，未修改");yield break;}
   if(c.Kind=="window") {
    var window=FindCommandWindow();if(window==null) {result("当前场景没有可用的窗户");yield break;}
    string desired=c.Value==1?"Open":"Close";
    if(GProperty(window,"CurrentWindowState").ToString()==desired) {result(c.Value==1?"窗户本来已经开着":"窗户本来已经关着");yield break;}
    float until=Time.realtimeSinceStartup+120;
    while(!CanStartWindowCommand()&&Time.realtimeSinceStartup<until) yield return null;
    if(!CanStartWindowCommand()) {result("她还在忙，开关窗未执行");yield break;}
    var ai=GField(heroineField.GetValue(lookService),"_heroineAI");
    bool dispatched=false;
    // Let the current native state finish first, then use the same wild-motion path as the game.
    GCall(ai,"ChangeCurrentMatcheAction",false);
    Action action=delegate {
     GCall(GField(ai,"_actionStateMachine"),"Dispatch",c.Value==1?9:10);
     dispatched=true;
     // Native ReadyFinishState waits for the window animation before resuming the current activity.
     GCall(ai,"ChangeCurrentMatcheAction",false);
    };
    AccessTools.Field(ai.GetType(),"_changeNextAction").SetValue(ai,action);
    until=Time.realtimeSinceStartup+90;
    try {
     while(Time.realtimeSinceStartup<until && (!dispatched||IsAwayAction(CurrentSpeechState())||!CanFinishSpeechWait())) yield return null;
    } finally {
     // Cancel a queued request when the conversation is interrupted; an already-started native action finishes normally.
     if(!dispatched&&ReferenceEquals(GField(ai,"_changeNextAction"),action)) GCall(ai,"ChangeCurrentMatcheAction",false);
    }
    bool changed=GProperty(window,"CurrentWindowState").ToString()==desired;
    Logger.LogInfo("Game command window verified="+changed+" state="+desired);
    result(changed?(c.Value==1?"窗户已打开，窗外环境音已恢复":"窗户已关上，窗外环境音已降低"):"开关窗未完成，不要声称成功");yield break;
   }
   if(c.Kind=="volume"||c.Kind=="volumeDelta"||c.Kind=="mute") {
    var service=GResolve("Bulbul.SettingService");var mixer=Enum.Parse(AccessTools.TypeByName("Bulbul.AudioMixerType"),"Music");
    var save=AccessTools.Property(AccessTools.TypeByName("Bulbul.SaveDataManager"),"Instance").GetValue(null,null);
    var info=GCall(GProperty(save,"SettingData"),"GetVolumeInfo",mixer);
    if(c.Kind=="mute") {
     GCall(service,c.Value==1?"ActivateAudioMixerMute":"DeactivateAudioMixerMute",mixer);
     bool muted=(bool)GProperty(GField(info,"IsMute"),"Value");result(muted?"音乐已静音":"音乐已取消静音");
    } else {
     float before=Convert.ToSingle(GProperty(GProperty(info,"RawValue"),"Value"));
     float value=Mathf.Clamp01(c.Kind=="volume"?c.Value/100f:before+c.Value/100f);
     GCall(service,"ChangeAudioMixerVolume",mixer,value);
     GCall(service,"DeactivateAudioMixerMute",mixer);
     float after=Convert.ToSingle(GProperty(info,"Value"));
     result("音乐音量实际为"+Mathf.RoundToInt(after*100)+"%");
    }
    yield break;
   }
   var pomodoro=GResolve("Bulbul.PomodoroService");
   if(!(bool)GCall(pomodoro,"IsActiveInput")) {result("当前计时器正在处理操作，请稍后再试，未修改");yield break;}
   string state=GField(pomodoro,"_mainState").ToString();
   if(c.Kind=="start") {
    if(state!="Idle") {result("已有计时任务，保留当前进度；如需继续暂停中的计时请说继续专注");yield break;}
    if(timer!=null&&(bool)GCall(timer,"IsTimerRunning")) {result("另一个计时器正在运行，未重置");yield break;}
    if(c.Value>0) GCall(pomodoro,"SetWorkMinutes",c.Value);
    GCall(pomodoro,"StartPomodoro");
    result(GField(pomodoro,"_mainState").ToString()=="Work"?"已开始原版专注计时"+(c.Value>0?"，"+c.Value+"分钟":"，沿用原有时长"):"计时未启动");
   } else if(c.Kind=="pause") {
    if(state=="Work"||state=="Rest") GCall(pomodoro,"PlayOrPausePomodoroTimer");
    result(GField(pomodoro,"_mainState").ToString()=="Pause"?"计时已暂停，保留进度":"当前没有正在运行的番茄计时");
   } else if(c.Kind=="resume") {
    if(state=="Pause") GCall(pomodoro,"PlayOrPausePomodoroTimer");
    state=GField(pomodoro,"_mainState").ToString();result(state=="Work"||state=="Rest"?"计时正在继续":"当前没有可恢复的番茄计时");
   }
  }
  bool CanStartWindowCommand() {
   if(!CanFinishSpeechWait()) return false;
   try {
    var ai=GField(heroineField.GetValue(lookService),"_heroineAI");
    return Convert.ToInt32(GProperty(GField(ai,"heroineLocationService"),"CurrentLocation"))==0
     && Convert.ToInt32(GField(ai,"_currentUpdateState"))==0;
   } catch {return false;}
  }
 }
}
