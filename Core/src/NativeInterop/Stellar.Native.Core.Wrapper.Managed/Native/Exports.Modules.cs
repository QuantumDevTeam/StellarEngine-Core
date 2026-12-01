using System.Runtime.InteropServices;

using Stellar.Kernel.Interop;

namespace Stellar.Core.Native;

internal static unsafe partial class Exports
{
    [LibraryImport(Library)]
    internal static partial NativeResult stellar_module_load(nint context, NativeStringView path, NativeHandle* module);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_module_unload(nint context, NativeHandle module, int* unloaded);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_module_get_name(
        nint context, NativeHandle module, byte* buffer,
        nuint capacity, nuint* required
    );

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_module_count(nint context, nuint* count);
}
