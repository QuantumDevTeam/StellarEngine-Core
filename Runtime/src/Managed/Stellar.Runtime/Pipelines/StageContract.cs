using System.Collections.Concurrent;
using System.Reflection;

using Stellar.Kernel.Lifecycle;

namespace Stellar.Runtime.Pipelines;

/// <summary>
/// What a stage calls: an interface and one method of it. The reflection is done here, once for a stage and once for a
/// type of participants; a call needs none.
/// </summary>
/// <param name="type">The interface.</param>
/// <param name="method">The method.</param>
internal sealed class StageContract(Type type, MethodInfo method)
{
    /// <summary>
    /// For each type of participants, whether it has code of its own for the method.
    /// </summary>
    private readonly ConcurrentDictionary<Type, bool> _withCode = new();

    private static bool IsCall(MethodInfo method)
    {
        return method is { IsGenericMethod: false }
               && method.ReturnType == typeof(void)
               && method.GetParameters() is [{ IsIn: true } parameter]
               && parameter.ParameterType == typeof(StageContext).MakeByRefType();
    }

    /// <summary>
    /// Finds the method a stage calls.
    /// </summary>
    /// <param name="type">The interface.</param>
    /// <param name="name">The name of the method, or <c>null</c> when there is only one.</param>
    /// <exception cref="ArgumentException">Thrown if there is none, or it is not clear which one.</exception>
    public static StageContract Find(Type type, string? name)
    {
        if (!type.IsInterface)
        {
            throw new ArgumentException($"{type.FullName} is not an interface: a stage calls a method of an interface");
        }

        // Its own ones first: an interface may add a method to a contract it derives from
        MethodInfo[] found =
            [.. type.GetMethods().Where(method => IsCall(method) && (name is null || method.Name == name))];
        if (found.Length == 0)
        {
            found =
            [
                .. type
                    .GetInterfaces()
                    .SelectMany(contract => contract.GetMethods())
                    .Where(method => IsCall(method) && (name is null || method.Name == name))
            ];
        }

        return found switch
        {
            [{ } method] => new StageContract(type, method),
            [] => throw new ArgumentException(
                $"{type.FullName} has no method void {name ?? "Name"}(in {nameof(StageContext)} context) for a stage to call"),
            _ => throw new ArgumentException(
                $"{type.FullName} has several methods a stage could call: {string.Join(", ", found.Select(method => method.Name))}. Name one of them")
        };
    }

    private bool FindCode(Type participant)
    {
        try
        {
            Type contract = method.DeclaringType!;
            InterfaceMapping map = participant.GetInterfaceMap(contract);
            int index = Array.IndexOf(map.InterfaceMethods, method);
            return index < 0 || map.TargetMethods[index] is not { } target || target.DeclaringType != contract;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException
                                              or NotSupportedException)
        {
            // A type the map cannot be made for: a needless call is better than a missed one
            return true;
        }
    }

    /// <summary>
    /// Tells whether an object has the interface at all.
    /// </summary>
    /// <param name="participant">The object.</param>
    public bool Fits(IParticipant participant)
    {
        return type.IsInstanceOfType(participant);
    }

    /// <summary>
    /// Tells whether an object is worth a call: it has the interface, and code of its own for the method instead of the
    /// empty default of the interface.
    /// </summary>
    /// <param name="participant">The object.</param>
    public bool HasCode(IParticipant participant)
    {
        return Fits(participant) && _withCode.GetOrAdd(participant.GetType(), FindCode);
    }

    /// <summary>
    /// Makes the call of an object.
    /// </summary>
    /// <param name="participant">The object.</param>
    public StageCall Bind(IParticipant participant)
    {
        return method.CreateDelegate<StageCall>(participant);
    }
}
