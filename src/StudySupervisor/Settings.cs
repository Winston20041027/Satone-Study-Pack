using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace StudySupervisor {
 public partial class Plugin {
  GameObject settingsRoot,settingsBody; Font settingsFont; Type settingsIntegration,settingsManager;
  object settingsInstance; float nextSettingsScan; int settingsPage,memoryPage; string memorySignature; bool nativeMemoryBusy,settingsWasVisible;
  Text nativeStatus,nativePreviewStatus; RawImage nativePreview; GameObject nativePreviewBox;
  Button[] nativeTabs=new Button[5];
  readonly Color nativeInk=new Color(.96f,.96f,1f),nativeSurface=new Color(.10f,.15f,.24f,0f);
  readonly Color nativeButtonFill=new Color(.16f,.13f,.27f,.50f),nativeSelectedFill=new Color(.22f,.18f,.32f,.57f);
  bool AnySettingsVisible {
   get {
    if(settingsInstance==null) return false;
    try {return (bool)AccessTools.Method(settingsInstance.GetType(),"IsActive").Invoke(settingsInstance,null);} catch {return false;}
   }
  }
  bool SettingsVisible {
   get {
    if(settingsRoot==null || !settingsRoot.activeInHierarchy || settingsInstance==null) return false;
    try {
     if(!(bool)AccessTools.Method(settingsInstance.GetType(),"IsActive").Invoke(settingsInstance,null)) return false;
     foreach(var group in settingsRoot.GetComponentsInParent<CanvasGroup>()) if(group.alpha<.01f) return false;
     // The native container and its CanvasGroups already control tab visibility.
     // InteractableUISettingTab has no IsActive method in the shipped version;
     // probing it every frame flooded Harmony warnings while settings were open.
     return true;
    } catch {return false;}
   }
  }
  void UpdateSettings() {
   if(Time.realtimeSinceStartup>=nextSettingsScan) {
    nextSettingsScan=Time.realtimeSinceStartup+1;
    try {
     if(settingsIntegration==null) settingsIntegration=AccessTools.TypeByName("PotatoOptimization.UI.ModSettingsIntegration");
     if(settingsManager==null) settingsManager=AccessTools.TypeByName("ModShared.ModSettingsManager");
     if(settingsIntegration==null || settingsManager==null) return;
     settingsInstance=AccessTools.Field(settingsIntegration,"cachedSettingUI").GetValue(null);
     if(NativeGameTheme.Bind(settingsInstance)) Logger.LogInfo("Native UI resources bound: font="+NativeGameTheme.Font.name+" base="+NativeGameTheme.Base.Length+" selected="+NativeGameTheme.Selected.Length);
     InspectNativeHud();
     var manager=AccessTools.Property(settingsManager,"Instance").GetValue(null,null);
     var container=manager==null?null:AccessTools.Field(settingsManager,"_contentParent").GetValue(manager) as Transform;
     if(container!=null && manager!=null && !(bool)AccessTools.Field(settingsManager,"_isBuildingUI").GetValue(manager) && settingsRoot==null) {
      BuildSettings(container);Logger.LogInfo("Unified settings attached: Settings > Mod > 聪音陪伴 / "+container.name);
     }
    } catch(Exception ex) {Logger.LogWarning("Settings integration unavailable: "+ex.GetType().Name);nextSettingsScan=Time.realtimeSinceStartup+30;}
   }
   if(!SettingsVisible) {if(!panel && previewOpen) StopPreview();if(settingsWasVisible) {confirmForget=false;settingsWasVisible=false;RenderSettingsPage();}return;}
   settingsWasVisible=true;
   // Host rows overflow the narrow Content rect; keep our text inside its actual viewport.
   var scrollView=settingsRoot.GetComponentInParent<ScrollRect>();
   if(scrollView!=null && scrollView.viewport!=null) {
    var corners=new Vector3[4];scrollView.viewport.GetWorldCorners(corners);var r=(RectTransform)settingsRoot.transform;
    float left=r.InverseTransformPoint(corners[0]).x,right=r.InverseTransformPoint(corners[2]).x;
    var layout=settingsRoot.GetComponent<VerticalLayoutGroup>();
    int l=Mathf.Max(18,Mathf.CeilToInt(left-r.rect.xMin)+18),rr=Mathf.Max(18,Mathf.CeilToInt(r.rect.xMax-right)+18);
    if(layout.padding.left!=l || layout.padding.right!=rr) {layout.padding=new RectOffset(l,rr,14,14);LayoutRebuilder.MarkLayoutForRebuild(r);}
   }
   if(nativeStatus!=null && settingsPage<3) nativeStatus.text=settingsPage==0?status+"  ·  检查 "+checks+" / 提醒 "+reminders:companion.Status+"\n"+companion.WeatherStatus;
   if(settingsPage==2 && (memorySignature!=companion.Items.ToString() || nativeMemoryBusy!=companion.UiBusy)) RenderSettingsPage();
   if(nativePreviewBox!=null) {
    nativePreviewBox.SetActive(previewOpen);
    if(nativePreviewStatus!=null) nativePreviewStatus.text=previewReady?"本机预览 · 关闭设置或切换页面即释放摄像头":previewStatus;
    if(nativePreview!=null) {
     nativePreview.enabled=previewReady && previewCamera!=null;
     if(previewReady && previewCamera!=null) {
      nativePreview.texture=previewCamera;nativePreview.uvRect=previewCamera.videoVerticallyMirrored?new Rect(0,1,1,-1):new Rect(0,0,1,1);
      nativePreview.rectTransform.localEulerAngles=new Vector3(0,0,-previewCamera.videoRotationAngle);
      float w=previewCamera.width,h=previewCamera.height;
      bool sideways=previewCamera.videoRotationAngle%180!=0;
      var area=(RectTransform)nativePreview.transform.parent;float fit=Mathf.Min(area.rect.width/(sideways?h:w),area.rect.height/(sideways?w:h));
      nativePreview.rectTransform.sizeDelta=new Vector2(w*fit,h*fit);
     }
    }
   }
  }
  bool ToggleUnifiedSettings() {
   if(settingsRoot==null || settingsInstance==null) return false;
   try {
    if(SettingsVisible) {AccessTools.Method(settingsInstance.GetType(),"Deactivate").Invoke(settingsInstance,null);StopPreview();return true;}
    panel=false;StopPreview();
    AccessTools.Method(settingsInstance.GetType(),"Activate").Invoke(settingsInstance,null);
    AccessTools.Method(settingsIntegration,"SwitchToModTab").Invoke(null,new[]{settingsInstance});
    var scroll=settingsRoot.GetComponentInParent<ScrollRect>();if(scroll!=null) scroll.verticalNormalizedPosition=1;
    return true;
   } catch(Exception ex) {Logger.LogWarning("Settings shortcut: "+ex.GetType().Name);return false;}
  }
  GameObject NativeNode(string name,Transform parent,float height) {
   var go=new GameObject(name,typeof(RectTransform),typeof(LayoutElement));go.transform.SetParent(parent,false);go.layer=parent.gameObject.layer;
   var layout=go.GetComponent<LayoutElement>();layout.minHeight=height;layout.preferredHeight=height;layout.flexibleWidth=1;return go;
  }
  void NativeVertical(GameObject go) {
   var element=go.GetComponent<LayoutElement>();if(element!=null) {element.minHeight=-1;element.preferredHeight=-1;}
   var layout=go.AddComponent<VerticalLayoutGroup>();layout.spacing=10;layout.padding=new RectOffset(18,18,14,14);
   layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=true;layout.childForceExpandHeight=false;
   go.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
  }
  Text NativeText(Transform parent,string text,int size,float height,bool nativeTypography=true) {
   var go=NativeNode("Label",parent,height);var label=go.AddComponent<Text>();label.font=settingsFont;label.fontSize=size;label.color=nativeInk;
   label.text=text;label.alignment=TextAnchor.MiddleLeft;label.raycastTarget=false;label.horizontalOverflow=HorizontalWrapMode.Wrap;
   if(nativeTypography) go.AddComponent<NativeGameLabel>();
   var shadow=go.AddComponent<Shadow>();shadow.effectColor=new Color(.035f,.04f,.09f,.55f);shadow.effectDistance=new Vector2(1,-1);return label;
  }
  void Stretch(RectTransform rect,float inset) {rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(inset,inset);rect.offsetMax=new Vector2(-inset,-inset);}
  Button NativeButton(Transform parent,string text,Action action) {
   var go=NativeNode("Action",parent,36);var bg=go.AddComponent<Image>();bg.color=nativeButtonFill;
   var button=go.AddComponent<Button>();button.targetGraphic=bg;button.onClick.AddListener(delegate {action();});
   var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(1.25f,1.25f,1.3f,1f);colors.pressedColor=new Color(.8f,.85f,1f,1f);colors.selectedColor=colors.highlightedColor;colors.disabledColor=new Color(.6f,.6f,.7f,.45f);colors.fadeDuration=.12f;button.colors=colors;
   AddNativeFrame(go).enabled=false;go.AddComponent<NativeGameButton>();
   var label=NativeText(go.transform,text,20,0);Destroy(label.GetComponent<LayoutElement>());Stretch(label.rectTransform,8);label.alignment=TextAnchor.MiddleCenter;
   return button;
  }
  void NativeToggle(string label,bool value,Action<bool> action) {
   var row=NativeNode("ToggleRow",settingsBody.transform,42);var layout=row.AddComponent<HorizontalLayoutGroup>();layout.spacing=12;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=true;
   var caption=NativeText(row.transform,label,22,44);caption.GetComponent<LayoutElement>().flexibleWidth=2.7f;caption.fontStyle=FontStyle.Bold;
   var on=NativeButton(row.transform,"打开",delegate {if(!value) {action(true);RenderSettingsPage();}});
   var off=NativeButton(row.transform,"关闭",delegate {if(value) {action(false);RenderSettingsPage();}});
   on.GetComponent<LayoutElement>().preferredWidth=180;off.GetComponent<LayoutElement>().preferredWidth=180;
   SetNativeSelected(on,value);SetNativeSelected(off,!value);
  }
  InputField NativeInput(string label,string value,int limit,Action<string> commit) {
   NativeText(settingsBody.transform,label,19,30);
   var go=NativeNode("Input",settingsBody.transform,52);var bg=go.AddComponent<Image>();bg.color=new Color(.075f,.085f,.16f,.42f);
   var frame=AddNativeFrame(go);frame.accent=false;frame.SetVerticesDirty();
   var field=go.AddComponent<InputField>();field.targetGraphic=bg;field.characterLimit=limit;
   var text=NativeText(go.transform,"",20,0,false);Destroy(text.GetComponent<LayoutElement>());Stretch(text.rectTransform,10);
   text.supportRichText=false;field.textComponent=text;field.text=value;field.onEndEdit.AddListener(delegate(string v){commit(v);});return field;
  }
  NativeSettingsFrame AddNativeFrame(GameObject parent) {
   var border=new GameObject("Frame",typeof(RectTransform));border.transform.SetParent(parent.transform,false);border.layer=parent.layer;
   Stretch((RectTransform)border.transform,0);var frame=border.AddComponent<NativeSettingsFrame>();frame.raycastTarget=false;return frame;
  }
  void SetNativeSelected(Button button,bool selected) {
   var skin=button.GetComponent<NativeGameButton>();if(skin!=null) skin.selected=selected;
   button.GetComponent<Image>().color=NativeGameTheme.Ready && NativeGameTheme.Base!=null && NativeGameTheme.Base.Length>0?Color.clear:(selected?nativeSelectedFill:nativeButtonFill);
   var frame=button.GetComponentInChildren<NativeSettingsFrame>(true);if(frame!=null) frame.enabled=selected && !NativeGameTheme.Ready;
  }
  void BuildSettings(Transform parent) {
   if(settingsFont==null) settingsFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Microsoft JhengHei","Arial"},20);
   settingsRoot=NativeNode("SatoneUnifiedSettings",parent,0);settingsRoot.transform.SetAsFirstSibling();
   // The host uses fixed-width rows (1260 units), not the narrow Content rect width.
   var style=AccessTools.TypeByName("PotatoOptimization.UI.ModSettingsStyle");
   AccessTools.Method(style,"PrepareRow").Invoke(null,new object[]{settingsRoot});
   var rootRect=(RectTransform)settingsRoot.transform;
   settingsRoot.AddComponent<Image>().color=nativeSurface;NativeVertical(settingsRoot);
   CaptureWindowSettings(parent);
   var heading=NativeText(settingsRoot.transform,"聪音整合设置",28,42);heading.fontStyle=FontStyle.Bold;
   
   var tabs=NativeNode("Pages",settingsRoot.transform,46);var row=tabs.AddComponent<HorizontalLayoutGroup>();row.spacing=8;row.childForceExpandWidth=true;row.childControlWidth=true;row.childControlHeight=true;
   string[] names={"专注督学","日常陪伴","记忆管理","AI 聊天","小窗与性能"};
   for(int i=0;i<names.Length;i++) {int page=i;nativeTabs[i]=NativeButton(tabs.transform,names[i],delegate {StopPreview();confirmForget=false;settingsPage=page;if(page==2) companion.RefreshList();RenderSettingsPage();});}
   settingsBody=NativeNode("Page",settingsRoot.transform,0);NativeVertical(settingsBody);RenderSettingsPage();
   Logger.LogInfo("Settings layout parent="+((RectTransform)parent).rect+" root="+rootRect.rect);
  }
  void RenderSettingsPage() {
   if(settingsBody==null) return;
   ShowWindowSettings(settingsPage==4);
   for(int i=0;i<nativeTabs.Length;i++) if(nativeTabs[i]!=null) SetNativeSelected(nativeTabs[i],i==settingsPage);
   foreach(Transform child in settingsBody.transform) {child.gameObject.SetActive(false);Destroy(child.gameObject);}
   nativePreview=null;nativePreviewBox=null;nativePreviewStatus=null;
   nativeStatus=NativeText(settingsBody.transform,"",18,58);
   if(settingsPage==3) {DrawAIChatSettings();return;}
   if(settingsPage==4) {nativeStatus.text="下方为小窗与性能的原生设置，保留原来的即时生效行为。";return;}
   if(settingsPage==0) {
    NativeToggle("专注期间定时督学",enabled.Value,delegate(bool v){enabled.Value=v;Cancel(v?"已开启，专注时定时巡查":"已停止，摄像头已释放");});
    NativeToggle("摄像头巡查",cameraEnabled.Value,delegate(bool v){cameraEnabled.Value=v;Cancel("巡查范围已更新");});
    NativeToggle("扩展屏幕巡查（所有显示器）",screenEnabled.Value,delegate(bool v){screenEnabled.Value=v;Cancel("巡查范围已更新");});
    RefreshCameraDevices();NativeText(settingsBody.transform,"摄像头："+CameraDeviceName(),18,50);
    NativeButton(settingsBody.transform,"切换摄像头",delegate {StopPreview();RefreshCameraDevices();if(cameraDevices.Length>0) cameraIndex.Value=(Mathf.Clamp(cameraIndex.Value,0,cameraDevices.Length-1)+1)%cameraDevices.Length;RenderSettingsPage();}).interactable=!pending;
    NativeButton(settingsBody.transform,previewOpen?"关闭摄像头预览":"打开摄像头预览",delegate {if(previewOpen) StopPreview();else StartPreview();RenderSettingsPage();}).interactable=cameraEnabled.Value && !pending;
    nativePreviewBox=NativeNode("CameraPreview",settingsBody.transform,260);nativePreviewBox.AddComponent<Image>().color=Color.black;
    var image=new GameObject("Frame",typeof(RectTransform),typeof(RawImage));image.transform.SetParent(nativePreviewBox.transform,false);nativePreview=image.GetComponent<RawImage>();nativePreview.raycastTarget=false;
    nativePreview.rectTransform.anchorMin=nativePreview.rectTransform.anchorMax=new Vector2(.5f,.5f);nativePreview.enabled=false;nativePreviewBox.SetActive(previewOpen);
    nativePreviewStatus=NativeText(settingsBody.transform,"预览只在本机显示；预览期间暂停巡查。",16,38);
    NativeInput("视觉 API 地址（留空沿用聊天）",visionUrl.Value,0,delegate(string v){visionUrl.Value=v.Trim();Config.Save();});
    NativeInput("视觉模型（留空沿用聊天）",model.Value,0,delegate(string v){model.Value=v.Trim();Config.Save();});
    SecretApiInput("视觉密钥（空白不修改）",visionKey);
    NativeToggle("视觉 JSON Object 参数",visionJsonMode.Value,delegate(bool v){visionJsonMode.Value=v;Config.Save();});
    NativeInput("这次想完成什么？",taskGoal.Value,180,delegate(string v){taskGoal.Value=v;goal=v;});
    NativeInput("巡查间隔（秒，至少 30）",Interval.ToString(),5,delegate(string v){int n;if(int.TryParse(v,out n)){minInterval.Value=Mathf.Clamp(n,30,3600);Cancel("巡查间隔已更新");}RenderSettingsPage();});
    NativeInput("语音提醒冷却（秒）",cooldown.Value.ToString(),5,delegate(string v){int n;if(int.TryParse(v,out n)) cooldown.Value=Mathf.Clamp(n,30,3600);RenderSettingsPage();});
    NativeText(settingsBody.transform,"巡查画面发送至配置的视觉服务；本机不保存截图。模型须支持图片，只有判断分心时才提醒。",16,50);
   } else if(settingsPage==1) {
    NativeToggle("长期记忆",companion.Memory.Value,delegate(bool v){companion.Memory.Value=v;if(!v) companion.Items.Clear();});
    NativeToggle("现实天气",companion.Weather.Value,delegate(bool v){companion.Weather.Value=v;});
    NativeToggle("低频天气闲聊",companion.SmallTalk.Value,delegate(bool v){companion.SmallTalk.Value=v;});
    NativeInput("天气城市（留空使用 IP 近似定位）",companion.City.Value,80,delegate(string v){companion.City.Value=v.Trim();});
    NativeText(settingsBody.transform,"专注时不主动聊天气；闲聊至少间隔 4 小时，每天最多 2 次，没有合适话题就保持安静。",18,65);
    NativeText(settingsBody.transform,"记忆提取沿用聊天 API；嵌入服务可独立配置。修改后重启游戏生效。更换嵌入服务或模型会使用独立记忆库，原库保留。",18,80);
    NativeInput("嵌入 API 地址（留空沿用聊天）",companion.EmbeddingUrl.Value,0,delegate(string v){companion.EmbeddingUrl.Value=v.Trim();Config.Save();});
    NativeInput("嵌入模型（非 OpenAI 服务需要填写）",companion.EmbeddingModel.Value,0,delegate(string v){companion.EmbeddingModel.Value=v.Trim();Config.Save();});
    SecretApiInput("嵌入密钥（空白不修改）",companion.EmbeddingKey);
    NativeInput("嵌入模型向量维度",companion.EmbeddingDimensions.Value.ToString(),6,delegate(string v){int n;if(int.TryParse(v,out n)&&n>0&&n<=65536){companion.EmbeddingDimensions.Value=n;Config.Save();}});
   } else {
    NativeButton(settingsBody.transform,"刷新记忆",delegate {companion.RefreshList();}).interactable=companion.Memory.Value && !companion.UiBusy;
    nativeMemoryBusy=companion.UiBusy;memorySignature=companion.Items.ToString();int pages=Math.Max(1,(companion.Items.Count+3)/4);memoryPage=Mathf.Clamp(memoryPage,0,pages-1);
    NativeText(settingsBody.transform,"记住的事情  ·  "+companion.Items.Count+" 条  ·  第 "+(memoryPage+1)+" / "+pages+" 页",18,34);
    for(int i=memoryPage*4;i<Math.Min(companion.Items.Count,memoryPage*4+4);i++) {
     var item=companion.Items[i];string id=(string)item["id"],value=(string)item["text"]??"";
     NativeButton(settingsBody.transform,value,delegate {selectedMemory=id;memoryEdit=value;confirmForget=false;RenderSettingsPage();});
    }
    if(companion.Items.Count==0) NativeText(settingsBody.transform,"暂无记忆。开启长期记忆并聊天后，可以在这里查看和纠正。",18,60);
    if(pages>1) {NativeButton(settingsBody.transform,"上一页",delegate {memoryPage=Math.Max(0,memoryPage-1);RenderSettingsPage();});NativeButton(settingsBody.transform,"下一页",delegate {memoryPage=Math.Min(pages-1,memoryPage+1);RenderSettingsPage();});}
    var editor=NativeInput("选中一条记忆后编辑",memoryEdit,500,delegate(string v){memoryEdit=v;});editor.lineType=InputField.LineType.MultiLineNewline;editor.GetComponent<LayoutElement>().preferredHeight=90;editor.GetComponent<LayoutElement>().minHeight=90;
    bool canEdit=companion.Memory.Value && !companion.UiBusy && selectedMemory.Length>0;
    NativeButton(settingsBody.transform,"保存纠正",delegate {if(!string.IsNullOrWhiteSpace(editor.text)) companion.Edit(selectedMemory,editor.text,false);}).interactable=canEdit;
    NativeButton(settingsBody.transform,"删除所选记忆",delegate {companion.Edit(selectedMemory,"",false);selectedMemory="";memoryEdit="";RenderSettingsPage();}).interactable=canEdit;
    NativeButton(settingsBody.transform,confirmForget?"再次点击，确认清空全部记忆":"清空全部记忆…",delegate {if(confirmForget){companion.Edit("","",true);confirmForget=false;selectedMemory="";memoryEdit="";}else confirmForget=true;RenderSettingsPage();}).interactable=companion.Memory.Value && !companion.UiBusy;
   }
  }
  void SecretApiInput(string label,BepInEx.Configuration.ConfigEntry<string> setting) {
   var input=NativeInput(label,"",0,delegate(string ignored){});input.contentType=InputField.ContentType.Password;input.characterLimit=2048;
   NativeButton(settingsBody.transform,string.IsNullOrEmpty(setting.Value)?"保存密钥":"替换已配置密钥",delegate {if(!string.IsNullOrWhiteSpace(input.text)){setting.Value=input.text.Trim();Config.Save();input.text="";}});
   NativeButton(settingsBody.transform,"清除独立密钥，符合条件时沿用聊天密钥",delegate {setting.Value="";Config.Save();input.text="";});
  }
 }
}
