using Stellar.Kernel.Interop;
using Stellar.Kernel.Quantization;

using {{ModuleId}}.Native;

namespace {{ModuleId}};

// #<{{Mark.WIP}}> an example to replace: a class of the module
/// <summary>
/// A counter of {{ModuleNativeId}} seen from C#: it owns one native instance, and frees it on
/// <see cref="Dispose"/>.
/// </summary>
/// <remarks>
/// {{ModuleNativeId}}.Wrapper.Cli has exactly the same class over the C++ one: what one of them can do, the other can.
/// </remarks>
public sealed unsafe class Counter
    : IQuantumObject, IDisposable
{
    private nint _handle;

    /// <summary>
    /// Creates the native instance.
    /// </summary>
    /// <exception cref="NativeCoreException">The native part could not create it.</exception>
    public Counter()
    {
        nint handle;
        Exports.Check(Exports.stellar_{{ModuleSymbol}}_counter_create(&handle));
        _handle = handle;
    }

    private nint Handle => _handle != 0 ? _handle : throw new ObjectDisposedException(nameof(Counter));

    /// <summary>
    /// Gets the total kept by the native instance.
    /// </summary>
    public long Total
    {
        get
        {
            long total;
            Exports.Check(Exports.stellar_{{ModuleSymbol}}_counter_get_total(Handle, &total));
            return total;
        }
    }

    /// <summary>
    /// Adds a value to the total kept by the native instance.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The total.</returns>
    public long Add(long value)
    {
        long total;
        Exports.Check(Exports.stellar_{{ModuleSymbol}}_counter_add(Handle, value, &total));
        return total;
    }

    private void Destroy()
    {
        var handle = Interlocked.Exchange(ref _handle, 0);
        if (handle != 0) Exports.stellar_{{ModuleSymbol}}_counter_destroy(handle);
    }

    /// <summary>
    /// Frees the native instance.
    /// </summary>
    public void Dispose()
    {
        Destroy();
        GC.SuppressFinalize(this);
    }

    /// <summary>Frees the native instance, if <see cref="Dispose"/> did not.</summary>
    ~Counter() => Destroy();
}
