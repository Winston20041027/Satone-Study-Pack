using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace StudySupervisor {
 // Keep the frames used to confirm speech, plus a small lead-in for quiet consonants.
 // The original detector still owns thresholds, endpointing and segment callbacks.
 internal static class VoicePreroll {
  sealed class History {
   internal readonly List<float> Samples=new List<float>();
   internal readonly List<float> Pending=new List<float>();
  }
  static readonly ConditionalWeakTable<object,History> histories=new ConditionalWeakTable<object,History>();
  static FieldInfo state,buffer,rate,frameSize,minFrames;
  internal static void Install(Harmony harmony) {
   var type=AccessTools.TypeByName("AIChat.Core.VoiceActivityDetector");
   state=AccessTools.Field(type,"<State>k__BackingField");buffer=AccessTools.Field(type,"_speechBuffer");
   rate=AccessTools.Field(type,"_sampleRate");frameSize=AccessTools.Field(type,"_frameSize");minFrames=AccessTools.Field(type,"_minSpeechFrames");
   if(state==null || buffer==null || rate==null || frameSize==null || minFrames==null) throw new MissingMemberException("VAD preroll interface changed");
   harmony.Patch(AccessTools.Method(type,"ProcessFrame"),prefix:new HarmonyMethod(typeof(VoicePreroll),"BeforeFrame"),postfix:new HarmonyMethod(typeof(VoicePreroll),"AfterFrame"));
   harmony.Patch(AccessTools.Method(type,"Process"),prefix:new HarmonyMethod(typeof(VoicePreroll),"CompleteFrames"));
   harmony.Patch(AccessTools.Method(type,"Reset"),postfix:new HarmonyMethod(typeof(VoicePreroll),"Reset"));
  }
  static void CompleteFrames(object __instance,ref float[] samples) {
   if(samples==null || samples.Length==0) return;
   var pending=histories.GetOrCreateValue(__instance).Pending;
   int size=(int)frameSize.GetValue(__instance);
   if(pending.Count==0 && samples.Length%size==0) return;
   pending.AddRange(samples);
   int complete=pending.Count/size*size;
   samples=new float[complete];
   if(complete>0) {pending.CopyTo(0,samples,0,complete);pending.RemoveRange(0,complete);}
   // A partial microphone chunk is not a full 20ms VAD frame. Carry it to the next read.
  }
  static void BeforeFrame(object __instance,out bool __state) {__state=Convert.ToInt32(state.GetValue(__instance))==0;}
  static void AfterFrame(object __instance,float[] samples,int offset,int length,bool __state) {
   var history=histories.GetOrCreateValue(__instance);
   if(!__state) {history.Samples.Clear();return;}
   if(Convert.ToInt32(state.GetValue(__instance))!=0) {
    // ProcessFrame already appended the triggering frame; don't duplicate it.
    ((List<float>)buffer.GetValue(__instance)).InsertRange(0,history.Samples);
    history.Samples.Clear();return;
   }
   int capacity=Math.Min((int)rate.GetValue(__instance)*2,
    Math.Max((int)rate.GetValue(__instance)/2,(int)frameSize.GetValue(__instance)*(int)minFrames.GetValue(__instance)+(int)rate.GetValue(__instance)/5));
   int start=Math.Max(offset,offset+length-capacity);
   int discard=history.Samples.Count+(offset+length-start)-capacity;
   if(discard>0) history.Samples.RemoveRange(0,discard);
   for(int i=start;i<offset+length;i++) history.Samples.Add(samples[i]);
  }
  static void Reset(object __instance) {histories.Remove(__instance);}
 }
}
