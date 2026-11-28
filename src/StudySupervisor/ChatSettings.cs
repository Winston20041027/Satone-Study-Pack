using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace StudySupervisor {
 public partial class Plugin {
  readonly Dictionary<GameObject,bool> windowRows=new Dictionary<GameObject,bool>();
  bool windowRowsShown=true;int aiSection,aiPage;string aiNotice="沿用 AIChat 当前配置；修改后点击保存。";
  BaseUnityPlugin AISettingsPlugin {
   get {foreach(var info in Chainloader.PluginInfos.Values) if(info.Metadata.GUID=="com.username.chillaimod") return info.Instance;return null;}
  }
  void CaptureWindowSettings(Transform parent) {
   windowRows.Clear();windowRowsShown=true;
   foreach(Transform child in parent) if(child.gameObject!=settingsRoot) windowRows[child.gameObject]=child.gameObject.activeSelf;
  }
  void ShowWindowSettings(bool show) {
   if(show==windowRowsShown) return;
   var keys=new List<GameObject>(windowRows.Keys);
   foreach(var row in keys) if(row!=null) {
    if(!show) {windowRows[row]=row.activeSelf;row.SetActive(false);} else row.SetActive(windowRows[row]);
   }
   windowRowsShown=show;
  }
  bool SaveAISetting(ConfigEntryBase entry,string value) {
   var plugin=AISettingsPlugin;if(plugin==null) return false;
   try {
    var setter=AccessTools.Method(plugin.GetType(),"TrySetConfigValue");
    var saver=AccessTools.Method(plugin.GetType(),"TrySaveConfig");
    if(setter==null || saver==null) {aiNotice="当前 AIChat 版本没有兼容的设置接口，未修改。";return false;}
    // AIChat validates ranges and updates runtime audio/UI/call state itself.
    if(entry.Definition.Key=="API_URL") value=CompatibleApi.ChatUrl(value);
    object[] args={entry.Definition.Key,value,null};
    if(!(bool)setter.Invoke(plugin,args)) {aiNotice="保存失败：请检查输入格式或数值范围。";return false;}
    object[] saveArgs={null};
    if(!(bool)saver.Invoke(plugin,saveArgs)) {aiNotice="已应用到当前运行，但配置文件保存失败。";return false;}
    aiNotice="已保存。启动脚本等启动项在下次启动时生效。";return true;
   } catch {aiNotice="设置接口调用失败，请检查 AIChat 版本。";return false;}
  }
  void AISettingsNotice() {if(nativeStatus!=null) nativeStatus.text=aiNotice;}
  void DrawAIChatSettings() {
   StopMicrophoneTest();
   AISettingsNotice();var plugin=AISettingsPlugin;
   if(plugin==null) {NativeText(settingsBody.transform,"AIChat 尚未加载。",20,40);return;}
   NativeToggle("黄色状态提示",showYellowHints.Value,delegate(bool value){showYellowHints.Value=value;Config.Save();});
   NativeButton(settingsBody.transform,"打开文字聊天框",delegate {composerOpen=true;if(SettingsVisible) ToggleUnifiedSettings();});
   DrawMicrophoneSettings();
   var entries=plugin.Config.Select(pair=>pair.Value).OrderBy(e=>e.Definition.Section).ThenBy(e=>e.Definition.Key).ToList();
   var sections=entries.Select(e=>e.Definition.Section).Distinct().ToList();if(sections.Count==0) return;
   aiSection=Mathf.Clamp(aiSection,0,sections.Count-1);
   var tabs=NativeNode("ChatCategories",settingsBody.transform,44);var layout=tabs.AddComponent<HorizontalLayoutGroup>();layout.spacing=6;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=true;
   for(int i=0;i<sections.Count;i++) {
    int index=i;string section=sections[i];string title=section.Contains("LLM")?"聊天模型":section.Contains("TTS")?"语音合成":section.Contains("VoiceCall")?"语音识别/通话":section.Contains("Persona")?"角色与记忆":section.Contains("UI")?"聊天窗口":section;
    var button=NativeButton(tabs.transform,title,delegate {aiSection=index;aiPage=0;RenderSettingsPage();});
    SetNativeSelected(button,index==aiSection);
   }
   var visible=entries.Where(e=>e.Definition.Section==sections[aiSection]).ToList();
   int pages=Math.Max(1,(visible.Count+3)/4);aiPage=Mathf.Clamp(aiPage,0,pages-1);
   NativeText(settingsBody.transform,"第 "+(aiPage+1)+" / "+pages+" 页  ·  文本保存后生效；开关点击即保存",16,30);
   var nav=NativeNode("Paging",settingsBody.transform,40);var navLayout=nav.AddComponent<HorizontalLayoutGroup>();navLayout.spacing=8;navLayout.childControlWidth=true;navLayout.childControlHeight=true;navLayout.childForceExpandWidth=true;
   NativeButton(nav.transform,"上一页",delegate {aiPage--;RenderSettingsPage();}).interactable=aiPage>0;
   NativeButton(nav.transform,"下一页",delegate {aiPage++;RenderSettingsPage();}).interactable=aiPage<pages-1;
   foreach(var entry in visible.Skip(aiPage*4).Take(4)) {
    var item=entry;string key=item.Definition.Key;
    string description=item.Description.Description;
    string title=key=="API_Key"?"API 密钥":key=="API_URL"?"聊天 API 地址":key=="ModelName"?"聊天模型":key=="SystemPrompt"?"聪音角色设定":description;
    if(string.IsNullOrEmpty(title)) title=key;
    if(title.Length>38) title=title.Substring(0,38)+"…";
    if(item.SettingType==typeof(bool)) {
     NativeToggle(title,(bool)item.BoxedValue,delegate(bool v){SaveAISetting(item,v.ToString());});continue;
    }
    if(item.SettingType.IsEnum) {
     string[] choices=Enum.GetNames(item.SettingType);string current=item.BoxedValue.ToString();
     NativeButton(settingsBody.transform,title+"："+current+"（点击切换）",delegate {int index=Array.IndexOf(choices,current);SaveAISetting(item,choices[(index+1)%choices.Length]);RenderSettingsPage();});continue;
    }
    bool secret=key.IndexOf("key",StringComparison.OrdinalIgnoreCase)>=0 || key.IndexOf("password",StringComparison.OrdinalIgnoreCase)>=0;
    string original=secret?"":Convert.ToString(item.BoxedValue,CultureInfo.InvariantCulture);
    if(secret) NativeText(settingsBody.transform,string.IsNullOrEmpty(item.BoxedValue as string)?"尚未配置密钥":"密钥已配置；留空不会更改原密钥",16,32);
    var input=NativeInput(title,original,0,delegate(string ignored){});
    if(secret) {input.contentType=InputField.ContentType.Password;input.characterLimit=1024;input.ForceLabelUpdate();}
    else if(key=="SystemPrompt" || key=="Audio_File_Text") {
     input.lineType=InputField.LineType.MultiLineNewline;input.GetComponent<LayoutElement>().preferredHeight=180;input.GetComponent<LayoutElement>().minHeight=180;
    }
    if(description!=title && !string.IsNullOrEmpty(description)) NativeText(settingsBody.transform,description,16,58);
    NativeButton(settingsBody.transform,"保存「"+title+"」",delegate {
     if(secret && string.IsNullOrWhiteSpace(input.text)) {aiNotice="未输入新密钥，原密钥保持不变。";AISettingsNotice();return;}
     if(SaveAISetting(item,input.text) && secret) input.text="";
     AISettingsNotice();
    });
   }
  }
 }
}
