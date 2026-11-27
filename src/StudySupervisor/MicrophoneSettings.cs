using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace StudySupervisor {
 public partial class Plugin {
  ConfigEntry<string> selectedMicrophone;
  AudioClip microphoneTestClip;string microphoneTestDevice;float microphoneTestStarted,microphoneLastFrameAt;
  readonly float[] microphoneSamples=new float[256];Text microphoneMeter;Image microphoneLevel;
  bool microphoneSelectionReady;
  void SetupMicrophoneSelection() {
   var type=AccessTools.TypeByName("ChillAIMod.AIMod");var method=AccessTools.Method(type,"StartRecording");
   if(method==null) {Logger.LogWarning("Microphone selection unavailable: recording interface missing.");return;}
   harmony.Patch(method,prefix:new HarmonyMethod(typeof(Plugin),"BeforeChatRecording"),transpiler:new HarmonyMethod(typeof(Plugin),"SelectRecordingDevice"));
  }
  static void BeforeChatRecording() {if(Self!=null) Self.StopMicrophoneTest();}
  static IEnumerable<CodeInstruction> SelectRecordingDevice(IEnumerable<CodeInstruction> instructions) {
   var getter=AccessTools.PropertyGetter(typeof(Microphone),"devices");
   var replacement=AccessTools.Method(typeof(Plugin),"ChatMicrophones");int matches=0;
   foreach(var instruction in instructions) {
    if(instruction.Calls(getter)) {instruction.operand=replacement;matches++;}
    yield return instruction;
   }
   if(Self!=null) {Self.microphoneSelectionReady=matches>0;Self.Logger.LogInfo("Microphone selection: patched device enumeration sites="+matches);}
  }
  static string[] ChatMicrophones() {
   var devices=Microphone.devices;
   if(Self==null || string.IsNullOrEmpty(Self.selectedMicrophone.Value)) return devices;
   int index=Array.IndexOf(devices,Self.selectedMicrophone.Value);
   // A disconnected selected device must not silently record a different microphone.
   if(index<0) return new string[0];
   var reordered=(string[])devices.Clone();reordered[index]=devices[0];reordered[0]=devices[index];return reordered;
  }
  bool ChatUsingMicrophone() {
   if(Chat!=null && Chat.IsContinuousCallActive) return true;
   var plugin=AISettingsPlugin;
   try {var field=plugin==null?null:AccessTools.Field(plugin.GetType(),"_isRecording");return field!=null && (bool)field.GetValue(plugin);} catch {return true;}
  }
  string MicrophoneName() {
   var devices=Microphone.devices;string selected=selectedMicrophone.Value;
   if(string.IsNullOrEmpty(selected)) return devices.Length==0?"未检测到麦克风":"系统默认 · "+devices[0];
   return selected+(Array.IndexOf(devices,selected)<0?"（未连接）":"");
  }
  void DrawMicrophoneSettings() {
   NativeText(settingsBody.transform,"麦克风："+MicrophoneName(),19,48);
   NativeButton(settingsBody.transform,"切换麦克风（按设备名称保存）",delegate {
    if(ChatUsingMicrophone()) {MicrophoneNotice("请先结束语音通话或录音，再切换麦克风。");return;}
    StopMicrophoneTest();var devices=Microphone.devices;int index=Array.IndexOf(devices,selectedMicrophone.Value);
    selectedMicrophone.Value=index+1<devices.Length?devices[index+1]:"";Config.Save();RenderSettingsPage();
   }).interactable=microphoneSelectionReady;
   NativeButton(settingsBody.transform,"开始 / 停止麦克风测试",delegate {
    if(microphoneTestClip!=null) {StopMicrophoneTest();MicrophoneNotice("测试已停止，麦克风已释放。");return;}
    if(ChatUsingMicrophone()) {MicrophoneNotice("请先结束语音通话或录音，再进行测试。");return;}
    var devices=ChatMicrophones();if(devices.Length==0) {MicrophoneNotice("所选麦克风未连接，请刷新或切换设备。");return;}
    try {
     microphoneTestDevice=devices[0];microphoneTestStarted=microphoneLastFrameAt=Time.realtimeSinceStartup;
     microphoneTestClip=Microphone.Start(microphoneTestDevice,true,1,16000);
     if(microphoneTestClip==null) {StopMicrophoneTest();MicrophoneNotice("无法打开麦克风，请检查设备权限或占用。");}
     else MicrophoneNotice("本机音量测试中 · 请说话（30 秒后自动停止）");
    } catch {StopMicrophoneTest();MicrophoneNotice("无法打开麦克风，请检查设备权限或占用。");}
   });
   var bar=NativeNode("MicrophoneLevel",settingsBody.transform,12);bar.AddComponent<Image>().color=new Color(.12f,.13f,.22f,.6f);
   var fill=new GameObject("Level",typeof(RectTransform),typeof(Image));fill.transform.SetParent(bar.transform,false);
   microphoneLevel=fill.GetComponent<Image>();microphoneLevel.color=new Color(.25f,.9f,.85f,.85f);microphoneLevel.raycastTarget=false;
   var rect=(RectTransform)fill.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=new Vector2(0,1);rect.offsetMin=rect.offsetMax=Vector2.zero;
   microphoneMeter=NativeText(settingsBody.transform,microphoneSelectionReady?"测试仅显示本机输入音量，不识别、不发送；关闭设置即停止。":"当前 AIChat 版本不支持设备切换。",16,38);
   NativeButton(settingsBody.transform,"刷新麦克风设备",delegate {StopMicrophoneTest();RenderSettingsPage();});
  }
  void MicrophoneNotice(string message) {if(microphoneMeter!=null) microphoneMeter.text=message;}
  void StopMicrophoneTest() {
   if(microphoneTestDevice!=null) {Microphone.End(microphoneTestDevice);microphoneTestDevice=null;}
   if(microphoneTestClip!=null) {Destroy(microphoneTestClip);microphoneTestClip=null;}
   if(microphoneLevel!=null) ((RectTransform)microphoneLevel.transform).anchorMax=new Vector2(0,1);
  }
  void UpdateMicrophoneTest() {
   if(microphoneTestClip==null) return;
   if(!SettingsVisible || settingsPage!=3 || ChatUsingMicrophone()) {StopMicrophoneTest();return;}
   if(Time.realtimeSinceStartup-microphoneTestStarted>30) {StopMicrophoneTest();MicrophoneNotice("测试结束，麦克风已释放。");return;}
   try {
    if(Array.IndexOf(Microphone.devices,microphoneTestDevice)<0) {StopMicrophoneTest();MicrophoneNotice("麦克风已断开。");return;}
    int position=Microphone.GetPosition(microphoneTestDevice);
    if(position<=0) {if(Time.realtimeSinceStartup-microphoneLastFrameAt>5) {StopMicrophoneTest();MicrophoneNotice("未收到音频，请检查麦克风权限或占用。");}return;}
    microphoneLastFrameAt=Time.realtimeSinceStartup;
    int offset=(position-256+microphoneTestClip.samples)%microphoneTestClip.samples;
    if(!microphoneTestClip.GetData(microphoneSamples,offset)) return;
    float sum=0,peak=0;foreach(float sample in microphoneSamples) {sum+=sample*sample;peak=Mathf.Max(peak,Mathf.Abs(sample));}
    float db=20*Mathf.Log10(Mathf.Max(.00001f,Mathf.Sqrt(sum/microphoneSamples.Length)));
    float level=Mathf.Clamp01((db+60)/60);
    if(microphoneLevel!=null) {((RectTransform)microphoneLevel.transform).anchorMax=new Vector2(level,1);microphoneLevel.color=peak>.98f?new Color(1,.4f,.45f):new Color(.25f,.9f,.85f);}
    MicrophoneNotice("本机测试 · "+db.ToString("F0")+" dBFS · "+(peak>.98f?"声音过大":db<-50?"输入较小，请说话":"已收到声音")+" · 不发送音频");
   } catch {StopMicrophoneTest();MicrophoneNotice("音频读取失败，请重新测试。");}
  }
 }
}

