using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace StudySupervisor {
 public partial class Plugin {
  object lookService,ownedLook; long ownedRequest;
  MethodInfo manualLook,returnLook,scenarioPlaying,currentState;
  FieldInfo requestIdField,scenarioField,heroineField;
  bool scheduleEnabled;
  float lookSeen;
  int Interval {get {return Math.Max(30,minInterval.Value);}}
  bool SetupScheduledLook(Type type) {
   manualLook=AccessTools.Method(type,"ChangeLookScaleByManual");
   returnLook=AccessTools.Method(type,"PlayFromLook");
   requestIdField=AccessTools.Field(type,"lookRequestId");
   scenarioField=AccessTools.Field(type,"_scenarioReader");
   heroineField=AccessTools.Field(type,"_heroineService");
   scenarioPlaying=AccessTools.Method(AccessTools.TypeByName("Bulbul.ScenarioReader"),"IsPlayingScenario");
   currentState=AccessTools.Method(AccessTools.TypeByName("Bulbul.HeroineService"),"GetCurrentAIState");
   return manualLook!=null && returnLook!=null && requestIdField!=null && scenarioField!=null && heroineField!=null && scenarioPlaying!=null && currentState!=null;
  }
  bool CanObserve() {
   if(lookService==null || Time.realtimeSinceStartup-lookSeen>2 || previewOpen || SettingsVisible || panel) return false;
   try {
    var scenario=scenarioField.GetValue(lookService);var heroine=heroineField.GetValue(lookService);
    if(scenario==null || heroine==null || (bool)scenarioPlaying.Invoke(scenario,null)) return false;
    string state=currentState.Invoke(heroine,null).ToString();
    if(state!="WorkPC" && state!="WorkBook" && state!="WorkReport" && state!="BedWorkReadBook" && state!="BedWorkLaptop" && state!="StairsWork" && state!="SittingStairsWork") return false;
    var chat=Chat;
    return chat!=null && chat.IsReady && !chat.IsBusy && !chat.IsContinuousCallActive;
   } catch {return false;}
  }
  void UpdateSchedule(bool work) {
   bool run=work && enabled.Value;
   if(run && !scheduleEnabled) {nextCheck=Time.realtimeSinceStartup+Interval;status="专注中，等待定时巡查";}
   scheduleEnabled=run;
   if(!run) return;
   if(previewOpen) {nextCheck=Time.realtimeSinceStartup+Interval;return;}
   if(pending) {
    if(!CanObserve() || (ownedLook!=null && !OwnsLook())) Cancel("互动或剧情开始，本次巡查取消");
    return;
   }
   if(Time.realtimeSinceStartup<nextCheck) return;
   if(!cameraEnabled.Value && !screenEnabled.Value) {nextCheck=Time.realtimeSinceStartup+Interval;return;}
   if(!CanObserve()) {nextCheck=Time.realtimeSinceStartup+5;status="等待聪音结束当前互动再巡查";return;}
   nextCheck=Time.realtimeSinceStartup+Interval;
   StartCoroutine(Check(epoch));
  }
  bool BeginScheduledLook() {
   if(!CanObserve()) return false;
   try {
    var ease=Enum.ToObject(manualLook.GetParameters()[2].ParameterType,0);
    manualLook.Invoke(lookService,new object[]{1f,0.8f,ease,null});
    ownedLook=lookService;ownedRequest=(long)requestIdField.GetValue(ownedLook);
    Logger.LogInfo("Scheduled gaze started; interval="+Interval);
    return true;
   } catch(Exception ex) {Logger.LogWarning("Scheduled gaze failed: "+ex.GetType().Name);return false;}
  }
  bool OwnsLook() {
   try {return ownedLook!=null && (long)requestIdField.GetValue(ownedLook)==ownedRequest;} catch {return false;}
  }
  void ReleaseScheduledLook() {
   try {
    // A newer game request owns the head now; never overwrite its animation.
    if(OwnsLook()) returnLook.Invoke(ownedLook,new object[]{0.8f,Enum.ToObject(returnLook.GetParameters()[1].ParameterType,0),(long?)ownedRequest});
   } catch(Exception ex) {Logger.LogWarning("Scheduled gaze return failed: "+ex.GetType().Name);}
   finally {ownedLook=null;}
  }
 }
}
