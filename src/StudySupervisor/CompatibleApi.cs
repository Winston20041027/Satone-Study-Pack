using System;
using Newtonsoft.Json.Linq;
namespace StudySupervisor {
 internal static class CompatibleApi {
  internal static string ChatUrl(string value) {
   if(string.IsNullOrWhiteSpace(value)) value="https://api.openai.com/v1/chat/completions";
   Uri uri;
   if(!Uri.TryCreate(value.Trim(),UriKind.Absolute,out uri) || (uri.Scheme!="https" && !(uri.Scheme=="http" && uri.IsLoopback)) || uri.UserInfo.Length>0 || uri.Query.Length>0 || uri.Fragment.Length>0)
    throw new ArgumentException("请输入 HTTPS API 地址；本机服务可使用 HTTP。不要在地址中填写密钥或查询参数。");
   string path=uri.AbsolutePath.TrimEnd('/');
   if(path.EndsWith("/responses",StringComparison.OrdinalIgnoreCase) || path.EndsWith("/messages",StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException("请填写 OpenAI 兼容 Chat Completions 地址。");
   string result=uri.GetLeftPart(UriPartial.Authority)+path;
   return path.EndsWith("/chat/completions",StringComparison.OrdinalIgnoreCase)?result:result+"/chat/completions";
  }
  internal static JObject VisionBody(string endpoint,string model,string instruction,JArray content,bool jsonMode) {
   var body=new JObject(new JProperty("model",model),new JProperty("messages",new JArray(new JObject(new JProperty("role","system"),new JProperty("content",instruction)),new JObject(new JProperty("role","user"),new JProperty("content",content)))));
   if(new Uri(endpoint).Host=="api.openai.com") body["store"]=false;
   if(jsonMode) body["response_format"]=new JObject(new JProperty("type","json_object"));
   return body;
  }
  internal static JObject Verdict(string response) {
   var envelope=JObject.Parse(response);var token=envelope["choices"][0]["message"]["content"];
   string text=token.Type==JTokenType.String?(string)token:"";
   if(token is JArray) foreach(var part in (JArray)token) if((string)part["type"]=="text") text+=(string)part["text"];
   text=text.Trim();
   if(text.StartsWith("```")) {int first=text.IndexOf('\n');int last=text.LastIndexOf("```",StringComparison.Ordinal);if(first>=0 && last>first)text=text.Substring(first+1,last-first-1).Trim();}
   return JObject.Parse(text);
  }
 }
}
