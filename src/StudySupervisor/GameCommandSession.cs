using System;
namespace StudySupervisor {
 // Each conversation owns a distinct request. Late responses and finally blocks
 // from an interrupted conversation cannot mutate its replacement.
 internal sealed class GameCommandRequest {
  internal readonly string Prompt;
  internal GameCommand Command;
  internal bool Consumed;
  internal string ResolutionNote;
  internal GameCommandRequest(string prompt) {Prompt=prompt;Command=GameCommandParser.Parse(prompt);}
 }
 internal sealed class GameCommandSession {
  internal GameCommandRequest Current;
  internal GameCommandRequest Begin(string prompt,string source) {
   Current=null;
   if(source!="SatoneChatComposer"&&source!="asr"&&source!="voicecall") return null;
   return Current=new GameCommandRequest(prompt);
  }
  internal bool Owns(GameCommandRequest request) {return request!=null&&ReferenceEquals(Current,request);}
  internal void End(GameCommandRequest request) {if(Owns(request))Current=null;}
  internal void Cancel() {Current=null;}
 }
}
