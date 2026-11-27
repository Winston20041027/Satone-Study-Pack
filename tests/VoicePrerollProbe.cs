// Compile separately as a temporary BepInEx test plugin; not part of the payload.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using AIChat.Core;

[BepInPlugin("local.satone.prerollprobe","Voice preroll regression","1.0.0")]
public class VoicePrerollProbe:BaseUnityPlugin {
 string report;int failures;int frameLength;
 void Check(bool ok,string label) {File.AppendAllText(report,(ok?"PASS ":"FAIL ")+label+"\n");if(!ok)failures++;}
 float[] Frame(float value) {var a=new float[frameLength];for(int i=0;i<a.Length;i++)a[i]=value;return a;}
 void Feed(VoiceActivityDetector vad,List<float> expected,int count,float value) {
  for(int i=0;i<count;i++){var a=Frame(value);if(expected!=null)expected.AddRange(a);vad.Process(a);}
 }
 bool Same(float[] actual,List<float> expected) {
  if(actual==null || actual.Length!=expected.Count)return false;
  for(int i=0;i<actual.Length;i++)if(actual[i]!=expected[i])return false;return true;
 }
 IEnumerator Start() {
  yield return null;
  report=Path.Combine(Paths.GameRootPath,"ModIntegration","voice-preroll-probe.txt");File.WriteAllText(report,"Real AIChat VAD with synthetic audio, no microphone recording\n");
  var vad=new VoiceActivityDetector(16000,.003f,.2f,1.2f,15f,.02f,.4f);
  frameLength=(int)typeof(VoiceActivityDetector).GetField("_frameSize",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(vad);
  int silence=(int)typeof(VoiceActivityDetector).GetField("_silenceFrames",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(vad);
  int minimum=(int)typeof(VoiceActivityDetector).GetField("_minSpeechFrames",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(vad);
  float[] result=null;int events=0;vad.SpeechSegmentReady+=delegate(float[] samples){result=samples;events++;};
  var expected=new List<float>();
  Feed(vad,expected,4,.001f);Feed(vad,expected,20,.02f);Feed(vad,expected,silence,0);
  Check(events==1 && Same(result,expected),"quiet onset + ALL confirmation frames + original trailing silence preserved exactly once");
  result=null;events=0;expected.Clear();vad.Reset();
  Feed(vad,null,12,.001f);vad.Reset();
  Feed(vad,expected,20,.03f);Feed(vad,expected,silence,0);
  Check(events==1 && Same(result,expected),"reset clears prior microphone history without clipping the new utterance");
  result=null;events=0;vad.Reset();Feed(vad,null,80,.001f);
  Check(events==0,"quiet noise does not become a speech segment");
  result=null;events=0;vad.Reset();expected.Clear();
  Feed(vad,null,100,.0001f);Feed(vad,expected,20,.04f);Feed(vad,expected,silence,0);
  Check(result!=null && result.Length==expected.Count+8000-(minimum-1)*frameLength,"idle history is bounded to 500ms at default settings");
  result=null;events=0;expected.Clear();
  Feed(vad,expected,20,.05f);Feed(vad,expected,silence,0);
  Check(events==1 && Same(result,expected),"next utterance contains no previous speech or duplicated triggering frame");
  result=null;events=0;expected.Clear();vad.Reset();
  for(int i=0;i<20;i++)expected.AddRange(Frame(.02f));
  for(int i=0;i<15;i++)expected.AddRange(Frame(.0005f));
  for(int i=0;i<silence-15;i++)expected.AddRange(Frame(0));
  int cursor=0,part=0;bool early=false;int[] sizes={137,1,319,29,71};
  while(cursor<expected.Count) {
   int count=Math.Min(sizes[part++%sizes.Length],expected.Count-cursor);
   var chunk=expected.GetRange(cursor,count).ToArray();cursor+=count;vad.Process(chunk);
   if(events>0 && cursor<expected.Count)early=true;
  }
  Check(!early && events==1 && Same(result,expected),"fragmented microphone reads preserve quiet ending and real silence duration");
  result=null;events=0;expected.Clear();vad.Reset();vad.Process(new float[17]);vad.Reset();
  Feed(vad,expected,20,.02f);Feed(vad,expected,silence,0);
  Check(events==1 && Same(result,expected),"reset also clears incomplete frame carryover");
  File.AppendAllText(report,"COMPLETE failures="+failures+"\n");
 }
}

