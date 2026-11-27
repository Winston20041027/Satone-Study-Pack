using System;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace StudySupervisor {
 // Borrow live visual assets only. No native behaviours, listeners or materials are cloned or modified.
 internal static class NativeGameTheme {
  internal static TMP_FontAsset Font;
  internal static Material FontMaterial;
  internal static Image[] Base,Selected,Hover;
  internal static float BaseAlpha=1,SelectedAlpha=1,HoverAlpha=1;
  internal static bool Ready {get{return Selected!=null && Selected.Length>0 && Selected[0]!=null;}}
  static object Field(object owner,string name) {return AccessTools.Field(owner.GetType(),name).GetValue(owner);}
  internal static bool Bind(object settings) {
   if(settings==null) return false;
   var label=Field(settings,"_generalText") as TMP_Text;
   if(label!=null) {Font=label.font;FontMaterial=label.fontSharedMaterial;}
   if(Ready) return false;
   var control=Field(settings,"_windowTpAlwaysActivateInteractableUI");if(control==null) return false;
   Base=Field(control,"_baseImage") as Image[];Selected=Field(control,"_usingImage") as Image[];Hover=Field(control,"_mouseOverImage") as Image[];
   BaseAlpha=(float)Field(control,"_baseImageAlpha");SelectedAlpha=(float)Field(control,"_usingImageAlpha");HoverAlpha=(float)Field(control,"_mouseOverImageAlpha");
   return Ready;
  }
 }
 // Keep the existing Text-facing mod code, but render labels with the game's localized TMP font.
 // Editable text keeps the proven Unity InputField path and IME behaviour.
 public sealed class NativeGameLabel : MonoBehaviour {
  Text source;TextMeshProUGUI display;
  void LateUpdate() {
   if(source==null) source=GetComponent<Text>();
   if(source==null || NativeGameTheme.Font==null) return;
   if(display==null) {
    var node=new GameObject("NativeTypography",typeof(RectTransform));node.layer=gameObject.layer;node.transform.SetParent(transform,false);
    var rect=(RectTransform)node.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
    display=node.AddComponent<TextMeshProUGUI>();display.raycastTarget=false;display.richText=false;display.enableWordWrapping=true;
   }
   source.enabled=false;
   if(display.font!=NativeGameTheme.Font) {display.font=NativeGameTheme.Font;display.fontSharedMaterial=NativeGameTheme.FontMaterial;}
   if(display.text!=source.text) display.text=source.text;
   display.fontSize=source.fontSize;display.color=source.color;display.fontStyle=FontStyles.Normal;
   switch(source.alignment) {
    case TextAnchor.MiddleCenter:display.alignment=TextAlignmentOptions.Center;break;
    case TextAnchor.UpperLeft:display.alignment=TextAlignmentOptions.TopLeft;break;
    default:display.alignment=TextAlignmentOptions.MidlineLeft;break;
   }
  }
 }
 public sealed class NativeGameButton : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler {
  public bool selected;
  Button button;CanvasGroup normal,usingLayer,hoverLayer;bool hover,bound;
  CanvasGroup Layer(string name,Image[] sources,float alpha) {
   var node=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup));node.layer=gameObject.layer;node.transform.SetParent(transform,false);node.transform.SetAsFirstSibling();
   var r=(RectTransform)node.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
   var group=node.GetComponent<CanvasGroup>();group.blocksRaycasts=false;group.interactable=false;
   if(sources!=null) foreach(var src in sources) {
    if(src==null) continue;
    var go=new GameObject("Visual",typeof(RectTransform),typeof(Image));go.layer=gameObject.layer;go.transform.SetParent(node.transform,false);
    var rect=(RectTransform)go.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
    var image=go.GetComponent<Image>();image.sprite=src.sprite;image.type=src.type;image.pixelsPerUnitMultiplier=src.pixelsPerUnitMultiplier;
    var tint=src.color;tint.a=alpha;image.color=tint;image.raycastTarget=false;
   }
   return group;
  }
  void LateUpdate() {
   if(button==null) button=GetComponent<Button>();
   if(!bound && NativeGameTheme.Ready) {
    hoverLayer=Layer("NativeHover",NativeGameTheme.Hover,NativeGameTheme.HoverAlpha);
    usingLayer=Layer("NativeSelected",NativeGameTheme.Selected,NativeGameTheme.SelectedAlpha);
    normal=Layer("NativeBase",NativeGameTheme.Base,NativeGameTheme.BaseAlpha);bound=true;
    var image=GetComponent<Image>();if(image!=null) image.color=NativeGameTheme.Base!=null && NativeGameTheme.Base.Length>0?Color.clear:new Color(.16f,.13f,.27f,.50f);
    foreach(var frame in GetComponentsInChildren<NativeSettingsFrame>(true)) frame.enabled=false;
   }
   if(!bound) return;
   float enabledAlpha=button!=null && !button.interactable?.4f:1;
   normal.alpha=enabledAlpha;usingLayer.alpha=selected?enabledAlpha:0;hoverLayer.alpha=hover && enabledAlpha==1 && !selected?1:0;
  }
  public void OnPointerEnter(PointerEventData data) {hover=true;}
  public void OnPointerExit(PointerEventData data) {hover=false;}
  void OnDisable() {hover=false;}
 }
}
