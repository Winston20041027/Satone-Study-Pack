using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace StudySupervisor {
 public partial class Plugin {
  ConfigEntry<bool> showYellowHints;
  GameObject composerRoot;ChatComposeInput composerInput;Button composerSend;
  bool composerOpen=false;
  ConfigEntry<float> composerX,composerY,composerWidth,composerHeight;
  FieldInfo overlayTextField;Text hiddenYellowText;bool originalHintEnabled;
  GameObject ChatNode(string name,Transform parent,Vector2 anchor,Vector2 position,Vector2 size) {
   var node=new GameObject(name,typeof(RectTransform));node.transform.SetParent(parent,false);
   var rect=(RectTransform)node.transform;rect.anchorMin=rect.anchorMax=anchor;rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=position;rect.sizeDelta=size;return node;
  }
  Text ChatText(Transform parent,string name,string value,Vector2 position,Vector2 size,int fontSize) {
   var node=ChatNode(name,parent,new Vector2(.5f,.5f),position,size);var text=node.AddComponent<Text>();text.font=voiceFont;text.fontSize=fontSize;text.color=nativeInk;text.text=value;text.supportRichText=false;text.raycastTarget=false;text.alignment=TextAnchor.MiddleLeft;return text;
  }
  Button ChatButton(Transform parent,string title,Vector2 position,Vector2 size,Action action) {
   var node=ChatNode(title,parent,new Vector2(.5f,.5f),position,size);ChatActionGlyph glyph=null;if(title!="聊天") {glyph=node.AddComponent<ChatActionGlyph>();glyph.kind=title=="发送"?1:2;}
   var button=node.AddComponent<Button>();button.targetGraphic=glyph;button.onClick.AddListener(delegate{action();});
   var colors=button.colors;colors.highlightedColor=new Color(.65f,1,1);colors.pressedColor=new Color(1,.55f,.8f);button.colors=colors;
   var label=ChatText(node.transform,"HoverHint",title,Vector2.zero,new Vector2(120,28),16);label.alignment=TextAnchor.MiddleCenter;
   var hintRect=label.rectTransform;hintRect.anchorMin=hintRect.anchorMax=new Vector2(.5f,1);hintRect.pivot=new Vector2(.5f,0);hintRect.anchoredPosition=new Vector2(0,5);
   label.gameObject.AddComponent<NativeGameLabel>();if(title=="聊天") AttachNativeHud(node,label.gameObject,false);else node.AddComponent<HudHoverHint>().Initialize(label.gameObject);return button;
  }
  void UpdateChatComposer() {
   if(voiceLauncher==null || !voiceLauncher.activeSelf) return;
   if(composerRoot==null) {
    composerX=Config.Bind("ChatUI","PositionX",.5f,"聊天框中心横向位置（屏幕比例）。");
    composerY=Config.Bind("ChatUI","PositionY",.17f,"聊天框中心纵向位置（屏幕比例）。");
    composerWidth=Config.Bind("ChatUI","Width",640f,"聊天框宽度。");composerHeight=Config.Bind("ChatUI","Height",100f,"聊天框高度。");
    composerRoot=ChatNode("SatoneChatComposer",voiceLauncher.transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(composerWidth.Value,composerHeight.Value));
    composerRoot.AddComponent<Image>().color=new Color(.10f,.12f,.20f,.38f);var composerFrame=AddNativeFrame(composerRoot);composerFrame.accent=false;
    var geometry=composerRoot.AddComponent<ChatWindowGeometry>();geometry.Initialize(new Vector2(composerX.Value,composerY.Value),delegate(Vector2 position,Vector2 size) {composerX.Value=position.x;composerY.Value=position.y;composerWidth.Value=size.x;composerHeight.Value=size.y;Config.Save();});
    var move=composerRoot.AddComponent<ChatWindowGrip>();move.geometry=geometry;
    var close=ChatButton(composerRoot.transform,"收起",Vector2.zero,new Vector2(60,24),delegate{composerOpen=false;});
    var cr=(RectTransform)close.transform;cr.anchorMin=cr.anchorMax=new Vector2(1,1);cr.anchoredPosition=new Vector2(-40,-16);
    var inputNode=ChatNode("Message",composerRoot.transform,new Vector2(.5f,.5f),new Vector2(-42,-2),new Vector2(530,54));
    var fill=inputNode.AddComponent<Image>();fill.color=new Color(.06f,.08f,.15f,.4f);
    StretchChatRect((RectTransform)inputNode.transform,new Vector2(12,12),new Vector2(-94,-34));
    composerInput=inputNode.AddComponent<ChatComposeInput>();composerInput.targetGraphic=fill;composerInput.lineType=InputField.LineType.MultiLineNewline;composerInput.characterLimit=4000;
    var content=ChatText(inputNode.transform,"Text","",Vector2.zero,new Vector2(510,48),19);content.alignment=TextAnchor.UpperLeft;
    var placeholder=ChatText(inputNode.transform,"Placeholder","",Vector2.zero,new Vector2(510,48),19);placeholder.alignment=TextAnchor.UpperLeft;placeholder.color=new Color(.8f,.82f,.9f,.65f);
    StretchChatRect((RectTransform)content.transform,new Vector2(8,4),new Vector2(-8,-4));StretchChatRect((RectTransform)placeholder.transform,new Vector2(8,4),new Vector2(-8,-4));
    composerInput.textComponent=content;composerInput.placeholder=placeholder;composerInput.send=SendComposerMessage;
    composerSend=ChatButton(composerRoot.transform,"发送",new Vector2(271,-2),new Vector2(72,54),SendComposerMessage);
    var sr=(RectTransform)composerSend.transform;sr.anchorMin=new Vector2(1,0);sr.anchorMax=new Vector2(1,1);sr.offsetMin=new Vector2(-84,24);sr.offsetMax=new Vector2(-12,-34);
    var resize=ChatNode("ResizeGrip",composerRoot.transform,new Vector2(1,0),new Vector2(-12,12),new Vector2(24,24));resize.AddComponent<Image>().color=new Color(1,1,1,.015f);
    var grip=resize.AddComponent<ChatWindowGrip>();grip.geometry=geometry;grip.resize=true;
    var mark=ChatText(resize.transform,"Grip","◢",Vector2.zero,new Vector2(22,22),16);mark.alignment=TextAnchor.MiddleCenter;mark.color=new Color(.7f,.85f,.95f,.7f);
    var toggle=ChatButton(voiceLauncher.transform,"聊天",Vector2.zero,new Vector2(80,80),delegate{composerOpen=!composerOpen;});
    var tr=(RectTransform)toggle.transform;tr.anchorMin=tr.anchorMax=new Vector2(1,0);tr.anchoredPosition=new Vector2(-240,82);
    Logger.LogInfo("Chat composer ready; yellow status hints="+showYellowHints.Value);
   }
   composerRoot.SetActive(composerOpen && !AnySettingsVisible && !panel);
   if(!string.IsNullOrEmpty(Input.compositionString)) composerInput.compositionUntil=Time.frameCount+2;
   var chat=Chat;composerSend.interactable=chat!=null && !chat.IsBusy && !string.IsNullOrWhiteSpace(composerInput.text);
  }
  static void StretchChatRect(RectTransform rect,Vector2 min,Vector2 max) {rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=min;rect.offsetMax=max;}
  void SendComposerMessage() {
   if(composerInput==null || string.IsNullOrEmpty(Input.compositionString)==false || Time.frameCount<=composerInput.compositionUntil) return;
   string message=composerInput.text.Trim();if(message.Length==0) return;
   var chat=Chat;string error;
   if(chat==null || chat.IsBusy) return;
   try {
    if(chat.TryStartTextConversation(message,"SatoneChatComposer",out error)) composerInput.text="";
    else Logger.LogWarning("Chat composer send rejected; draft retained.");
   } catch {Logger.LogWarning("Chat composer send failed; draft retained.");}
  }
  void RestoreYellowHint() {if(hiddenYellowText!=null) hiddenYellowText.enabled=originalHintEnabled;hiddenYellowText=null;}
  void LateUpdate() {
   var plugin=AISettingsPlugin;if(plugin==null || showYellowHints==null) {RestoreYellowHint();return;}
   if(overlayTextField==null) overlayTextField=AccessTools.Field(plugin.GetType(),"_currentOverlayTextObj");
   var node=overlayTextField==null?null:overlayTextField.GetValue(plugin) as GameObject;
   var text=node==null?null:node.GetComponent<Text>();
   bool yellow=text!=null && text.color.r>.8f && text.color.g>.8f && text.color.b<.3f;
   if(hiddenYellowText!=text || showYellowHints.Value || !yellow) RestoreYellowHint();
   if(!showYellowHints.Value && yellow) {
    if(hiddenYellowText==null) {hiddenYellowText=text;originalHintEnabled=text.enabled;}
    text.enabled=false;
   }
  }
 }
 public class ChatComposeInput : InputField {
  public Action send;public int compositionUntil=-1;
  public override void OnUpdateSelected(BaseEventData data) {
   if(isFocused && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift)) {
    if(string.IsNullOrEmpty(Input.compositionString) && Time.frameCount>compositionUntil && send!=null) send();
    data.Use();return;
   }
   base.OnUpdateSelected(data);
  }
 }
}
