using System;
using Newtonsoft.Json.Linq;
using StudySupervisor;
class CompatibleApiTests {
 static int count;
 static void Check(bool ok){if(!ok)throw new Exception("API test "+count+" failed");count++;}
 static void Main(){
  foreach(string url in new[]{"https://api.deepseek.com","https://api.siliconflow.cn/v1","https://openrouter.ai/api/v1","https://relay.example/custom/v2","http://127.0.0.1:8000/v1"}) {
   Check(CompatibleApi.ChatUrl(url)==url+"/chat/completions");Check(CompatibleApi.ChatUrl(url+"/chat/completions/")==url+"/chat/completions");
   var body=CompatibleApi.VisionBody(url+"/chat/completions","vision-model","JSON",new JArray(),false);
   Check(body["store"]==null && body["response_format"]==null && (string)body["model"]=="vision-model");
  }
  foreach(string url in new[]{"http://remote.example/v1","file:///a","https://key:secret@x/v1","https://x/v1?key=secret","https://x/v1/messages","https://x/v1/responses"}) {
   bool blocked=false;try{CompatibleApi.ChatUrl(url);}catch(ArgumentException){blocked=true;}Check(blocked);
  }
  var official=CompatibleApi.VisionBody("https://api.openai.com/v1/chat/completions","vision","JSON",new JArray(),true);
  Check((bool)official["store"]==false && (string)official["response_format"]["type"]=="json_object");
  foreach(JToken content in new JToken[]{new JValue("{\"observations\":[]}"),new JValue("```json\n{\"observations\":[]}\n```"),new JArray(new JObject(new JProperty("type","text"),new JProperty("text","{\"observations\":[]}")))}) {
   var response=new JObject(new JProperty("choices",new JArray(new JObject(new JProperty("message",new JObject(new JProperty("content",content)))))));
   Check(CompatibleApi.Verdict(response.ToString())["observations"] is JArray);
  }
  Console.WriteLine("PASS "+count+" compatible endpoint/request/response checks");
 }
}
