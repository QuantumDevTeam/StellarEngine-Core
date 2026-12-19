using System.Collections.Generic;

using Stellar.Tools.Diagnostics;
using Stellar.Tools.Environment;

namespace Stellar.Tools.Addons;

/// <summary>
/// A tool made as a library: <c>stellar</c> loads it into itself and calls it. The other way is a program, which is
/// run as a process and needs no contract.
/// </summary>
/// <remarks>
/// <para>
/// A public class with a default constructor, exactly one in the library. It is the thin part between the engine and a
/// product that works without it: the product references nothing of the engine, only this library does, through the
/// package Stellar.Tools.
/// </para>
/// <para>
/// The library lives in a load context of its own, with its own versions of what it depends on. Only Stellar.Tools and
/// Stellar.Kernel are those of the host.
/// </para>
/// </remarks>
public interface ITool
{
    /// <summary>
    /// Does what the arguments ask.
    /// </summary>
    /// <param name="context">The call.</param>
    /// <returns>The exit code: 0 if it succeeded.</returns>
    /// <exception cref="ToolException">Thrown for a failure that is the user's to fix.</exception>
    int Run(ToolContext context);
}

/// <summary>
/// One call of an <see cref="ITool"/>.
/// </summary>
/// <param name="Arguments">The arguments of the tool, as they were typed.</param>
/// <param name="WorkingDirectory">Where the user stands. Relative paths of the arguments start here.</param>
/// <param name="Installation">The engine the user works with, or <c>null</c> if there is none.</param>
/// <param name="Logger">The output of the host.</param>
public sealed record ToolContext(
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    StellarInstallation? Installation,
    IToolLogger Logger
);
