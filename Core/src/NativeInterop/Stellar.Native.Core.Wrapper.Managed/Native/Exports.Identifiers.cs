using System.Runtime.InteropServices;

using Stellar.Kernel;
using Stellar.Kernel.Interop;

namespace Stellar.Core.Native;

internal static unsafe partial class Exports
{
    [LibraryImport(Library)]
    internal static partial NativeResult stellar_identifier_create(Identifier* identifier);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_identifier_parse(
        NativeStringView text, Identifier* identifier, int* parsed
    );

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_identifier_format(
        Identifier* identifier, byte* buffer, nuint capacity,
        nuint* required
    );
}
