// {{ModuleId}}
// Copyright (c) 2026 QuantumDevTeam
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

/// @file Wrapper/Counter.cli.h
/// @brief A counter of {{ModuleNativeId}} for .NET.
#pragma once

#include "Wrapper/Interop.cli.h"

namespace {{ModuleNamespace}}
{
    using namespace System;

    // #<{{Mark.WIP}}> an example to replace: a class of the module
    /// <summary>
    /// A counter of {{ModuleNativeId}} seen from C#: it owns one native instance, and frees it on
    /// <see cref="Dispose"/>.
    /// </summary>
    /// <remarks>
    /// {{ModuleNativeId}}.Wrapper.Managed has exactly the same class over P/Invoke: what one of them can do, the other can.
    /// </remarks>
    public ref class Counter sealed : ::Stellar::Kernel::Quantization::IQuantumObject, IDisposable
    {
        nm::Counter* _native;

        nm::Counter& Instance();

    public:
        /// <summary>Creates the native instance.</summary>
        /// <exception cref="Stellar::Kernel::Interop::NativeCoreException">The native part could not create it.</exception>
        Counter();

        /// <summary>Frees the native instance.</summary>
        ~Counter();
        !Counter();

        /// <summary>Gets the total kept by the native instance.</summary>
        property Int64 Total { Int64 get(); }

        /// <summary>Adds a value to the total kept by the native instance.</summary>
        /// <param name="value">The value.</param>
        /// <returns>The total.</returns>
        Int64 Add(Int64 value);
    };
}
