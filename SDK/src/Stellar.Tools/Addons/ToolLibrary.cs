using System;
using System.IO;
using System.Linq;
using System.Reflection;
#if NET
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
#endif

using Stellar.Tools.Diagnostics;

namespace Stellar.Tools.Addons;

/// <summary>
/// Loads the <see cref="ITool"/> of a library.
/// </summary>
public static class ToolLibrary
{
    /// <summary>
    /// Tells whether an assembly is a library: it has no entry point. Files next to it do not tell, a library that can
    /// be loaded has a <c>.runtimeconfig.json</c> too.
    /// </summary>
    /// <exception cref="ToolException">Thrown if a <c>.dll</c> is not an assembly.</exception>
    public static bool IsLibrary(string assembly)
    {
        if (!assembly.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

#if NET
        try
        {
            using var reader = new PEReader(File.OpenRead(assembly));
            if (reader.PEHeaders.CorHeader is { } header)
            {
                return header.EntryPointTokenOrRelativeVirtualAddress == 0;
            }
        }
        catch (BadImageFormatException)
        {
            // Told below, the same as a native library
        }

        throw new ToolException($"{assembly} is not a .NET assembly");
#else
        // .NET Framework cannot load one anyway
        return false;
#endif
    }

    /// <summary>
    /// Loads the tool of a library.
    /// </summary>
    /// <param name="path">The assembly.</param>
    /// <returns>The tool.</returns>
    /// <exception cref="ToolException">Thrown if it cannot be loaded or does not have exactly one tool.</exception>
    public static ITool Load(string path)
    {
#if NET
        Type[] types;
        try
        {
            types =
            [
                .. new Context(path)
                    .LoadFromAssemblyPath(path)
                    .GetExportedTypes()
                    .Where(type => typeof(ITool).IsAssignableFrom(type)
                                   && type is { IsAbstract: false, IsInterface: false }
                                   && type.GetConstructor(Type.EmptyTypes) is not null)
            ];
        }
        catch (Exception exception) when (exception is IOException or BadImageFormatException
                                              or TypeLoadException or ReflectionTypeLoadException)
        {
            throw new ToolException($"Cannot load the tool from {path}: {exception.Message}", exception);
        }

        return types.Length == 1
            ? (ITool)Activator.CreateInstance(types[0])!
            : throw new ToolException(
                $"{path} must have one public class that implements {typeof(ITool).FullName}, it has {types.Length}");
#else
        throw new ToolException($"Cannot load the tool from {path}: this host runs on .NET Framework");
#endif
    }

#if NET
    private sealed class Context(string path)
        : AssemblyLoadContext(Path.GetFileNameWithoutExtension(path))
    {
        private readonly AssemblyDependencyResolver _resolver = new(path);

        protected override Assembly? Load(AssemblyName name)
        {
            // The contract must be the same type on both sides. null: the one of the host
            if (name.Name is "Stellar.Tools" or "Stellar.Kernel")
            {
                return null;
            }

            return _resolver.ResolveAssemblyToPath(name) is { } assembly ? LoadFromAssemblyPath(assembly) : null;
        }

        protected override IntPtr LoadUnmanagedDll(string name)
        {
            return _resolver.ResolveUnmanagedDllToPath(name) is { } library
                ? LoadUnmanagedDllFromPath(library)
                : IntPtr.Zero;
        }
    }
#endif
}
