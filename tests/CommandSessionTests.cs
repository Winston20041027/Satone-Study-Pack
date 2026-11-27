using System;
using StudySupervisor;
class CommandSessionTests {
 static int count;
 static void Check(bool value,string label) {if(!value)throw new Exception(label);count++;}
 static void Main() {
  var session=new GameCommandSession();
  var first=session.Begin("关窗","voicecall");var second=session.Begin("音乐小一点","SatoneChatComposer");
  session.End(first);Check(session.Owns(second),"late cleanup must not clear replacement");
  Check(!session.Owns(first),"late semantic result has no ownership");
  first.Command=new GameCommand("window",1);Check(second.Command.Kind=="volumeDelta","old result cannot mutate new command");
  second.Consumed=true;Check(second.Consumed,"single-use marker");session.End(second);Check(session.Current==null,"own cleanup clears session");
  foreach(string source in new[]{"StudySupervisor","SatoneWeather","SatoneCompanion","external-text","","model"})Check(session.Begin("关窗",source)==null,"source rejected");
  foreach(string source in new[]{"voicecall","asr","SatoneChatComposer"})Check(session.Begin("打开窗户",source)!=null,"source accepted");
  session.Cancel();Check(session.Current==null,"shutdown cancels request");
  string valid="{\"kind\":\"volumeDelta\",\"value\":-10,\"explicit\":true,\"confidence\":0.99}";
  Check(GameIntent.Decode(valid).Value==-10,"intent JSON");
  var envelope=new Newtonsoft.Json.Linq.JObject(new Newtonsoft.Json.Linq.JProperty("choices",new Newtonsoft.Json.Linq.JArray(new Newtonsoft.Json.Linq.JObject(new Newtonsoft.Json.Linq.JProperty("message",new Newtonsoft.Json.Linq.JObject(new Newtonsoft.Json.Linq.JProperty("content",valid)))))));
  Check(GameIntent.Decode(envelope.ToString()).Kind=="volumeDelta","transport envelope");
  foreach(string raw in new[]{"[]","null","{}","bad",valid.Replace("0.99","0.5"),valid.Replace("-10","-101"),valid.Replace("true","false"),valid.Replace("volumeDelta","shell"),valid.Replace("-10","1.5")})Check(GameIntent.Decode(raw)==null,"invalid output rejected");
  Check(GameIntent.Candidate("接下来学半小时，帮我计个时"),"natural study candidate");
  Check(!GameIntent.Candidate("你好"),"ordinary greeting avoids extra request");
  Console.WriteLine("PASS "+count+" command/session regression checks");
 }
}
