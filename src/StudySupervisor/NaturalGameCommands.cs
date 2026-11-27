using System;
using System.Collections;
using System.Text.RegularExpressions;
using AIChat.Services;
using AIChat.Utils;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace StudySupervisor {
 public partial class Plugin {
  internal IEnumerator ResolveNaturalGameCommand(LLMRequestContext context) {
   var commandRequest=commandSession.Current;
   if(commandRequest==null||commandRequest.Consumed||commandRequest.Command!=null||context.UserPrompt!=commandRequest.Prompt||!GameIntent.Candidate(commandRequest.Prompt)) yield break;
   bool finished=false;string answer=null;Coroutine worker=null;
   var host=AISettingsPlugin;if(host==null)yield break;
   // Copy the value-type context; reuse the configured transport without memory or character prompts.
   context.SystemPrompt=GameIntent.Instructions;context.HierarchicalMemory=null;
   context.LogHeader="SatoneGameIntent";context.LogApiRequestBody=false;context.UseStructuredResponse=false;
   IEnumerator request=LLMClient.SendLLMRequest(context,delegate(string value){answer=value;finished=true;},delegate(string error,long code){finished=true;});
   try {
    worker=host.StartCoroutine(request);
    float deadline=Time.realtimeSinceStartup+15f;
    while(!finished&&commandSession.Owns(commandRequest)&&Time.realtimeSinceStartup<deadline)yield return null;
    if(!commandSession.Owns(commandRequest))yield break;
    commandRequest.Command=GameIntent.Decode(answer);
    if(!finished||answer==null)commandRequest.ResolutionNote="本轮操作意图识别暂时失败，未执行任何游戏操作。若用户确实请求操作，简短说明请重试，不要声称完成。";
    Logger.LogInfo("Natural game intent: "+(commandRequest.Command==null?"no action":commandRequest.Command.Kind));
   } finally {
    if(worker!=null)host.StopCoroutine(worker);
    var disposable=request as IDisposable;if(disposable!=null)disposable.Dispose();
   }
  }
 }
}
