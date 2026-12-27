using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Mafi;
using Mafi.Collections;
using Mafi.Core;
using Mafi.Core.Mods;
using Mafi.Core.Prototypes;

public sealed class Stub : RealProxy {
    public Stub(Type t) : base(t) { }
    public override IMessage Invoke(IMessage m) {
        var c = (IMethodCallMessage)m;
        Type r = ((MethodInfo)c.MethodBase).ReturnType;
        object v = null;
        if (c.MethodName == "GetHashCode") v = 1;
        else if (c.MethodName == "Equals") v = false;
        else if (c.MethodName == "GetType") v = typeof(Stub);
        else if (r == typeof(string)) v = "";
        else if (r == typeof(Mafi.Core.SaveGame.GameSaveInfo)) v = new Mafi.Core.SaveGame.GameSaveInfo(default(GameDate), "stand", 1, 1, 1, 1, "", new Vector2i(0, 0), new byte[0], false);
        else if (r != typeof(void) && r.IsValueType) v = Activator.CreateInstance(r);
        var outs = c.MethodBase.GetParameters().Select(p => p.ParameterType.IsByRef && p.ParameterType.GetElementType().IsValueType ? Activator.CreateInstance(p.ParameterType.GetElementType()) : null).ToArray();
        return new ReturnMessage(v, outs, outs.Length, c.LogicalCallContext, c);
    }
}
public static partial class Sim {
    static void extra(DependencyResolverBuilder b) {
        b.RegisterInstance(new Mafi.Core.Game.GameNameConfig("stand")).AsSelf();
        foreach (string n in File.ReadAllLines(Path.Combine(Path.GetDirectoryName(typeof(Sim).Assembly.Location), "stubs.txt"))) {
            Type t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(n.Trim(), false)).FirstOrDefault(x => x != null);
            if (t == null) { Console.WriteLine("no type " + n); continue; }
            if (!t.IsInterface) {
                object r = b.RegisterInstance(System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t));
                r.GetType().GetMethod("AsSelf").Invoke(r, null);
                continue;
            }
            object reg = b.RegisterInstance(new Stub(t).GetTransparentProxy());
            reg.GetType().GetMethods().First(m => m.Name == "As" && m.IsGenericMethodDefinition).MakeGenericMethod(t).Invoke(reg, null);
        }
    }
}
