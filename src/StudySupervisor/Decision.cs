using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
namespace StudySupervisor {
 public static class Decision {
  public static string Reason(string activity) {
   switch(activity) {
    case "unrelated_game": return "无关游戏";
    case "unrelated_entertainment": return "无关娱乐";
    case "unrelated_social_chat": return "无关闲聊";
    case "unrelated_phone_use": return "持续使用手机娱乐";
    case "away_from_task": return "持续离开学习活动";
    default:return "证据不足";
   }
  }
  public static bool ShouldRemind(JObject result,Dictionary<string,int> captured,out string reason) {
   reason="无法判断：没有完整证据";
   try {
    var observations=result==null?null:result["observations"] as JArray;
    if(observations==null || observations.Count==0) return false;
    bool allEngaged=true;var seen=new HashSet<string>();string candidate=null;
    foreach(var token in observations) {
     var item=token as JObject;if(item==null) {allEngaged=false;continue;}
     string source=(string)item["source"];int count;
     if(source==null || !captured.TryGetValue(source,out count) || count!=3 || !seen.Add(source)) {allEngaged=false;continue;}
     string status=(string)item["status"],activity=(string)item["activity"];
     if(status!="engaged") allEngaged=false;
     var confidence=item["confidence"];
     if(confidence==null || (confidence.Type!=JTokenType.Float && confidence.Type!=JTokenType.Integer)) continue;
     double score=(double)confidence;
     if(double.IsNaN(score) || score<.75 || score>1 || status!="distracted") continue;
     var samples=item["samples"] as JArray;
     if(samples==null || samples.Count!=3) continue;
     var indices=new HashSet<int>();
     foreach(var sample in samples) if(sample.Type==JTokenType.Integer) indices.Add((int)sample);
     if(!indices.SetEquals(new[]{0,1,2})) continue;
     bool allowed=activity=="unrelated_game" || activity=="unrelated_entertainment" || activity=="unrelated_social_chat";
     if(source=="camera") allowed=allowed || activity=="unrelated_phone_use" || activity=="away_from_task";
     if(allowed && candidate==null) candidate=(source=="camera"?"摄像头":source)+"："+Reason(activity);
    }
    if(candidate!=null) {reason=candidate;return true;}
    foreach(var pair in captured) if(pair.Value!=3 || !seen.Contains(pair.Key)) allEngaged=false;
    reason=allEngaged?"正常：可见活动符合学习目标":"无法判断或证据不足，暂不提醒";
    return false;
   } catch {reason="判断格式无效，暂不提醒";return false;}
  }
 }
}
