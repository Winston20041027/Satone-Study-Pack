using UnityEngine;
using UnityEngine.UI;

namespace StudySupervisor {
 // Maskable UI geometry: a light cyan-to-pink rim matching the game's selected controls.
 public sealed class NativeSettingsFrame : MaskableGraphic {
  public bool accent=true;
  protected override void OnPopulateMesh(VertexHelper mesh) {
   mesh.Clear();Rect r=rectTransform.rect;if(r.width<4 || r.height<4) return;
   float radius=Mathf.Min(7,Mathf.Min(r.width,r.height)/2),stroke=1.4f;
   Vector2[] outer=new Vector2[36],inner=new Vector2[36];int n=0;
   for(int corner=0;corner<4;corner++) {
    Vector2 center=new Vector2(corner==0||corner==3?r.xMax-radius:r.xMin+radius,corner<2?r.yMax-radius:r.yMin+radius);
    for(int step=0;step<9;step++) {
     float angle=(corner*90+step*90f/8)*Mathf.Deg2Rad;
     var direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));outer[n]=center+direction*radius;inner[n]=center+direction*(radius-stroke);n++;
    }
   }
   for(int i=0;i<n;i++) {
    float t=Mathf.InverseLerp(r.xMin,r.xMax,outer[i].x);
    Color tint=accent?Color.Lerp(new Color(.22f,.88f,.95f,.9f),new Color(.95f,.25f,.65f,.85f),t):new Color(.78f,.79f,.92f,.5f);
    mesh.AddVert(outer[i],tint,Vector2.zero);mesh.AddVert(inner[i],tint,Vector2.zero);
   }
   for(int i=0;i<n;i++) {int j=(i+1)%n;mesh.AddTriangle(i*2,j*2,i*2+1);mesh.AddTriangle(j*2,j*2+1,i*2+1);}
  }
 }
}
