using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.U2D;
namespace StudySupervisor {
 public partial class Plugin {
  Component nativeHudSource;
  Dictionary<string,Sprite> nativeHudSprites=new Dictionary<string,Sprite>();
  System.Collections.Generic.List<Sprite> ownedHudSprites=new System.Collections.Generic.List<Sprite>();
  void InspectNativeHud() {
   if(nativeHudSource!=null || settingsInstance==null) return;
   nativeHudSource=AccessTools.Field(settingsInstance.GetType(),"_facilityOpenButton").GetValue(settingsInstance) as Component;
   if(nativeHudSource==null) return;
   foreach(var sprite in Resources.FindObjectsOfTypeAll<Sprite>()) if(!nativeHudSprites.ContainsKey(sprite.name)) nativeHudSprites.Add(sprite.name,sprite);
   foreach(var atlas in Resources.FindObjectsOfTypeAll<SpriteAtlas>()) {
    foreach(string key in new[]{"t_ui_talk_icon","t_ui_buttonicon_active_exit"}) {
     var sprite=atlas.GetSprite(key);if(sprite==null) continue;nativeHudSprites[key]=sprite;ownedHudSprites.Add(sprite);
     Logger.LogInfo("Native HUD atlas="+atlas.name+" sprite="+key+" texture="+sprite.texture.name);
    }
   }
  }
  NativeHudButton AttachNativeHud(GameObject node,GameObject hint,bool voice) {
   if(nativeHudSource==null) throw new InvalidOperationException("Native HUD is not ready");
   node.SetActive(false);
   var images=new Dictionary<Image,Image>();
   foreach(var original in nativeHudSource.GetComponentsInChildren<Image>(true)) {
    if(original.name=="IconNotice") continue;
    var copy=new GameObject(original.name,typeof(RectTransform),typeof(Image));copy.layer=node.layer;copy.transform.SetParent(node.transform,false);copy.transform.SetAsFirstSibling();
    var rect=(RectTransform)copy.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(80,80);rect.anchoredPosition=Vector2.zero;
    var image=copy.GetComponent<Image>();image.sprite=original.sprite;image.type=original.type;image.material=original.material;image.color=original.color;image.preserveAspect=original.preserveAspect;image.raycastTarget=false;
    if(original.name.StartsWith("Icon")) {
     string key=voice?"t_ui_buttonicon_active_exit":"t_ui_talk_icon";
     Sprite sprite;if(!nativeHudSprites.TryGetValue(key,out sprite)) throw new InvalidOperationException("Missing native HUD sprite "+key);
     image.sprite=sprite;if(!voice) rect.sizeDelta=new Vector2(56,56);
    }
    images.Add(original,image);
   }
   // Re-establish the source draw order. The hint stays above all artwork.
   int order=0;foreach(var original in nativeHudSource.GetComponentsInChildren<Image>(true)) if(images.ContainsKey(original)) images[original].transform.SetSiblingIndex(order++);
   var hit=node.AddComponent<Image>();hit.color=Color.clear;
   var button=node.GetComponent<Button>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;
   var type=AccessTools.TypeByName("Bulbul.InteractableUI");var interaction=node.AddComponent(type);
   foreach(string key in new[]{"_baseImage","_mouseOverImage","_usingImage"}) {
    var source=AccessTools.Field(type,key).GetValue(nativeHudSource) as Image[];var mapped=new List<Image>();
    foreach(var image in source) if(images.ContainsKey(image)) mapped.Add(images[image]);
    AccessTools.Field(type,key).SetValue(interaction,mapped.ToArray());
   }
   foreach(string key in new[]{"_baseImageAlpha","_mouseOverImageAlpha","_usingImageAlpha","_hideMouseOverOnUse","_deactivateOnDisable"}) AccessTools.Field(type,key).SetValue(interaction,AccessTools.Field(type,key).GetValue(nativeHudSource));
   AccessTools.Field(type,"button").SetValue(interaction,button);
   // Only the visual component is instantiated. No settings click listeners or game-state callbacks are copied.
   AccessTools.Method(type,"SetPointerEnterAction").Invoke(interaction,new object[]{(Action)delegate {if(hint!=null) hint.SetActive(true);}});
   AccessTools.Method(type,"SetPointerExitAction").Invoke(interaction,new object[]{(Action)delegate {if(hint!=null) hint.SetActive(false);}});
   if(hint!=null) hint.SetActive(false);
   var bridge=node.AddComponent<NativeHudButton>();bridge.Initialize(interaction,hint,button);
   node.SetActive(true);
   Logger.LogInfo("Native HUD attached: "+(voice?"voice t_ui_buttonicon_active_exit":"chat t_ui_talk_icon")+"; hover=Bulbul.InteractableUI; background=t_ui_button_small");
   return bridge;
  }
 }
 public sealed class NativeHudButton : MonoBehaviour {
  Component interaction;GameObject hint;Button button;CanvasGroup opacity;bool selected;
  public void Initialize(Component value,GameObject label,Button action) {interaction=value;hint=label;button=action;opacity=gameObject.AddComponent<CanvasGroup>();}
  public void SetActiveCall(bool value) {
   if(selected==value || interaction==null) return;selected=value;
   AccessTools.Method(interaction.GetType(),"SetUseUI").Invoke(interaction,new object[]{value,false});
  }
  void Update() {opacity.alpha=button.interactable?1:.45f;}
  void OnEnable() {if(interaction!=null && selected) AccessTools.Method(interaction.GetType(),"SetUseUI").Invoke(interaction,new object[]{true,true});}
  void OnDisable() {if(hint!=null) hint.SetActive(false);}
  void OnApplicationFocus(bool focus) {if(!focus && hint!=null) hint.SetActive(false);}
 }
}
