using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using StudySupervisor;
class Tests {
 static int count;
 static JObject Item(string source,string status,string activity,double confidence,JArray samples) {
  return new JObject(new JProperty("source",source),new JProperty("status",status),new JProperty("activity",activity),new JProperty("confidence",confidence),new JProperty("samples",samples));
 }
 static void Check(bool expected,JArray observations,Dictionary<string,int> captured) {
  string reason;bool actual=Decision.ShouldRemind(new JObject(new JProperty("observations",observations)),captured,out reason);
  if(actual!=expected) throw new Exception("Policy mismatch: "+observations+" => "+reason);count++;
 }
 static void Main() {
  var captured=new Dictionary<string,int>{{"camera",3},{"display1",3},{"display2",3}};
  foreach(string source in new[]{"camera","display1","invented"})
  foreach(string status in new[]{"engaged","unknown","distracted"})
  foreach(string activity in new[]{"unrelated_game","unrelated_entertainment","unrelated_social_chat","unrelated_phone_use","away_from_task","reading","other"})
  foreach(double score in new[]{0,.74,.75,.9,1,1.1,double.NaN})
  foreach(var samples in new[]{new JArray(0,1,2),new JArray(0,1),new JArray(1,1,2),new JArray(0,1,3)}) {
   bool allowed=activity=="unrelated_game"||activity=="unrelated_entertainment"||activity=="unrelated_social_chat"||(source=="camera"&&(activity=="unrelated_phone_use"||activity=="away_from_task"));
   Check(source!="invented"&&status=="distracted"&&allowed&&score>=.75&&score<=1&&samples.ToString()==new JArray(0,1,2).ToString(),new JArray(Item(source,status,activity,score,samples)),captured);
  }
  var distracted=Item("display2","distracted","unrelated_game",.85,new JArray(0,1,2));
  var engaged=Item("display1","engaged","other",.99,new JArray());
  Check(true,new JArray(engaged,distracted),captured);
  Check(true,new JArray(distracted,engaged),captured);
  captured["display2"]=2;Check(false,new JArray(distracted),captured);
  Check(false,new JArray(),captured);
  var malformed=(JObject)distracted.DeepClone();malformed["confidence"]="0.99";captured["display2"]=3;
  Check(false,new JArray(malformed),captured);
  string reason;if(Decision.ShouldRemind(null,captured,out reason)) throw new Exception("Null accepted");
  Console.WriteLine("PASS: "+count+" decision cases; independent screens, missing frames, uncertainty and schema validation.");
 }
}
