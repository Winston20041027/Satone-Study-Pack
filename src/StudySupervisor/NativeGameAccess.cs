using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
namespace StudySupervisor {
 // Cache metadata only, never scene-owned service instances. All runtime callers
 // run on Unity's main thread; resolving a service still uses the current scope.
 internal static class NativeGameAccess {
  static readonly Dictionary<Tuple<Type,string>,FieldInfo> fields=new Dictionary<Tuple<Type,string>,FieldInfo>();
  static readonly Dictionary<Tuple<Type,string>,PropertyInfo> properties=new Dictionary<Tuple<Type,string>,PropertyInfo>();
  static readonly Dictionary<Tuple<Type,string>,MethodInfo> methods=new Dictionary<Tuple<Type,string>,MethodInfo>();
  static readonly Dictionary<string,MethodInfo> resolvers=new Dictionary<string,MethodInfo>();
  internal static object Field(object target,string name) {
   var key=Tuple.Create(target.GetType(),name);FieldInfo member;
   if(!fields.TryGetValue(key,out member)) {member=AccessTools.Field(key.Item1,name);if(member==null)throw new MissingFieldException(key.Item1.FullName,name);fields.Add(key,member);}
   return member.GetValue(target);
  }
  internal static object Property(object target,string name) {
   var key=Tuple.Create(target.GetType(),name);PropertyInfo member;
   if(!properties.TryGetValue(key,out member)) {member=AccessTools.Property(key.Item1,name);if(member==null)throw new MissingMemberException(key.Item1.FullName,name);properties.Add(key,member);}
   return member.GetValue(target,null);
  }
  internal static object Call(object target,string name,params object[] args) {
   var key=Tuple.Create(target.GetType(),name);MethodInfo member;
   if(!methods.TryGetValue(key,out member)) {member=AccessTools.Method(key.Item1,name);if(member==null)throw new MissingMethodException(key.Item1.FullName,name);methods.Add(key,member);}
   return member.Invoke(target,args);
  }
  internal static object Resolve(string name) {
   MethodInfo resolver;
   if(!resolvers.TryGetValue(name,out resolver)) {
    var scope=AccessTools.TypeByName("Bulbul.RoomLifetimeScope");var type=AccessTools.TypeByName(name);
    if(scope==null||type==null)throw new TypeLoadException(name);
    foreach(var method in scope.GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic))
     if(method.Name=="Resolve"&&method.IsGenericMethodDefinition&&method.GetParameters().Length==0) {resolver=method.MakeGenericMethod(type);break;}
    if(resolver==null)throw new MissingMethodException("RoomLifetimeScope.Resolve");resolvers.Add(name,resolver);
   }
   return resolver.Invoke(null,null);
  }
 }
}
