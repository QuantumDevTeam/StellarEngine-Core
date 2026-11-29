using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using Stellar.Kernel.Interop;

namespace {{ModuleId}}.Interop;

/// <summary>
/// The C ABI of {{ModuleNativeId}} (include/{{ModuleIdentifier}}/{{ModuleIdentifier}}.h). The DLL travels next to this
/// assembly.
/// </summary>
internal static unsafe partial class Native{{ModuleIdentifier}}
{
    private const string Library = "{{ModuleNativeId}}";

    [LibraryImport(Library, EntryPoint = "stellar_{{ModuleSymbol}}_create")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial NativeResult Create(IntPtr* instance);

    [LibraryImport(Library, EntryPoint = "stellar_{{ModuleSymbol}}_destroy")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void Destroy(IntPtr instance);

    // #<{{Mark.WIP}}> an example to replace
    [LibraryImport(Library, EntryPoint = "stellar_{{ModuleSymbol}}_add")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial NativeResult Add(IntPtr instance, long value, long* total);
}
