using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudySupervisor {
 public partial class Plugin {
  readonly List<Texture2D> uiTextures=new List<Texture2D>();
  Font uiFont; GUIStyle shell,card,selectedCard,titleStyle,labelStyle,mutedStyle,smallStyle,badgeStyle,buttonStyle,primaryStyle,dangerStyle,inputStyle;
  Texture2D switchOn,switchOff,switchKnob; bool uiReady,positioned;
  Color ink=new Color(.92f,.93f,.98f),muted=new Color(.62f,.66f,.76f),accent=new Color(.69f,.64f,1f);
  const float PanelW=600,PanelH=648;
  bool companionPage,confirmForget; Vector2 memoryScroll;string selectedMemory="",memoryEdit="",cityEdit="";
  WebCamTexture previewCamera; bool previewOpen,previewReady; float previewStarted;
  float cameraAvailableAt;
  WebCamTexture CreateCamera(string deviceName) {
   // Use a common UVC mode instead of requesting 5/15 fps from hardware cameras.
   bool tiny=deviceName.IndexOf("OBSBOT",StringComparison.OrdinalIgnoreCase)>=0;
   return new WebCamTexture(deviceName,tiny?1280:640,tiny?720:480,30);
  }
  string previewStatus;
  void StopPreview() {
   previewOpen=false;previewReady=false;
   if(previewCamera!=null) {previewCamera.Stop();Destroy(previewCamera);previewCamera=null;cameraAvailableAt=Time.realtimeSinceStartup+1f;}
  }
  void StartPreview() {
   StopPreview();RefreshCameraDevices();previewOpen=true;previewStarted=-1;
   if(cameraDevices.Length==0) {previewStatus=CameraDeviceName();return;}
   previewStarted=Time.realtimeSinceStartup;previewStatus="正在等待摄像头释放…";
  }
  void UpdatePreview() {
   if((!panel && !SettingsVisible) || !cameraEnabled.Value) {if(previewOpen) StopPreview();return;}
   if(!previewOpen) return;
   if(previewCamera==null && previewStarted>=0 && Time.realtimeSinceStartup>=cameraAvailableAt) {
    try {
     previewCamera=CreateCamera(CameraDeviceName());previewStarted=Time.realtimeSinceStartup;
     previewStatus="正在打开摄像头，最多等待 15 秒…";
     Logger.LogInfo("Camera preview opening: "+CameraDeviceName()+" @30fps");previewCamera.Play();
    } catch(Exception ex) {
     Logger.LogWarning("Camera preview failed: "+ex.GetType().Name);
     StopPreview();previewOpen=true;previewStarted=-1;previewStatus="无法打开摄像头，请关闭 OBSBOT Center 预览/美颜及其他占用";
    }
   }
   if(previewCamera!=null && previewCamera.didUpdateThisFrame && previewCamera.width>16 && previewCamera.height>16) {
    if(!previewReady) Logger.LogInfo("Camera preview first frame: "+previewCamera.width+"x"+previewCamera.height);
    previewReady=true;
   }
   if(previewCamera!=null && !previewReady && Time.realtimeSinceStartup-previewStarted>15) {
    Logger.LogWarning("Camera preview timed out without first frame: "+previewCamera.deviceName);
    StopPreview();previewOpen=true;previewStarted=-1;
    previewStatus="15 秒内未收到画面。请关闭 OBSBOT Center 的预览/美颜，关闭再重开预览。";
   }
  }
  void DrawPreview() {
   var area=new Rect(28,418,544,200);GUI.Box(area,GUIContent.none,card);
   if(previewCamera==null || !previewReady) {GUI.Label(new Rect(44,485,510,65),previewStatus,mutedStyle);return;}
   var saved=GUI.matrix;
   try {
    Vector2 center=area.center;
    int angle=previewCamera.videoRotationAngle;
    float w=previewCamera.width,h=previewCamera.height;
    bool sideways=angle%180!=0;
    float fit=Mathf.Min(area.width/(sideways?h:w),area.height/(sideways?w:h));
    GUIUtility.RotateAroundPivot(angle,center);
    var imageRect=new Rect(center.x-w*fit/2,center.y-h*fit/2,w*fit,h*fit);
    GUI.DrawTextureWithTexCoords(imageRect,previewCamera,previewCamera.videoVerticallyMirrored?new Rect(0,1,1,-1):new Rect(0,0,1,1));
   } finally {GUI.matrix=saved;}
  }
  WebCamDevice[] cameraDevices=new WebCamDevice[0];
  float nextDeviceRefresh; string cameraDeviceError;
  void RefreshCameraDevices() {
   nextDeviceRefresh=Time.realtimeSinceStartup+3f;
   try {cameraDevices=WebCamTexture.devices;cameraDeviceError=null;}
   catch {cameraDevices=new WebCamDevice[0];cameraDeviceError="无法读取摄像头设备列表";}
  }
  string CameraDeviceName() {
   if(cameraDeviceError!=null) return cameraDeviceError;
   if(cameraDevices.Length==0) return "未检测到摄像头";
   return cameraDevices[Mathf.Clamp(cameraIndex.Value,0,cameraDevices.Length-1)].name;
  }
  Texture2D Round(Color color,int radius) {
   const int size=32; var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
   texture.hideFlags=HideFlags.HideAndDontSave; texture.filterMode=FilterMode.Bilinear;
   for(int y=0;y<size;y++) for(int x=0;x<size;x++) {
    float dx=Math.Max(Math.Max(radius-x-.5f,x+.5f-(size-radius)),0);
    float dy=Math.Max(Math.Max(radius-y-.5f,y+.5f-(size-radius)),0);
    float alpha=Mathf.Clamp01(radius-(float)Math.Sqrt(dx*dx+dy*dy));
    texture.SetPixel(x,y,new Color(color.r,color.g,color.b,color.a*alpha));
   }
   texture.Apply(false,true);uiTextures.Add(texture);return texture;
  }
  GUIStyle TextStyle(int size,Color color,bool bold=false) {
   var s=new GUIStyle(GUI.skin.label);s.font=uiFont;s.fontSize=size;s.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
   s.normal.textColor=color;s.wordWrap=true;s.padding=new RectOffset(0,0,0,0);return s;
  }
  GUIStyle Surface(Color color,int radius=10) {
   var s=new GUIStyle();s.normal.background=Round(color,radius);s.border=new RectOffset(radius,radius,radius,radius);return s;
  }
  GUIStyle Button(Color color,Color hover,Color text) {
   var s=Surface(color);s.hover.background=Round(hover,10);s.active.background=s.hover.background;s.focused.background=s.hover.background;
   s.font=uiFont;s.fontSize=15;s.fontStyle=FontStyle.Bold;s.alignment=TextAnchor.MiddleCenter;
   s.normal.textColor=s.hover.textColor=s.active.textColor=s.focused.textColor=text;return s;
  }
  void EnsureUI() {
   if(uiReady) return;
   uiFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Microsoft JhengHei","Arial"},16);
   shell=Surface(new Color(.075f,.085f,.12f,.99f),12);
   card=Surface(new Color(.115f,.13f,.18f)); selectedCard=Surface(new Color(.19f,.18f,.29f));
   titleStyle=TextStyle(25,ink,true);labelStyle=TextStyle(16,ink,true);mutedStyle=TextStyle(14,muted);smallStyle=TextStyle(12,muted);
   badgeStyle=TextStyle(13,accent,true);badgeStyle.alignment=TextAnchor.MiddleRight;
   buttonStyle=Button(new Color(.18f,.20f,.27f),new Color(.25f,.27f,.36f),ink);
   primaryStyle=Button(new Color(.66f,.60f,.94f),new Color(.76f,.70f,1f),new Color(.10f,.08f,.19f));
   dangerStyle=Button(new Color(.32f,.17f,.23f),new Color(.43f,.21f,.28f),new Color(1f,.77f,.81f));
   inputStyle=new GUIStyle(GUI.skin.textArea);inputStyle.font=uiFont;inputStyle.fontSize=15;inputStyle.wordWrap=true;
   inputStyle.normal.background=Round(new Color(.065f,.075f,.11f),8);inputStyle.focused.background=Round(new Color(.13f,.12f,.21f),8);
   inputStyle.normal.textColor=inputStyle.focused.textColor=ink;inputStyle.padding=new RectOffset(14,14,11,11);inputStyle.border=new RectOffset(8,8,8,8);
   switchOn=Round(accent,15);switchOff=Round(new Color(.29f,.32f,.40f),15);switchKnob=Round(Color.white,15);
   uiReady=true;
  }
  void OnGUI() {
   if(!HudSceneReady) return;
   EnsureUI();
   var oldMatrix=GUI.matrix;var oldColor=GUI.color;var oldEnabled=GUI.enabled;
   try {
    if(!panel) {
     if(settingsRoot==null && enabled.Value && GUI.Button(new Rect(14,Screen.height-48,Math.Min(230,Screen.width-28),34),"聪音督学    ·    F6",buttonStyle)) panel=true;
     return;
    }
    if(Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape) {panel=false;Event.current.Use();return;}
    float height=PanelH+(previewOpen?220:0);
    float scale=Mathf.Min(1.15f,Mathf.Min((Screen.width-24)/PanelW,(Screen.height-24)/height));scale=Mathf.Max(.2f,scale);
    GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(scale,scale,1));
    float vw=Screen.width/scale,vh=Screen.height/scale;
    if(!positioned) {rect=new Rect((vw-PanelW)/2,(vh-PanelH)/2,PanelW,PanelH);positioned=true;}
    rect.width=PanelW;rect.height=height;rect.x=Mathf.Clamp(rect.x,8,Mathf.Max(8,vw-PanelW-8));rect.y=Mathf.Clamp(rect.y,8,Mathf.Max(8,vh-height-8));
    rect=GUI.Window(198607,rect,DrawPanel,"",shell);
   } finally {GUI.matrix=oldMatrix;GUI.color=oldColor;GUI.enabled=oldEnabled;}
  }
  void CaptureCard(Rect area,string name,string description,bool value,Action<bool> changed) {
   GUI.Box(area,GUIContent.none,value?selectedCard:card);
   GUI.Label(new Rect(area.x+16,area.y+14,150,25),name,labelStyle);
   GUI.Label(new Rect(area.x+16,area.y+49,area.width-32,40),description,mutedStyle);
   Rect track=new Rect(area.xMax-63,area.y+15,46,25);GUI.DrawTexture(track,value?switchOn:switchOff);
   GUI.DrawTexture(new Rect(track.x+(value?23:3),track.y+3,19,19),switchKnob);
   if(GUI.Button(area,new GUIContent("",name+"：点击切换"),GUIStyle.none)) changed(!value);
  }
  void DrawPanel(int id) {
   if(companionPage) {DrawCompanion();return;}
   GUI.Label(new Rect(28,21,420,36),"聪音督学",titleStyle);
   GUI.Label(new Rect(29,62,490,24),"专注时每 "+Interval+" 秒回头巡查，正常时安静陪伴。",mutedStyle);
   if(GUI.Button(new Rect(528,22,44,34),"×",buttonStyle)) panel=false;
   if(GUI.Button(new Rect(382,22,135,34),"记忆与天气",buttonStyle)) {StopPreview();companionPage=true;cityEdit=companion.City.Value;companion.RefreshList();}
   GUI.Box(new Rect(28,103,544,105),GUIContent.none,card);
   string badge=previewOpen?"本机预览":!enabled.Value?"已暂停":pending?"正在巡查":Working()?"巡查倒计时 "+Math.Max(0,(int)Math.Ceiling(nextCheck-Time.realtimeSinceStartup))+"s":"等待专注";
   GUI.Label(new Rect(46,119,320,27),enabled.Value?"安静陪伴，只在需要时提醒":"督学已停止",labelStyle);
   GUI.Label(new Rect(442,117,112,26),badge,badgeStyle);
   GUI.Label(new Rect(46,151,440,24),status,mutedStyle);
   GUI.Label(new Rect(46,180,480,20),"本次检查  "+checks+"     ·     语音提醒  "+reminders+"     ·     连续确认后才提醒",smallStyle);
   GUI.Label(new Rect(28,228,420,25),"巡查范围",labelStyle);
   GUI.enabled=!pending && cameraEnabled.Value;
   if(GUI.Button(new Rect(460,222,112,32),previewOpen?"关闭预览":"摄像头预览",buttonStyle)) {
    if(previewOpen) StopPreview();else StartPreview();
   }
   GUI.enabled=!pending;
   CaptureCard(new Rect(28,265,264,96),"摄像头","回头后观察 6 秒 / 3 组画面",cameraEnabled.Value,delegate(bool v) {Cancel("巡查范围已更新");cameraEnabled.Value=v;});
   CaptureCard(new Rect(308,265,264,96),"屏幕","所有扩展显示器 · 分屏判断",screenEnabled.Value,delegate(bool v) {Cancel("巡查范围已更新");screenEnabled.Value=v;});
   if(Time.realtimeSinceStartup>=nextDeviceRefresh) RefreshCameraDevices();
   GUI.Label(new Rect(28,370,416,44),new GUIContent((cameraEnabled.Value?"当前摄像头 · ":"已关闭 · ")+CameraDeviceName(),CameraDeviceName()),mutedStyle);
   GUI.enabled=!pending && cameraEnabled.Value;
   if(GUI.Button(new Rect(460,370,112,32),"切换设备",buttonStyle)) {
    StopPreview();
    RefreshCameraDevices();
    if(cameraDevices.Length>0) {
     cameraIndex.Value=(Mathf.Clamp(cameraIndex.Value,0,cameraDevices.Length-1)+1)%cameraDevices.Length;
     status="已选择："+CameraDeviceName();
    } else status=CameraDeviceName();
   }
   if(previewOpen) DrawPreview();
   float offset=previewOpen?220:0;
   GUI.BeginGroup(new Rect(0,offset,PanelW,PanelH));
   GUI.enabled=!pending;
   GUI.Label(new Rect(28,421,300,25),"这次想完成什么？",labelStyle);
   GUI.Label(new Rect(304,423,268,22),"写清目标，减少教学视频等误报",smallStyle);
   goal=GUI.TextArea(new Rect(28,459,544,63),goal,180,inputStyle);
   if(goal!=taskGoal.Value) taskGoal.Value=goal;
   GUI.enabled=true;
   bool any=cameraEnabled.Value || screenEnabled.Value;
   GUI.enabled=enabled.Value || any;
   if(GUI.Button(new Rect(28,543,544,47),enabled.Value?"停止督学":"开启督学",enabled.Value?dangerStyle:primaryStyle)) {
    enabled.Value=!enabled.Value;Cancel(enabled.Value?"已开启，专注期间定时巡查":"已停止，摄像头已释放");
   }
   GUI.enabled=true;
   GUI.Label(new Rect(28,602,544,19),previewOpen?"预览仅本机显示 · 预览期间暂停巡查 · 关闭面板释放摄像头":!any?"请选择至少一种巡查方式。":"画面发送至 OpenAI · 按 API 计费 · 本机不保存截图",smallStyle);
   GUI.Label(new Rect(28,624,544,17),"F6 / Esc 关闭面板     ·     拖动标题栏移动窗口",smallStyle);
   GUI.EndGroup();
   GUI.DragWindow(new Rect(0,0,520,90));
  }
  void DisposeUI() {ShowWindowSettings(true);if(settingsRoot!=null) Destroy(settingsRoot);if(settingsFont!=null) Destroy(settingsFont);foreach(var t in uiTextures) if(t!=null) Destroy(t);uiTextures.Clear();if(uiFont!=null) Destroy(uiFont);uiReady=false;}
  void DrawCompanion() {
   GUI.Label(new Rect(28,21,330,36),"聪音的记忆与日常",titleStyle);
   if(GUI.Button(new Rect(382,22,135,34),"返回督学",buttonStyle)) companionPage=false;
   if(GUI.Button(new Rect(528,22,44,34),"×",buttonStyle)) panel=false;
   GUI.Label(new Rect(28,65,544,25),DateTimeOffset.Now.ToString("yyyy-MM-dd dddd HH:mm zzz")+" · 现实时间",mutedStyle);
   CaptureCard(new Rect(28,103,264,96),"长期记忆","Mem0 · 本地保存，可纠正删除",companion.Memory.Value,delegate(bool v){companion.Memory.Value=v;if(!v) companion.Items.Clear();});
   CaptureCard(new Rect(308,103,264,96),"现实天气","IP 近似城市 · Open-Meteo",companion.Weather.Value,delegate(bool v){companion.Weather.Value=v;});
   GUI.Label(new Rect(28,209,544,30),companion.Status,smallStyle);
   GUI.Label(new Rect(28,240,350,26),companion.WeatherStatus,mutedStyle);
   if(GUI.Button(new Rect(397,237,175,32),companion.SmallTalk.Value?"天气闲聊：低频开启":"天气闲聊：关闭",buttonStyle)) companion.SmallTalk.Value=!companion.SmallTalk.Value;
   cityEdit=GUI.TextField(new Rect(28,280,395,31),cityEdit,80,inputStyle);
   if(GUI.Button(new Rect(435,280,137,31),"保存城市",buttonStyle)) companion.City.Value=cityEdit.Trim();
   GUI.Label(new Rect(28,316,544,32),"城市留空使用 IP；代理可能定位不准。闲聊间隔 ≥4 小时、每天 ≤2 次，专注不打扰。",smallStyle);
   GUI.Label(new Rect(28,354,300,26),"记住的事情",labelStyle);
   GUI.enabled=companion.Memory.Value && !companion.UiBusy;
   if(GUI.Button(new Rect(360,350,100,30),"刷新",buttonStyle)) companion.RefreshList();
   if(GUI.Button(new Rect(470,350,102,30),confirmForget?"确认清空":"清空全部",dangerStyle)) {
    if(confirmForget) {companion.Edit("","",true);confirmForget=false;selectedMemory="";memoryEdit="";} else confirmForget=true;
   }
   memoryScroll=GUI.BeginScrollView(new Rect(28,391,544,112),memoryScroll,new Rect(0,0,520,Math.Max(104,companion.Items.Count*48)));
   for(int n=0;n<companion.Items.Count;n++) {
    var item=companion.Items[n];string text=(string)item["text"]??"";
    if(GUI.Button(new Rect(0,n*48,520,44),new GUIContent(text.Length>58?text.Substring(0,58)+"…":text,"来源："+(string)item["quote"]),buttonStyle)) {selectedMemory=(string)item["id"];memoryEdit=text;confirmForget=false;}
   }
   if(companion.Items.Count==0) GUI.Label(new Rect(8,15,490,65),"暂无记忆，或尚未刷新。和聪音聊过之后，她会后台整理你明确说过的信息。",mutedStyle);
   GUI.EndScrollView();
   memoryEdit=GUI.TextArea(new Rect(28,510,544,55),memoryEdit,500,inputStyle);
   GUI.enabled=companion.Memory.Value && !companion.UiBusy && selectedMemory.Length>0;
   if(GUI.Button(new Rect(28,577,264,34),"保存纠正",primaryStyle) && !string.IsNullOrWhiteSpace(memoryEdit)) companion.Edit(selectedMemory,memoryEdit,false);
   if(GUI.Button(new Rect(308,577,264,34),"删除所选",dangerStyle)) {companion.Edit(selectedMemory,"",false);selectedMemory="";memoryEdit="";}
   GUI.enabled=true;
   GUI.Label(new Rect(28,622,544,19),"记忆提取/检索使用你的 API · IP 不保存 · 关闭游戏释放陪伴服务",smallStyle);
   GUI.DragWindow(new Rect(0,0,370,60));
  }
 }
}
