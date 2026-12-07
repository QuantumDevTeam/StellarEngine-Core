using System.Runtime.InteropServices;

using Stellar.Kernel.Interop;

namespace {{ModuleId}}.Native;

// #<{{Mark.WIP}}> an example to replace: the calls of a class
internal static unsafe partial class Exports
{
    [LibraryImport(Library)]
    internal static partial NativeResult stellar_{{ModuleSymbol}}_counter_create(nint* counter);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_{{ModuleSymbol}}_counter_destroy(nint counter);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_{{ModuleSymbol}}_counter_add(nint counter, long value, long* total);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_{{ModuleSymbol}}_counter_get_total(nint counter, long* total);
}
