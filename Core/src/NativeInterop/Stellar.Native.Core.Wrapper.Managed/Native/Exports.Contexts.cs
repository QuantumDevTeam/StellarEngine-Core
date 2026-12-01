using System.Runtime.InteropServices;

using Stellar.Kernel.Interop;

namespace Stellar.Core.Native;

internal static unsafe partial class Exports
{
    [LibraryImport(Library)]
    internal static partial NativeResult stellar_core_context_create(nint* context);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_core_context_destroy(nint context);
}
