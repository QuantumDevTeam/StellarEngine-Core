using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using Stellar.Kernel;
using Stellar.Kernel.Interop;
using Stellar.Kernel.Versioning;

[assembly: DisableRuntimeMarshalling]

namespace Stellar.Core.Native;

/// <summary>
/// The exports of Stellar.Native.Core.Wrapper.PInvoke: one file per area, like its headers (include/PInvoke).
/// </summary>
/// <remarks>
/// Only blittable types cross the boundary, so no marshalling happens: a <see cref="Identifier"/> has the memory layout of
/// the native identifier, and strings travel as UTF-8 views. The conventions are those of every flat export
/// (<see cref="NativeExports"/>), with the last error of this library.
/// </remarks>
internal static unsafe partial class Exports
{
    private const string Library = "Stellar.Native.Core.Wrapper.PInvoke";

    private static readonly NativeExports.TextReader LastError = stellar_core_get_last_error;

    /// <summary>Throws if a call failed.</summary>
    internal static void Check(NativeResult result)
    {
        NativeExports.Check(result, LastError);
    }

    /// <summary>Reads the text a call writes.</summary>
    internal static string ReadText(NativeExports.TextReader reader)
    {
        return NativeExports.ReadText(reader, LastError);
    }

    // Library

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_core_get_abi_version(ContractVersion* version);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_core_get_last_error(byte* buffer, nuint capacity, nuint* required);
}
