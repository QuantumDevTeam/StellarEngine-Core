using System.Runtime.InteropServices;

using Stellar.Kernel.Interop;

namespace Stellar.Core.Native;

internal static unsafe partial class Exports
{
    [LibraryImport(Library)]
    internal static partial NativeResult stellar_memory_get_api(MemoryFunctions.Table** api);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_core_context_get_allocator(nint context, nint* allocator);
}
