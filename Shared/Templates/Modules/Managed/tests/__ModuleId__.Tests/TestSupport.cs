using System.Reflection;

using Stellar.Kernel.Lifecycle;

namespace {{ModuleId}}.Tests;

/// <summary>
/// An implementation of a contract that answers with a delegate: the engine is made of contracts only.
/// </summary>
public class Stub
    : DispatchProxy
{
    private Func<string, object?[], object?> _answer = (_, _) => null;

    public static T Of<T>(Func<string, object?[], object?> answer)
        where T : class
    {
        T proxy = Create<T, Stub>();
        ((Stub)(object)proxy)._answer = answer;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        return _answer(method!.Name, args ?? []);
    }

    /// <summary>An engine with a name.</summary>
    public static IEngineInstance Engine(string name = "Main")
    {
        return Of<IEngineInstance>((member, _) => member == "get_Name" ? name : null);
    }
}
