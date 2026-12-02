using System;
using System.Collections.Generic;

namespace Stellar.Kernel.Settings;

/// <summary>
/// An option as its <see cref="OptionSet"/> declares it.
/// </summary>
/// <param name="Name">Its name in a source.</param>
/// <param name="Kind">What it holds (never <see cref="OptionKind.Auto"/>: the kind taken from the type).</param>
/// <param name="Type">The type of the property.</param>
/// <param name="Fallback">The initial value of the property: what stays when the option is missing.</param>
/// <param name="Description">What it does; <c>null</c> when not told.</param>
/// <param name="Options">The options of a section; empty otherwise.</param>
public sealed record OptionInfo(
    string Name,
    OptionKind Kind,
    Type Type,
    object? Fallback,
    string? Description,
    IReadOnlyList<OptionInfo> Options
);
