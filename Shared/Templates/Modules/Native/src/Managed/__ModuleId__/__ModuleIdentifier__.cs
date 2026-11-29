using {{ModuleId}}.Interop;
using Stellar.Kernel.Interop;
using Stellar.Kernel.Quantization;

namespace {{ModuleId}};

/// <summary>
/// The object of {{ModuleNativeId}} seen from C#: it owns one native instance, and frees it on <see cref="Dispose"/>.
/// </summary>
public sealed unsafe class {{ModuleIdentifier}}
    : IQuantumObject, IDisposable
{
    private IntPtr _native;

    /// <summary>
    /// Creates the native instance.
    /// </summary>
    /// <exception cref="NativeCoreException">The native part could not create it.</exception>
    public {{ModuleIdentifier}}()
    {
        IntPtr native;
        NativeResult result = Native{{ModuleIdentifier}}.Create(&native);
        if (result != NativeResult.Ok) throw new NativeCoreException(result, "{{ModuleNativeId}} could not be created");
        _native = native;
    }

    private IntPtr Native =>
        _native != IntPtr.Zero ? _native : throw new ObjectDisposedException(nameof({{ModuleIdentifier}}));

    // #<{{Mark.WIP}}> an example to replace
    /// <summary>
    /// Adds a value to the total kept by the native instance.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The total.</returns>
    public long Add(long value)
    {
        long total;
        NativeResult result = Native{{ModuleIdentifier}}.Add(Native, value, &total);
        if (result != NativeResult.Ok) throw new NativeCoreException(result, "{{ModuleNativeId}} could not add");
        return total;
    }

    /// <summary>
    /// Frees the native instance.
    /// </summary>
    public void Dispose()
    {
        IntPtr native = Interlocked.Exchange(ref _native, IntPtr.Zero);
        if (native != IntPtr.Zero) Native{{ModuleIdentifier}}.Destroy(native);
    }
}
