using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
namespace StudySupervisor {
 public partial class Plugin {
  ConfigEntry<float> closedWindowGain;
  object windowAudioService; Component commandWindow; float nextWindowAudio;
  object[] outdoorTypes;
  bool releasingWindowAudio;
  readonly Dictionary<object,float> appliedOutdoorVolumes=new Dictionary<object,float>();
  Component FindCommandWindow() {
   if(commandWindow!=null&&commandWindow.gameObject.scene.IsValid()) return commandWindow;
   foreach(var o in Resources.FindObjectsOfTypeAll(AccessTools.TypeByName("WindowController"))) {
    var c=o as Component;if(c!=null&&c.gameObject.scene.IsValid()) {commandWindow=c;return c;}
   }
   return null;
  }
  static bool OutdoorSound(string name) {
   switch(name) {
    case "Wind":case "Fireworks_First":case "Fireworks_Second":case "WindBell":case "LightRain":case "HeavyRain":case "ThunderRain":
    case "Crickets":case "Frog1":case "Frog2":case "Chicada":case "Higurashi":case "TurtleDove":case "BirdChorus":
    case "Sea":case "City":case "Brook":case "Horizon":case "VinylRain":return true;
    default:return false;
   }
  }
  float WindowGain() {
   if(releasingWindowAudio) return 1f;
   var w=FindCommandWindow();return w!=null&&GProperty(w,"CurrentWindowState").ToString()=="Close"?Mathf.Clamp01(closedWindowGain.Value):1f;
  }
  static void WindowAmbientVolume(object __instance,object __0,ref float __1) {
   if(Self==null) return;
   Self.windowAudioService=__instance;
   if(OutdoorSound(__0.ToString())) {Self.appliedOutdoorVolumes.Remove(__0);try {__1*=Self.WindowGain();}catch {}}
  }
  static void WindowAmbientPlay(object __instance,object __0) {
   if(Self==null) return;Self.windowAudioService=__instance;
   try {var type=GField(__0,"AmbientSound");if(OutdoorSound(type.ToString())) {Self.appliedOutdoorVolumes.Remove(type);GCall(__instance,"ChangeVolume",type,Convert.ToSingle(GField(__0,"Volume")));}}
   catch(Exception ex) {Self.Logger.LogWarning("Window ambience play: "+ex.GetType().Name);}
  }
  void UpdateWindowAudio() {
   if(closedWindowGain==null||Time.realtimeSinceStartup<nextWindowAudio||!HudSceneReady) return;
   nextWindowAudio=Time.realtimeSinceStartup+0.25f;
   try {
    if(commandWindow==null) {windowAudioService=null;appliedOutdoorVolumes.Clear();}
    if(FindCommandWindow()==null)return;
    if(outdoorTypes==null) {
     var selected=new List<object>();foreach(var type in Enum.GetValues(AccessTools.TypeByName("Bulbul.AmbientSoundType")))if(OutdoorSound(type.ToString()))selected.Add(type);
     outdoorTypes=selected.ToArray();
    }
    if(windowAudioService==null) {windowAudioService=GResolve("Bulbul.RoomAmbientSoundService");appliedOutdoorVolumes.Clear();}
    float gain=WindowGain();
    foreach(var type in outdoorTypes) {
     if(!(bool)GCall(windowAudioService,"IsPlaying",type)) {appliedOutdoorVolumes.Remove(type);continue;}
     float volume=Convert.ToSingle(GCall(windowAudioService,"CurrentVolume",type)),effective=volume*gain,previous;
     if(appliedOutdoorVolumes.TryGetValue(type,out previous)&&Mathf.Abs(effective-previous)<.00001f)continue;
     GCall(windowAudioService,"ChangeVolume",type,volume);appliedOutdoorVolumes[type]=effective;
    }
   } catch {windowAudioService=null;appliedOutdoorVolumes.Clear();nextWindowAudio=Time.realtimeSinceStartup+5;}
  }
  void DisposeWindowAudio() {
   releasingWindowAudio=true;
   try {if(windowAudioService!=null&&outdoorTypes!=null)foreach(var type in outdoorTypes)
    if((bool)GCall(windowAudioService,"IsPlaying",type))GCall(windowAudioService,"ChangeVolume",type,GCall(windowAudioService,"CurrentVolume",type));}
   catch {} finally {windowAudioService=null;appliedOutdoorVolumes.Clear();}
  }
 }
}
