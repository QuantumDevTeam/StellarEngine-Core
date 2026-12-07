using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using Stellar.Kernel.Interop;
using Stellar.Kernel.Versioning;

[assembly: DisableRuntimeMarshalling]

namespace {{ModuleId}}.Native;

/// <summary>
/// The exports of {{ModuleNativeId}}.Wrapper.PInvoke: one file per class, like its headers (include/PInvoke).
/// </summary>
/// <remarks>
/// Only blittable types cross the boundary, so no marshalling happens. The conventions are those of every flat export
/// (<see cref="NativeExports"/>), with the last error of this library.
/// </remarks>
internal static unsafe partial class Exports
{
    private const string Library = "{{ModuleNativeId}}.Wrapper.PInvoke";

    // Library

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_{{ModuleSymbol}}_get_abi_version(ContractVersion* version);

    [LibraryImport(Library)]
    internal static partial NativeResult stellar_{{ModuleSymbol}}_get_last_error(byte* buffer, nuint capacity, nuint* required);

    private static readonly NativeExports.TextReader LastError = stellar_{{ModuleSymbol}}_get_last_error;

    /// <summary>Throws if a call failed.</summary>
    internal static void Check(NativeResult result) => NativeExports.Check(result, LastError);
}
