using HarmonyLib;
using UnityEngine;

namespace StudySupervisor {
 public partial class Plugin {
  // The native settings launcher is part of the main HUD. Never show mod overlays before it.
  bool HudSceneReady {
   get {
    if(settingsRoot==null || settingsInstance==null) return false;
    try {
     var loading=AccessTools.Field(settingsInstance.GetType(),"_loadingScreen").GetValue(settingsInstance) as Component;
     if(loading==null || loading.gameObject.activeInHierarchy) return false;
     var launcher=AccessTools.Field(settingsInstance.GetType(),"_facilityOpenButton").GetValue(settingsInstance) as Component;
     if(launcher==null || !launcher.gameObject.activeInHierarchy) return false;
     foreach(var group in launcher.GetComponentsInParent<CanvasGroup>()) if(group.alpha<.05f) return false;
     return true;
    } catch {return false;}
   }
  }
 }
}
