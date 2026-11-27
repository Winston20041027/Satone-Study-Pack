using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StudySupervisor {
 public class ChatWindowGeometry : MonoBehaviour {
  RectTransform target,parent;Vector2 parentSize,normalized;Action<Vector2,Vector2> persist;
  public void Initialize(Vector2 position,Action<Vector2,Vector2> save) {
   target=(RectTransform)transform;parent=(RectTransform)transform.parent;normalized=position;persist=save;ApplyPosition();
  }
  void ApplyPosition() {
   parentSize=parent.rect.size;
   target.anchoredPosition=parent.rect.min+Vector2.Scale(parentSize,normalized);Constrain();
  }
  void Update() {if(parent!=null && parent.rect.size!=parentSize) ApplyPosition();}
  public Vector2 Point(PointerEventData data,bool pressed=false) {Vector2 p;RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,pressed?data.pressPosition:data.position,data.pressEventCamera,out p);return p;}
  public Vector2 Position {get{return target.anchoredPosition;}}
  public Vector2 Size {get{return target.sizeDelta;}}
  public void Adjust(Vector2 position,Vector2 size) {target.sizeDelta=size;target.anchoredPosition=position;Constrain();}
  void Constrain() {
   Vector2 available=parent.rect.size-new Vector2(16,16);
   target.sizeDelta=new Vector2(Mathf.Clamp(target.sizeDelta.x,Mathf.Min(320,available.x),available.x),Mathf.Clamp(target.sizeDelta.y,Mathf.Min(100,available.y),available.y));
   Vector2 half=target.sizeDelta*.5f,low=parent.rect.min+half+new Vector2(8,8),high=parent.rect.max-half-new Vector2(8,8);
   target.anchoredPosition=new Vector2(Mathf.Clamp(target.anchoredPosition.x,low.x,high.x),Mathf.Clamp(target.anchoredPosition.y,low.y,high.y));
  }
  public void Save() {
   normalized=new Vector2((target.anchoredPosition.x-parent.rect.xMin)/parent.rect.width,(target.anchoredPosition.y-parent.rect.yMin)/parent.rect.height);
   if(persist!=null) persist(normalized,target.sizeDelta);
  }
 }
 public class ChatWindowGrip : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler {
  public ChatWindowGeometry geometry;public bool resize;
  Vector2 startPointer,startPosition,startSize;
  public void OnBeginDrag(PointerEventData data) {if(data.button!=PointerEventData.InputButton.Left) return;startPointer=geometry.Point(data,true);startPosition=geometry.Position;startSize=geometry.Size;}
  public void OnDrag(PointerEventData data) {
   if(data.button!=PointerEventData.InputButton.Left) return;
   Vector2 delta=geometry.Point(data)-startPointer;
   if(resize) {Vector2 size=startSize+new Vector2(delta.x,-delta.y);size.x=Mathf.Max(320,size.x);size.y=Mathf.Max(100,size.y);Vector2 change=size-startSize;geometry.Adjust(startPosition+new Vector2(change.x,-change.y)*.5f,size);}
   else geometry.Adjust(startPosition+delta,startSize);
  }
  public void OnEndDrag(PointerEventData data) {if(data.button==PointerEventData.InputButton.Left) geometry.Save();}
 }
}
