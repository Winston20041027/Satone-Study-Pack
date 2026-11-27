using System;
using System.Collections;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
[BepInPlugin("local.satone.uiprobe","UI and device regression","1.0.0")]
public class UiDeviceProbe:BaseUnityPlugin {
 object owner;string report;int failures;
 object F(object o,string n){return AccessTools.Field(o.GetType(),n).GetValue(o);}
 void Set(object o,string n,object v){AccessTools.Field(o.GetType(),n).SetValue(o,v);}
 object Call(object o,string n,params object[] a){return AccessTools.Method(o.GetType(),n).Invoke(o,a);}
 bool P(string n){return (bool)AccessTools.Property(owner.GetType(),n).GetValue(owner,null);}
 void Check(bool ok,string s){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+s+"\n");if(!ok)failures++;}
 new ConfigEntry<T> Config<T>(string n){return (ConfigEntry<T>)F(owner,n);}
 IEnumerator Start(){
  report=Path.Combine(Paths.GameRootPath,"ModIntegration/ui-device-probe.txt");File.WriteAllText(report,"UI / local devices / gaze integration (no images or audio uploaded or saved)\n");
  float until=Time.realtimeSinceStartup+150;
  while(Time.realtimeSinceStartup<until){foreach(var p in Chainloader.PluginInfos.Values)if(p.Metadata.GUID=="local.satone.studysupervisor")owner=p.Instance;if(owner!=null&&P("HudSceneReady")&&F(owner,"composerRoot")!=null&&F(owner,"settingsRoot")!=null)break;yield return null;}
  if(owner==null||F(owner,"settingsRoot")==null){Check(false,"UI initialized");yield break;}
  bool enabled=Config<bool>("enabled").Value,camera=Config<bool>("cameraEnabled").Value,open=(bool)F(owner,"composerOpen");int cameraIndex=Config<int>("cameraIndex").Value,page=(int)F(owner,"settingsPage");bool settings=P("SettingsVisible");
  try {
   Config<bool>("enabled").Value=false;Call(owner,"Cancel","回归测试：暂停巡查");
   Check(!open,"chat starts closed");
   var input=(InputField)F(owner,"composerInput");Check(((Text)input.placeholder).text=="","chat placeholder empty");
   var composer=(GameObject)F(owner,"composerRoot");var geometry=composer.GetComponent(AccessTools.TypeByName("StudySupervisor.ChatWindowGeometry"));
   var rect=(RectTransform)composer.transform;Vector2 pos=rect.anchoredPosition,size=rect.sizeDelta;
   Set(owner,"composerOpen",true);Call(owner,"UpdateChatComposer");Check(composer.activeSelf,"chat opens");
   Call(geometry,"Adjust",pos+new Vector2(30,20),size+new Vector2(40,20));Check(rect.sizeDelta!=size,"chat resize works");Call(geometry,"Adjust",pos,size);
   Set(owner,"composerOpen",false);Call(owner,"UpdateChatComposer");
   if(!P("SettingsVisible"))Call(owner,"ToggleUnifiedSettings");yield return new WaitForSecondsRealtime(.5f);
   Check(P("SettingsVisible"),"unified settings opens");
   for(int i=0;i<5;i++){Set(owner,"settingsPage",i);Call(owner,"RenderSettingsPage");yield return null;var body=(GameObject)F(owner,"settingsBody");Check(body.transform.childCount>0,"settings page renders "+i);}
   Set(owner,"settingsPage",3);Call(owner,"RenderSettingsPage");yield return null;
   Check((bool)F(owner,"microphoneSelectionReady"),"ASR microphone selection hook installed");
   var devices=Microphone.devices;File.AppendAllText(report,"Microphone devices="+devices.Length+"\n");
   if(devices.Length>0&&!(bool)Call(owner,"ChatUsingMicrophone")) {
    var button=((GameObject)F(owner,"settingsBody")).GetComponentsInChildren<Button>(true).FirstOrDefault(b=>b.GetComponentsInChildren<Text>(true).Any(t=>t.text.Contains("开始 / 停止麦克风测试")));
    Check(button!=null,"microphone test control exists");
    if(button!=null){button.onClick.Invoke();yield return new WaitForSecondsRealtime(1.2f);Check(F(owner,"microphoneTestClip")!=null,"local microphone gets audio buffer");Call(owner,"StopMicrophoneTest");Check(F(owner,"microphoneTestClip")==null,"microphone test releases buffer");}
   }
   Set(owner,"settingsPage",0);Call(owner,"RenderSettingsPage");Config<bool>("cameraEnabled").Value=true;Call(owner,"RefreshCameraDevices");
   var cameras=(WebCamDevice[])F(owner,"cameraDevices");File.AppendAllText(report,"Camera devices="+cameras.Length+"\n");
   for(int i=0;i<cameras.Length;i++) {
    // Exercise known physical hardware. Unstarted virtual DirectShow providers
    // can crash Unity natively (not catchable by C#); enumerate them without opening.
    if(cameras[i].name!="HD Webcam"&&cameras[i].name.IndexOf("OBSBOT Tiny 2",StringComparison.OrdinalIgnoreCase)<0) {
     File.AppendAllText(report,"SKIP unopened camera provider: "+cameras[i].name+"\n");continue;
    }
    Config<int>("cameraIndex").Value=i;Call(owner,"StartPreview");until=Time.realtimeSinceStartup+17;
    while(!(bool)F(owner,"previewReady")&&Time.realtimeSinceStartup<until)yield return null;
    Check((bool)F(owner,"previewReady"),"camera first frame: "+cameras[i].name);
    Check(!(bool)Call(owner,"CanObserve"),"supervision paused during camera preview");Call(owner,"StopPreview");yield return null;
    Check(F(owner,"previewCamera")==null,"camera released after preview");
   }
   if(P("SettingsVisible"))Call(owner,"ToggleUnifiedSettings");yield return new WaitForSecondsRealtime(.3f);
   Check(!P("SettingsVisible"),"settings closes");
   Check(F(owner,"previewCamera")==null&&F(owner,"microphoneTestClip")==null,"settings close releases devices");
   var heroine=F(F(owner,"lookService"),"_heroineService");var ai=F(heroine,"_heroineAI");var change=AccessTools.Method(ai.GetType(),"ChangeState");
   var before=Enum.Parse(change.GetParameters()[0].ParameterType,Call(heroine,"GetCurrentAIState").ToString());
   try {
    Call(ai,"ChangeState",Enum.Parse(change.GetParameters()[0].ParameterType,"WorkPC"));yield return new WaitForSecondsRealtime(2);
    // AIChat.IsReady means TTS health is ready. Cold model startup can finish
    // after UI/devices; do not mistake that intentional gate for a gaze failure.
    until=Time.realtimeSinceStartup+90;while(!(bool)Call(owner,"CanObserve")&&Time.realtimeSinceStartup<until)yield return null;
    bool started=(bool)Call(owner,"BeginScheduledLook");Check(started,"native supervision gaze starts in work pose");
    if(started){yield return new WaitForSecondsRealtime(1);Check((bool)Call(owner,"OwnsLook"),"gaze ownership retained");Call(owner,"ReleaseScheduledLook");Check(!(bool)Call(owner,"OwnsLook"),"gaze ownership released");}
   } finally {Call(owner,"ReleaseScheduledLook");Call(ai,"ChangeState",before);}
  } finally {
   Call(owner,"StopPreview");Call(owner,"StopMicrophoneTest");Config<bool>("cameraEnabled").Value=camera;Config<int>("cameraIndex").Value=cameraIndex;Config<bool>("enabled").Value=enabled;
   Set(owner,"settingsPage",page);Set(owner,"composerOpen",open);Call(owner,"RenderSettingsPage");if(P("SettingsVisible")!=settings)Call(owner,"ToggleUnifiedSettings");
   File.AppendAllText(report,"DONE failures="+failures+"\n");
  }
 }
}
