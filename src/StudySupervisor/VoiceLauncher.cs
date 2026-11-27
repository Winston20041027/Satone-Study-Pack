using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace StudySupervisor {
 public partial class Plugin {
  GameObject voiceLauncher; Button voiceButton; Text voiceLabel; NativeHudButton voiceGlyph;
  Font voiceFont; string voiceNotice; float voiceNoticeUntil;
  void UpdateVoiceLauncher() {
   bool visible=HudSceneReady && !AnySettingsVisible && !panel;
   if(voiceLauncher!=null) voiceLauncher.SetActive(visible);
   if(!visible) return;
   var chat=Chat;
   if(voiceLauncher==null) {
    if(chat==null || EventSystem.current==null) return;
    voiceLauncher=new GameObject("SatoneVoiceLauncher",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
    DontDestroyOnLoad(voiceLauncher);
    var canvas=voiceLauncher.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=200;
    var scaler=voiceLauncher.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
    var node=new GameObject("VoiceCall",typeof(RectTransform),typeof(Button));node.transform.SetParent(voiceLauncher.transform,false);
    var r=node.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=new Vector2(1,0);r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(-160,82);r.sizeDelta=new Vector2(80,80);
    voiceButton=node.GetComponent<Button>();voiceButton.onClick.AddListener(ToggleVoiceCall);
    var colors=voiceButton.colors;colors.highlightedColor=new Color(.65f,1,1);colors.pressedColor=new Color(1,.55f,.8f);voiceButton.colors=colors;
    voiceFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Arial"},16);
    var label=new GameObject("CallStatus",typeof(RectTransform),typeof(Text));label.transform.SetParent(node.transform,false);
    var lr=label.GetComponent<RectTransform>();lr.anchorMin=lr.anchorMax=new Vector2(.5f,0);lr.pivot=new Vector2(.5f,1);lr.anchoredPosition=new Vector2(0,-5);lr.sizeDelta=new Vector2(220,28);
    label.AddComponent<NativeGameLabel>();voiceLabel=label.GetComponent<Text>();voiceLabel.font=voiceFont;voiceLabel.fontSize=16;voiceLabel.alignment=TextAnchor.MiddleCenter;voiceLabel.color=Color.white;voiceLabel.raycastTarget=false;
    var shadow=label.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.85f);shadow.effectDistance=new Vector2(1,-1);
    voiceGlyph=AttachNativeHud(node,label,true);
    Logger.LogInfo("Voice launcher ready: click microphone to start/end continuous conversation.");
   }
   bool active=chat!=null && chat.IsContinuousCallActive;
   voiceButton.interactable=chat!=null && (active || chat.IsReady);
   voiceGlyph.SetActiveCall(active);
   voiceLabel.text=Time.realtimeSinceStartup<voiceNoticeUntil?voiceNotice:active?(chat.IsBusy?"通话中 · 回复中":"通话中 · 请说话"):chat!=null && chat.IsReady?"语音聊天":"语音服务准备中";
  }
  void ToggleVoiceCall() {
   StopMicrophoneTest();
   var chat=Chat;if(chat==null) return;
   if(!chat.IsContinuousCallActive && ChatMicrophones().Length==0) {voiceNotice="所选麦克风未连接";voiceNoticeUntil=Time.realtimeSinceStartup+4;return;}
   bool wasActive=chat.IsContinuousCallActive;string error;bool ok;
   try {ok=wasActive?chat.TryStopContinuousCall(out error):chat.TryStartContinuousCall(out error);}
   catch(Exception ex) {ok=false;Logger.LogWarning("Voice launcher failed: "+ex.GetType().Name);}
   voiceNotice=ok?(wasActive?"通话已结束":"已接通 · 请说话"):"无法接通，请检查麦克风";
   voiceNoticeUntil=Time.realtimeSinceStartup+4;
   Logger.LogInfo("Voice launcher: "+(ok?(wasActive?"call stopped":"call started"):"call unavailable"));
  }
  void DisposeVoiceLauncher() {RestoreYellowHint();StopMicrophoneTest();if(voiceLauncher!=null) Destroy(voiceLauncher);if(voiceFont!=null) Destroy(voiceFont);foreach(var sprite in ownedHudSprites) if(sprite!=null) Destroy(sprite);ownedHudSprites.Clear();}
 }
}
