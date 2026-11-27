using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace StudySupervisor {
 public sealed class HudHoverHint : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler {
  GameObject hint;
  public void Initialize(GameObject value) {hint=value;hint.SetActive(false);}
  public void OnPointerEnter(PointerEventData data) {if(hint!=null) hint.SetActive(true);}
  public void OnPointerExit(PointerEventData data) {if(hint!=null) hint.SetActive(false);}
  void OnDisable() {if(hint!=null) hint.SetActive(false);}
  void OnApplicationFocus(bool focused) {if(!focused && hint!=null) hint.SetActive(false);}
 }
 // Geometric icons avoid font-dependent symbols and keep the HUD free of permanent text.
 public sealed class ChatActionGlyph : MaskableGraphic,IPointerEnterHandler,IPointerExitHandler {
  bool hovered;
  public void OnPointerEnter(PointerEventData data) {hovered=true;SetVerticesDirty();}
  public void OnPointerExit(PointerEventData data) {hovered=false;SetVerticesDirty();}
  protected override void OnDisable() {hovered=false;base.OnDisable();}
  public int kind; // 0 chat bubble, 1 send, 2 collapse
  void Line(VertexHelper mesh,Vector2 a,Vector2 b,float width,Color tint) {
   Vector2 n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;int i=mesh.currentVertCount;
   mesh.AddVert(a-n,tint,Vector2.zero);mesh.AddVert(a+n,tint,Vector2.zero);mesh.AddVert(b+n,tint,Vector2.zero);mesh.AddVert(b-n,tint,Vector2.zero);
   mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
  }
  protected override void OnPopulateMesh(VertexHelper mesh) {
   mesh.Clear();var r=rectTransform.rect;Vector2 c=r.center;float scale=Mathf.Min(r.width,r.height)/(kind==0?60f:36f);
   Color ink=(hovered?new Color(.88f,.87f,.96f):new Color(.66f,.65f,.76f))*color;
   if(kind==0) {
    HudIconArt.Rings(mesh,c,scale,hovered,color);
   }
   Vector2[] points=kind==0?new[]{new Vector2(-14,11),new Vector2(14,11),new Vector2(14,-7),new Vector2(-3,-7),new Vector2(-10,-13),new Vector2(-10,-7),new Vector2(-14,-7),new Vector2(-14,11)}:
    kind==1?new[]{new Vector2(-11,10),new Vector2(12,0),new Vector2(-11,-10),new Vector2(-6,0),new Vector2(-11,10)}:
    new[]{new Vector2(-8,4),new Vector2(0,-4),new Vector2(8,4)};
   for(int i=1;i<points.Length;i++) Line(mesh,c+points[i-1]*scale,c+points[i]*scale,2.6f*scale,ink);
   if(kind==1) Line(mesh,c+new Vector2(-6,0)*scale,c+new Vector2(12,0)*scale,2*scale,ink);
   if(kind==0) {Line(mesh,c+new Vector2(-8,4)*scale,c+new Vector2(8,4)*scale,2*scale,ink);Line(mesh,c+new Vector2(-8,-1)*scale,c+new Vector2(4,-1)*scale,2*scale,ink);}
  }
 }
 internal static class HudIconArt {
  internal static void Rings(VertexHelper mesh,Vector2 center,float scale,bool accent,Color multiplier) {
   Color fill=new Color(.16f,.15f,.25f,.64f)*multiplier;
   int origin=mesh.currentVertCount;mesh.AddVert(center,fill,Vector2.zero);
   for(int i=0;i<=96;i++) {float a=i*Mathf.PI*2/96;mesh.AddVert(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*28*scale,fill,Vector2.zero);if(i>0) mesh.AddTriangle(origin,origin+i,origin+i+1);}
   for(int ring=0;ring<2;ring++) {
    float radius=ring==0?28:24.5f,stroke=ring==0?2.1f:1;
    for(int i=0;i<=96;i++) {
     float a=i*Mathf.PI*2/96;Vector2 direction=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
     Color tint=accent && ring==0?Color.Lerp(new Color(.2f,.88f,.94f),new Color(.94f,.26f,.64f),(direction.x+1)/2):new Color(.65f,.63f,.76f,ring==0?.95f:.7f);
     int n=mesh.currentVertCount;mesh.AddVert(center+direction*(radius-stroke/2)*scale,tint*multiplier,Vector2.zero);mesh.AddVert(center+direction*(radius+stroke/2)*scale,tint*multiplier,Vector2.zero);
     if(i>0) {mesh.AddTriangle(n-2,n,n-1);mesh.AddTriangle(n,n+1,n-1);}
    }
   }
  }
 }
}
