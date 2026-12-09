using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;

// Adapter for the existing fixture. All state transitions execute the actual
// internal generic fence in the pinned candidate Game assembly, not a copy.
internal sealed class SessionLifecycleFence<T> where T : class
{
    private static readonly Type CandidateType = Assembly.LoadFrom(
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Albetros.Game.exe"))
        .GetType("Albetros.Game.SessionLifecycleFence" + (char)96 + "1", true)
        .MakeGenericType(typeof(T));
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly object instance;

    internal SessionLifecycleFence(ConcurrentDictionary<uint,T> registry, int capacity)
    {
        instance = Activator.CreateInstance(CandidateType, Flags, null,
            new object[] { registry, capacity }, null);
    }

    private object Call(string name, params object[] args)
    {
        var method = CandidateType.GetMethod(name, Flags);
        if (method == null) throw new MissingMethodException(CandidateType.FullName, name);
        return method.Invoke(instance, args);
    }
    internal bool TryBeginAdmission(uint uid,T owner) { return (bool)Call("TryBeginAdmission",uid,owner); }
    internal bool TryPublish(uint uid,T owner) { return (bool)Call("TryPublish",uid,owner); }
    internal void EndAdmission(uint uid,T owner) { Call("EndAdmission",uid,owner); }
    internal bool TryBeginCleanup(uint uid,T owner) { return (bool)Call("TryBeginCleanup",uid,owner); }
    internal bool FinishCleanup(uint uid,T owner,bool success) { return (bool)Call("FinishCleanup",uid,owner,success); }
    internal bool TryRegisterPublished(uint uid,T owner,ConcurrentDictionary<uint,T> secondary,out bool added)
    {
        var args = new object[] { uid, owner, secondary, false };
        var result = (bool)Call("TryRegisterPublished",args);
        added = (bool)args[3];
        return result;
    }
}